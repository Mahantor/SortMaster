using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.UI.Xaml.Media;

namespace FileOrganizerPro.Services;

/// <summary>
/// Font discovery plus app-private loading of user supplied font files.
/// WinUI 3 has no managed font enumeration API, so families are read from the
/// name tables of the files in the Windows font folders. Picked fonts are copied
/// into Data\fonts and registered with FR_PRIVATE — nothing is written to the
/// system font registry.
/// </summary>
public static class FontService
{
    private const int FR_PRIVATE = 0x10;

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int AddFontResourceEx(string lpszFilename, uint fl, IntPtr pdv);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveFontResourceEx(string lpszFilename, uint fl, IntPtr pdv);

    private static List<string>? _cache;

    public static IReadOnlyList<string> InstalledFamilies() => _cache ??= Enumerate();

    public static bool IsAvailable(string family) =>
        InstalledFamilies().Any(f => string.Equals(f, family, StringComparison.OrdinalIgnoreCase));

    private static List<string> Enumerate()
    {
        var directories = new List<string>();
        try
        {
            var fonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            if (Directory.Exists(fonts)) directories.Add(fonts);
        }
        catch (ArgumentException)
        {
            // No known font folder on this machine.
        }

        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (local.Length > 0)
        {
            var userFonts = Path.Combine(local, @"Microsoft\Windows\Fonts");
            if (Directory.Exists(userFonts)) directories.Add(userFonts);
        }

        var families = new SortedSet<string>(StringComparer.CurrentCultureIgnoreCase);
        foreach (var directory in directories)
        foreach (var file in SafeEnumerateFontFiles(directory))
        {
            var family = ReadFamilyName(file);
            if (!string.IsNullOrWhiteSpace(family)) families.Add(family!);
        }
        return families.ToList();
    }

    private static IEnumerable<string> SafeEnumerateFontFiles(string directory)
    {
        try
        {
            return Directory.EnumerateFiles(directory)
                .Where(f => f.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase)
                         || f.EndsWith(".otf", StringComparison.OrdinalIgnoreCase)
                         || f.EndsWith(".ttc", StringComparison.OrdinalIgnoreCase))
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Array.Empty<string>();
        }
    }

    /// <summary>Font files shipped inside the application folder.</summary>
    public static string BundledFontDirectory { get; } = Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts");

    /// <summary>Turn a stored font_path into an existing absolute file. Relative values resolve
    /// against the executable folder first, and a path whose folder no longer exists is retried
    /// by file name, so moving or rebuilding the app does not strand the setting. The bundled
    /// copy always wins over the portable collection in Documents.</summary>
    public static string ResolveFontPath(string stored)
    {
        if (string.IsNullOrWhiteSpace(stored)) return "";

        string? full;
        try
        {
            if (!Path.IsPathRooted(stored))
            {
                var beside = Path.Combine(AppContext.BaseDirectory, stored);
                if (File.Exists(beside)) return Path.GetFullPath(beside);

                var imported = Path.Combine(AppSettingsStore.FontsDir, stored);
                if (File.Exists(imported)) return Path.GetFullPath(imported);
            }

            full = Path.GetFullPath(stored);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return "";
        }

        if (File.Exists(full)) return full;

        var name = Path.GetFileName(full);
        if (name.Length == 0) return full;
        foreach (var directory in new[] { BundledFontDirectory, AppSettingsStore.FontsDir })
        {
            var candidate = Path.Combine(directory, name);
            if (File.Exists(candidate)) return Path.GetFullPath(candidate);
        }
        return full;
    }

    /// <summary>Bundled fonts are persisted relative to the executable; imported ones keep their
    /// absolute path under Documents because they live outside the app folder.</summary>
    public static string ToStoredFontPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        try
        {
            var root = AppContext.BaseDirectory.TrimEnd('\\', '/');
            var full = Path.GetFullPath(path);
            if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                return full;
            return full[(root.Length + 1)..];
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return path;
        }
    }

    private static (string Family, string Path)? _bundled;

    /// <summary>The font embedded in the package, registered for this process only.
    /// Nothing is written to the Windows font registry or the Fonts folder.</summary>
    public static (string Family, string Path)? BundledFont()
    {
        if (_bundled is not null) return _bundled;

        foreach (var file in SafeEnumerateFontFiles(BundledFontDirectory))
        {
            var family = ReadFamilyName(file);
            if (string.IsNullOrWhiteSpace(family)) continue;
            AddFontResourceEx(file, FR_PRIVATE, IntPtr.Zero);
            _cache = null;
            return _bundled = (family, file);
        }
        return null;
    }

    /// <summary>Font files already sitting in Data\fonts (the portable collection),
    /// plus the font embedded in the application folder.</summary>
    public static IReadOnlyList<(string Family, string Path)> BundledFonts()
    {
        var result = new List<(string, string)>();
        if (Directory.Exists(AppSettingsStore.FontsDir))
        {
            foreach (var file in SafeEnumerateFontFiles(AppSettingsStore.FontsDir))
            {
                var family = ReadFamilyName(file);
                if (!string.IsNullOrWhiteSpace(family))
                    result.Add((family!, file));
            }
        }

        var embedded = BundledFont();
        if (embedded is not null
            && !result.Any(r => string.Equals(r.Item1, embedded.Value.Family, StringComparison.OrdinalIgnoreCase)))
        {
            result.Insert(0, embedded.Value);
        }

        return result;
    }

    /// <summary>Copy a font file into Data\fonts and register it for this process.</summary>
    public static (bool Ok, string Message) InstallCustomFont(string sourcePath)
    {
        if (!File.Exists(sourcePath))
            return (false, Loc.Get("font_not_found", App.Settings.Language));

        Directory.CreateDirectory(AppSettingsStore.FontsDir);
        var target = Path.Combine(AppSettingsStore.FontsDir, Path.GetFileName(sourcePath));

        try
        {
            if (!string.Equals(Path.GetFullPath(sourcePath), target, StringComparison.OrdinalIgnoreCase))
                File.Copy(sourcePath, target, overwrite: true);
        }
        catch (Exception ex)
        {
            return (false, Loc.Format("font_install_error", App.Settings.Language, ("error", ex.Message)));
        }

        var family = ReadFamilyName(target);
        if (string.IsNullOrWhiteSpace(family))
            return (false, Loc.Format("font_install_error", App.Settings.Language, ("error", "name table")));

        AddFontResourceEx(target, FR_PRIVATE, IntPtr.Zero);
        _cache = null;

        var settings = App.Settings;
        settings.UseCustomFont = true;
        settings.FontName = family!;
        settings.FontPath = target;
        settings.Save();

        return (true, Loc.Format("custom_font_loaded", settings.Language, ("name", family!)));
    }

    public static void ClearCustomFont()
    {
        var settings = App.Settings;
        var embedded = BundledFont();
        var isEmbedded = embedded is not null
            && string.Equals(embedded.Value.Path, settings.FontPath, StringComparison.OrdinalIgnoreCase);

        // The shipped font stays registered for the process lifetime: BundledFont() caches its
        // handle, so unregistering it would leave the toggle-on path pointing at a dead family.
        if (!isEmbedded
            && !string.IsNullOrWhiteSpace(settings.FontPath)
            && File.Exists(settings.FontPath))
            RemoveFontResourceEx(settings.FontPath, FR_PRIVATE, IntPtr.Zero);

        settings.UseCustomFont = false;
        if (!isEmbedded)
        {
            settings.FontName = "";
            settings.FontPath = "";
        }
        settings.Save();
    }

    /// <summary>Family name from the font's 'name' table, no GDI required.
    /// sfnt tables are big-endian, so every integer is assembled byte by byte.
    /// DirectWrite keys a family by the typographic name (ID 16) when the font
    /// declares one, so a ms-appx source must use it or the lookup silently falls
    /// back to the system font. ID 1 is the legacy fallback.</summary>
    public static string? ReadFamilyName(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var header = Read(fs, 16);
            if (header is null || header.Length < 16) return null;

            var tag = BeU32(header, 0);
            long tableDirOffset;
            int numTables;

            if (tag == 0x74746366) // 'ttcf' collection: use the first font's table directory
            {
                var ttc = Read(fs, 16);
                if (ttc is null) return null;
                tableDirOffset = BeU32(ttc, 12);
                fs.Seek(tableDirOffset + 4, SeekOrigin.Begin);
                var dir = Read(fs, 2);
                if (dir is null) return null;
                numTables = BeU16(dir, 0);
            }
            else
            {
                // Records live 12 bytes into the table directory, and for a plain sfnt
                // the directory itself starts at byte 12 — so the seek adds nothing here.
                tableDirOffset = 0;
                numTables = BeU16(header, 4);
            }

            fs.Seek(tableDirOffset + 12, SeekOrigin.Begin);
            var records = Read(fs, numTables * 16);
            if (records is null) return null;

            long nameOffset = -1;
            int nameLength = 0;
            for (var i = 0; i < numTables; i++)
            {
                var p = i * 16;
                if (p + 16 > records.Length) break;
                if (records[p] == 'n' && records[p + 1] == 'a' && records[p + 2] == 'm' && records[p + 3] == 'e')
                {
                    nameOffset = BeU32(records, p + 8);
                    nameLength = (int)BeU32(records, p + 12);
                }
            }
            if (nameOffset < 0 || nameLength <= 0) return null;

            fs.Seek(nameOffset, SeekOrigin.Begin);
            var bytes = Read(fs, Math.Min(nameLength, 1 << 20));
            if (bytes is null || bytes.Length < 6) return null;

            int count = BeU16(bytes, 2);
            int stringOffset = BeU16(bytes, 4);

            string? windows = null, unicode = null, mac = null;
            string? winTypo = null, uniTypo = null, macTypo = null;
            for (var i = 0; i < count; i++)
            {
                var p = 6 + i * 12;
                if (p + 12 > bytes.Length) break;
                int platform = BeU16(bytes, p);
                int language = BeU16(bytes, p + 4);
                int nameId = BeU16(bytes, p + 6);
                int length = BeU16(bytes, p + 8);
                int offset = BeU16(bytes, p + 10);

                if (nameId != 1 && nameId != 16) continue;
                var start = stringOffset + offset;
                if (start + length > bytes.Length) continue;

                var text = platform is 0 or 3
                    ? Encoding.BigEndianUnicode.GetString(bytes, start, length)
                    : Encoding.UTF8.GetString(bytes, start, length);
                text = text.Trim('\0').Trim();
                if (text.Length == 0) continue;

                if (platform == 3 && language == 0x409)
                {
                    if (nameId == 16) winTypo ??= text; else windows ??= text;
                }
                else if (platform == 0)
                {
                    if (nameId == 16) uniTypo ??= text; else unicode ??= text;
                }
                else if (platform == 1)
                {
                    if (nameId == 16) macTypo ??= text; else mac ??= text;
                }
            }
            return winTypo ?? windows ?? uniTypo ?? unicode ?? macTypo ?? mac;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static byte[]? Read(FileStream fs, int count)
    {
        var buffer = new byte[count];
        var read = 0;
        while (read < count)
        {
            var n = fs.Read(buffer, read, count - read);
            if (n <= 0) break;
            read += n;
        }
        return read == count ? buffer : null;
    }

    private static int BeU16(byte[] b, int i) => (b[i] << 8) | b[i + 1];

    private static long BeU32(byte[] b, int i) =>
        ((long)b[i] << 24) | ((long)b[i + 1] << 16) | ((long)b[i + 2] << 8) | b[i + 3];
}
