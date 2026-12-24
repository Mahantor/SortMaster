using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace FileOrganizerPro.Services;

/// <summary>
/// Reads the media length through the shell property store
/// (PKEY_Media_Duration, 100 ns units) — the same source Explorer shows.
/// </summary>
public static class ShellInterop
{
    private static readonly Guid MediaDurationFmtid =
        new("64449F68-5A8B-4F2A-8A5A-B4070F3F9084");
    private const uint MediaDurationPid = 8;

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey
    {
        public Guid Fmtid;
        public uint Pid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropVariant
    {
        public ushort VarType;
        public ushort Reserved1;
        public ushort Reserved2;
        public ushort Reserved3;
        public long Data;
    }

    [ComImport]
    [Guid("B72AB0A0-CCB6-47cf-8709-ED1676614C33")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        void GetCount(out uint count);
        void GetAt(uint index, out PropertyKey key);
        void GetValue(in PropertyKey key, out PropVariant value);
        void SetValue(in PropertyKey key, in PropVariant value);
        void Commit();
    }

    [DllImport("propsys.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SHGetPropertyStoreFromParsingName(
        string path,
        IntPtr bindContext,
        GETPROPERTYSTOREFLAGS flags,
        in Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IPropertyStore store);

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PropVariant variant);

    private enum GETPROPERTYSTOREFLAGS
    {
        Default = 0,
        HandlerRequirements = 3,
        TemporarilyOpenFile = 4,
        FastPropertiesOnly = 5,
    }

    private const int VT_FILETIME = 64;
    private const int VT_I8 = 20;
    private const int VT_UI8 = 21;

    /// <summary>Duration in whole seconds, or null when the shell cannot read it.</summary>
    public static long? GetVideoDurationSeconds(string path)
    {
        try
        {
            var iid = typeof(IPropertyStore).GUID;
            SHGetPropertyStoreFromParsingName(
                path, IntPtr.Zero, GETPROPERTYSTOREFLAGS.Default, in iid, out var store);

            if (store is null) return null;

            var key = new PropertyKey { Fmtid = MediaDurationFmtid, Pid = MediaDurationPid };
            store.GetValue(in key, out var value);
            try
            {
                return value.VarType switch
                {
                    VT_UI8 or VT_I8 or VT_FILETIME when value.Data > 0 => value.Data / 10_000_000L,
                    _ => null,
                };
            }
            finally
            {
                PropVariantClear(ref value);
                Marshal.ReleaseComObject(store);
            }
        }
        catch (COMException)
        {
            return null;
        }
        catch (DllNotFoundException)
        {
            return null;
        }
        catch (EntryPointNotFoundException)
        {
            return null;
        }
    }

    // ------------------------------------------------------------- recycle

    private const uint FoDelete = 0x0003;
    private const ushort FofSilent = 0x0004;
    private const ushort FofNoConfirmation = 0x0010;
    private const ushort FofAllowUndo = 0x0040;
    private const ushort FofNoErrorUi = 0x0400;

    /// <summary>Mirrors SHFILEOPSTRUCTW. Field order and widths are load-bearing: the ushort
    /// flags pad the BOOL to offset 36, and any reordering misaligns everything after it.</summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShellFileOperation
    {
        public IntPtr HostWindow;
        public uint Function;
        [MarshalAs(UnmanagedType.LPWStr)] public string From;
        [MarshalAs(UnmanagedType.LPWStr)] public string? To;
        public ushort Flags;
        public int Aborted;
        public IntPtr NameMappings;
        [MarshalAs(UnmanagedType.LPWStr)] public string? ProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperationW(ref ShellFileOperation operation);

    /// <summary>True when this path's volume has a Recycle Bin. Removable and network drives
    /// have none, so an ALLOWUNDO delete there would quietly destroy the folder instead.</summary>
    public static bool RecycleBinAvailable(string path)
    {
        try
        {
            var root = Path.GetPathRoot(Path.GetFullPath(path));
            if (string.IsNullOrEmpty(root)) return false;
            return new DriveInfo(root).DriveType == DriveType.Fixed;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Send a folder to the Recycle Bin rather than erasing it, so a sweep the user did
    /// not mean to run stays reversible from Explorer. Needs an STA thread, and only makes sense
    /// where <see cref="RecycleBinAvailable"/> returned true.</summary>
    public static bool RecycleFolder(string path)
    {
        var operation = new ShellFileOperation
        {
            Function = FoDelete,
            // pFrom is a double-null-terminated list.
            From = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)) + '\0',
            Flags = (ushort)(FofAllowUndo | FofSilent | FofNoConfirmation | FofNoErrorUi),
        };

        return SHFileOperationW(ref operation) == 0 && operation.Aborted == 0;
    }

    // ------------------------------------------------------------- open

    /// <summary>Hand a file to its registered viewer, exactly the way double-clicking it in
    /// Explorer would. The preview never copies files, so this always opens the original.</summary>
    public static bool Open(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            return true;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException
                                      or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
