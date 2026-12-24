using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;

namespace FileOrganizerPro.Services;

/// <summary>
/// Hands back the very pictures Explorer paints: the per-class icon for a file type, the
/// custom glyph of a known folder, and a real thumbnail for anything with a handler.
/// Decoding runs on one dedicated STA thread — shell thumbnail handlers demand an apartment
/// and some of them read whole files — and the result travels to the UI thread as PNG bytes,
/// which keeps the GDI bitmap and its alpha channel from ever crossing threads.
/// </summary>
public static class ShellImages
{
    // Measured against the live shell: ...463C answers E_NOINTERFACE, ...463B answers S_OK.
    private const string FactoryIid = "BCC18B79-BA16-442F-80C4-8A59C30C463B";

    private const uint SiigbfResizeToFit = 0x0;
    private const uint SiigbfIconOnly = 0x4;
    private const uint DibRgbColors = 0;

    /// <summary>Decoded pictures kept for reuse, including the misses, so a scrolled-back tile
    /// never re-asks the shell. Bounded because a library can hold tens of thousands of files.</summary>
    private const int CacheCap = 1500;

    private static readonly Dictionary<string, byte[]?> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Queue<string> InsertionOrder = new();
    private static readonly object Gate = new();

    // Bounded on purpose: a fast scroll can queue more requests than the shell can serve, and a
    // dropped request simply leaves the tile on its text badge until it is realised again.
    private static readonly BlockingCollection<PictureJob> Jobs = new(256);

    static ShellImages()
    {
        var worker = new Thread(Work) { IsBackground = true, Name = "shell-images" };
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
    }

    /// <summary>Where the shell's default folder picture is read from. A planned folder has no
    /// path of its own, and the class-icon APIs either fail outright or hand back the network
    /// globe for a name that is not on disk, so the stock glyph is taken off a plain directory
    /// that always exists and never carries a custom picture. Measured on the live shell: both
    /// candidates render the same amber folder, crisp at 256px.</summary>
    public static string StockFolderSource { get; } = ResolveStockFolderSource();

    private static string ResolveStockFolderSource()
    {
        var system = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32");
        return Directory.Exists(system) ? system : Path.GetTempPath().TrimEnd('\\');
    }

    /// <summary>Call on the UI thread. Returns null when the shell has no picture for the item
    /// or the queue is saturated.</summary>
    public static async Task<ImageSource?> GetAsync(string path, int pixel, bool iconOnly)
    {
        if (path.Length == 0 || pixel <= 0) return null;

        var png = await DecodeAsync(path, pixel, iconOnly);
        return png is null ? null : await ToImageAsync(png);
    }

    private static Task<byte[]?> DecodeAsync(string path, int pixel, bool iconOnly)
    {
        var key = Key(path, pixel, iconOnly);
        lock (Gate)
        {
            if (Cache.TryGetValue(key, out var cached)) return Task.FromResult(cached);
        }

        var job = new PictureJob(key, path, pixel, iconOnly);
        if (!Jobs.TryAdd(job, 0)) return Task.FromResult<byte[]?>(null);
        return job.Completion.Task;
    }

    private static void Work()
    {
        foreach (var job in Jobs.GetConsumingEnumerable())
        {
            byte[]? png = null;
            try
            {
                png = Decode(job.Path, job.Pixel, job.IconOnly);
            }
            catch (Exception ex) when (ex is COMException or IOException or OutOfMemoryException
                                          or UnauthorizedAccessException or ArgumentException)
            {
                // A handler that cannot read its file is normal; the tile keeps its badge.
            }

            lock (Gate) Remember(job.Key, png);
            job.Completion.TrySetResult(png);
        }
    }

    private static byte[]? Decode(string path, int pixel, bool iconOnly)
    {
        var iid = new Guid(FactoryIid);
        if (SHCreateItemFromParsingName(path, IntPtr.Zero, in iid, out var factory) != 0) return null;

        try
        {
            var hr = factory.GetImage(new NativeSize { Cx = pixel, Cy = pixel },
                iconOnly ? SiigbfIconOnly : SiigbfResizeToFit, out var hbmp);
            if (hr != 0 || hbmp == IntPtr.Zero) return null;

            try
            {
                return ReadFrame(hbmp);
            }
            finally
            {
                DeleteObject(hbmp);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(factory);
        }
    }

    private static byte[]? ReadFrame(IntPtr hbmp)
    {
        var bitmap = default(GdiBitmap);
        if (GetObjectW(hbmp, Marshal.SizeOf<GdiBitmap>(), ref bitmap) == 0) return null;

        var width = bitmap.BmWidth;
        var height = bitmap.BmHeight;
        if (width is <= 0 or > 1024 || height is <= 0 or > 1024) return null;

        var pixels = new byte[width * height * 4];
        var header = new BitmapHeader
        {
            BiSize = (uint)Marshal.SizeOf<BitmapHeader>(),
            BiWidth = width,
            BiHeight = -height,
            BiPlanes = 1,
            BiBitCount = 32,
        };

        var screen = GetDC(IntPtr.Zero);
        var lines = GetDIBits(screen, hbmp, 0, (uint)height, pixels, ref header, DibRgbColors);
        ReleaseDC(IntPtr.Zero, screen);
        if (lines <= 0) return null;

        NormalizeAlpha(pixels);
        return EncodePng(pixels, width, height);
    }

    /// <summary>GetDIBits forces 32bpp even when the source had no alpha channel at all, and GDI
    /// then leaves every alpha byte at zero — which reads as "fully transparent" to every decoder
    /// downstream unless it is rewritten to opaque.</summary>
    private static void NormalizeAlpha(byte[] pixels)
    {
        for (var i = 3; i < pixels.Length; i += 4)
        {
            if (pixels[i] != 0) return;
        }

        for (var i = 3; i < pixels.Length; i += 4) pixels[i] = 255;
    }

    private static byte[] EncodePng(byte[] bgra, int width, int height)
    {
        using var image = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        var region = new Rectangle(0, 0, width, height);
        var data = image.LockBits(region, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            if (data.Stride == width * 4)
            {
                Marshal.Copy(bgra, 0, data.Scan0, bgra.Length);
            }
            else
            {
                for (var y = 0; y < height; y++)
                {
                    Marshal.Copy(bgra, y * width * 4, data.Scan0 + (y * data.Stride), width * 4);
                }
            }
        }
        finally
        {
            image.UnlockBits(data);
        }

        using var buffer = new MemoryStream();
        image.Save(buffer, ImageFormat.Png);
        return buffer.ToArray();
    }

    /// <summary>Runs on the UI thread: BitmapImage decodes against the window's own dispatcher.</summary>
    private static async Task<ImageSource?> ToImageAsync(byte[] png)
    {
        try
        {
            var image = new BitmapImage();
            using var stream = new InMemoryRandomAccessStream();
            await stream.WriteAsync(png.AsBuffer());
            stream.Seek(0);
            await image.SetSourceAsync(stream);
            return image;
        }
        catch (Exception ex) when (ex is COMException or IOException or ObjectDisposedException)
        {
            return null;
        }
    }

    private static void Remember(string key, byte[]? png)
    {
        Cache[key] = png;
        InsertionOrder.Enqueue(key);
        if (InsertionOrder.Count <= CacheCap) return;

        var oldest = InsertionOrder.Dequeue();
        if (oldest != key) Cache.Remove(oldest);
    }

    private static string Key(string path, int pixel, bool iconOnly) =>
        $"{path}|{pixel}|{(iconOnly ? 'i' : 't')}";

    private sealed record PictureJob(string Key, string Path, int Pixel, bool IconOnly)
    {
        public TaskCompletionSource<byte[]?> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeSize
    {
        public int Cx;
        public int Cy;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapHeader
    {
        public uint BiSize;
        public int BiWidth;
        public int BiHeight;
        public ushort BiPlanes;
        public ushort BiBitCount;
        public uint BiCompression;
        public uint BiSizeImage;
        public int BiXPelsPerMeter;
        public int BiYPelsPerMeter;
        public uint BiClrUsed;
        public uint BiClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GdiBitmap
    {
        public int BmType;
        public int BmWidth;
        public int BmHeight;
        public int BmWidthBytes;
        public ushort BmPlanes;
        public ushort BmBitsPixel;
        public IntPtr BmBits;
    }

    [ComImport]
    [Guid(FactoryIid)]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig]
        int GetImage(NativeSize size, uint flags, out IntPtr hbmp);
    }

    [DllImport("shell32.dll", EntryPoint = "SHCreateItemFromParsingName", CharSet = CharSet.Unicode)]
    private static extern int SHCreateItemFromParsingName(
        string path, IntPtr bindContext, in Guid riid, out IShellItemImageFactory item);

    [DllImport("gdi32.dll")]
    private static extern int GetObjectW(IntPtr gdiObject, int bufferLength, ref GdiBitmap bitmap);

    [DllImport("gdi32.dll")]
    private static extern int GetDIBits(IntPtr hdc, IntPtr hbmp, uint startScan, uint scanLines,
        byte[] bits, ref BitmapHeader info, uint usage);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool ReleaseDC(IntPtr hwnd, IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr gdiObject);
}
