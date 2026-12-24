using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace FileOrganizerPro.Services;

/// <summary>
/// Persistent settings, stored as %AppData%\Fluent\Fluent Sort Master\file_organizer_settings.json.
/// </summary>
public sealed class AppSettingsStore : INotifyPropertyChanged
{
    public static readonly Dictionary<string, string[]> DefaultFormats = new()
    {
        ["Programs"] = new[] { ".exe", ".msi", ".msix", ".msu", ".appx", ".apk", ".xapk", ".apkm", ".ipa", ".deb", ".rpm", ".appimage", ".flatpak", ".snap", ".pkg", ".sh", ".bat", ".com", ".bin" },
        ["Addons"] = new[] { ".crx", ".xpi" },
        ["Scripts"] = new[] { ".py", ".js", ".rb", ".pl", ".php", ".lua", ".go", ".rs", ".swift", ".kt" },
        ["Videos"] = new[] { ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".flv", ".webm", ".m4v", ".mpg" },
        ["Music"] = new[] { ".mp3", ".wav", ".flac", ".aac", ".ogg", ".m4a", ".wma", ".opus" },
        ["Compressed"] = new[] { ".zip", ".rar", ".7z", ".tar", ".gz", ".bz2", ".xz", ".zst" },
        ["Documents"] = new[] { ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".rtf", ".html", ".mht" },
        ["Images"] = new[] { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".svg", ".webp", ".ico" },
        ["3D Models"] = new[] { ".obj", ".fbx", ".blend", ".3ds", ".stl", ".gltf" },
        ["Databases"] = new[] { ".db", ".sqlite", ".sql", ".mdb", ".accdb" },
        ["Design"] = new[] { ".psd", ".ai", ".xd", ".fig", ".sketch", ".afdesign" },
        ["Disks"] = new[] { ".iso", ".img", ".dmg", ".vhd", ".vhdx", ".vmdk", ".vdi", ".qcow2", ".ova", ".ovf" },
    };

    public static readonly Dictionary<string, string[]> PlatformExtensions = new()
    {
        ["Windows"] = new[] { ".exe", ".msi", ".msix", ".msu", ".appx", ".bat", ".com" },
        ["Android"] = new[] { ".apk", ".xapk", ".apkm" },
        ["iPhone"] = new[] { ".ipa" },
        ["Linux"] = new[] { ".deb", ".rpm", ".appimage", ".flatpak", ".snap", ".sh", ".bin" },
        ["Other"] = new[] { ".pkg" },
    };

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string BaseDir { get; } = AppContext.BaseDirectory;

    // Data lives under Roaming rather than beside the exe, so settings and the fonts the user
    // imports survive a rebuild, a moved app folder, or a cleaned build output.
    public static string DataDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Fluent", "Fluent Sort Master");
    public static string FontsDir { get; } = Path.Combine(DataDir, "fonts");
    private static string SettingsFile { get; } = Path.Combine(DataDir, "file_organizer_settings.json");

    // Where earlier names of the app kept the same two things, newest first. Copied over once, on
    // the first launch under the new name; the old folders are left untouched so nothing that the
    // user saved is ever destroyed by a rename.
    private static string[] LegacyDataDirs { get; } =
    {
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Fluent", "Fluent File Organizer"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "FileOrganizerPro"),
    };

    private static readonly (string Family, string Path)? BundledFont = FontService.BundledFont();

    private Dictionary<string, List<string>> _formats = new();
    private string _themeMode = "dark";
    private bool _flattenToRoot;
    private List<string> _recentFolders = new();
    private string _language = "en";
    private bool _detectDuplicates = true;
    private bool _dryRun;
    private bool _restoring;
    private bool _useCustomFont = BundledFont is not null;
    private string _fontName = BundledFont?.Family ?? "";
    private string _fontPath = BundledFont?.Path ?? "";

    public event PropertyChangedEventHandler? PropertyChanged;

    private AppSettingsStore() { }

    public static AppSettingsStore Load()
    {
        var s = new AppSettingsStore();
        Directory.CreateDirectory(DataDir);
        Directory.CreateDirectory(FontsDir);
        MigrateLegacyData();
        s.Read();
        s.Save();
        return s;
    }

    private static void MigrateLegacyData()
    {
        try
        {
            foreach (var legacy in LegacyDataDirs)
            {
                if (!Directory.Exists(legacy)) continue;

                var legacySettings = Path.Combine(legacy, "file_organizer_settings.json");
                if (!File.Exists(SettingsFile) && File.Exists(legacySettings))
                    File.Copy(legacySettings, SettingsFile);

                var legacyFonts = Path.Combine(legacy, "fonts");
                if (!Directory.Exists(legacyFonts)) continue;
                foreach (var file in Directory.EnumerateFiles(legacyFonts))
                {
                    var target = Path.Combine(FontsDir, Path.GetFileName(file));
                    if (!File.Exists(target)) File.Copy(file, target);
                }
            }
        }
        catch (IOException)
        {
            // A failed migration must not stop the app from starting with defaults.
        }
    }

    private void Read()
    {
        // Restoring assigns through the public setters, and several of those persist. Without the
        // flag a mid-read write would store the fields that have not been restored yet - the user's
        // font and recent folders would come back as defaults after a restart.
        _restoring = true;
        try
        {
            Formats = new Dictionary<string, List<string>>(
                DefaultFormats.ToDictionary(k => k.Key, v => v.Value.ToList()));

            if (File.Exists(SettingsFile))
            {
                var root = JsonNode.Parse(File.ReadAllText(SettingsFile))?.AsObject() ?? new JsonObject();

                if (root["formats"] is JsonObject formats)
                {
                    var cleaned = new Dictionary<string, List<string>>();
                    foreach (var (key, value) in formats)
                    {
                        if (value is not JsonArray arr) continue;
                        var list = arr.OfType<JsonNode>()
                                      .Select(n => n.GetValue<string>().Trim())
                                      .Where(x => x.Length > 0)
                                      .ToList();
                        cleaned[key.Trim()] = list;
                    }
                    if (cleaned.Count > 0) Formats = cleaned;
                }

                ThemeMode = RootString(root, "theme_mode", "dark");
                Language = RootString(root, "language", "en");
                FlattenToRoot = RootBool(root, "flatten_to_root", false);
                DetectDuplicates = RootBool(root, "detect_duplicates", true);
                DryRun = RootBool(root, "dry_run", false);
                UseCustomFont = RootBool(root, "use_custom_font", BundledFont is not null);
                FontName = RootString(root, "font_name", BundledFont?.Family ?? "");
                FontPath = FontService.ResolveFontPath(RootString(root, "font_path", BundledFont?.Path ?? ""));
                if (root["recent_folders"] is JsonArray rec)
                    RecentFolders = rec.OfType<JsonNode>().Select(n => n.GetValue<string>()).ToList();
            }
        }
        catch
        {
            Formats = new Dictionary<string, List<string>>(
                DefaultFormats.ToDictionary(k => k.Key, v => v.Value.ToList()));
        }
        finally
        {
            _restoring = false;
        }
    }

    private static string RootString(JsonObject o, string key, string fallback)
    {
        try
        {
            var value = o[key]?.GetValue<string>();
            return string.IsNullOrEmpty(value) ? fallback : value;
        }
        catch (JsonException) { return fallback; }
    }

    private static bool RootBool(JsonObject o, string key, bool fallback)
    {
        try { return o[key]?.GetValue<bool>() ?? fallback; }
        catch (JsonException) { return fallback; }
    }

    private static JsonArray ToJsonArray(IEnumerable<string> items) =>
        new(items.Select(i => (JsonNode?)JsonValue.Create(i)).ToArray());

    public Dictionary<string, List<string>> Formats
    {
        get => _formats;
        set { _formats = value; Raise(nameof(Formats)); }
    }

    public string ThemeMode
    {
        get => _themeMode;
        set { _themeMode = value; Raise(nameof(ThemeMode)); Raise(nameof(IsDark)); Save(); }
    }

    public bool IsDark => ThemeMode != "light";

    public bool FlattenToRoot
    {
        get => _flattenToRoot;
        set { _flattenToRoot = value; Raise(nameof(FlattenToRoot)); }
    }

    public string Language
    {
        get => _language;
        set { _language = value; Raise(nameof(Language)); }
    }

    public bool DetectDuplicates
    {
        get => _detectDuplicates;
        set { _detectDuplicates = value; Raise(nameof(DetectDuplicates)); }
    }

    /// <summary>Preview mode: run the whole plan without touching a single file.</summary>
    public bool DryRun
    {
        get => _dryRun;
        set { _dryRun = value; Raise(nameof(DryRun)); Save(); }
    }

    public bool UseCustomFont
    {
        get => _useCustomFont;
        set { _useCustomFont = value; Raise(nameof(UseCustomFont)); }
    }

    public string FontName
    {
        get => _fontName;
        set { _fontName = value; Raise(nameof(FontName)); }
    }

    public string FontPath
    {
        get => _fontPath;
        set { _fontPath = value; Raise(nameof(FontPath)); }
    }

    public List<string> RecentFolders
    {
        get => _recentFolders;
        set { _recentFolders = value; Raise(nameof(RecentFolders)); }
    }

    public bool RightToLeft => Language is "fa" or "ar";

    public void AddRecentFolder(string path)
    {
        var list = new List<string>(RecentFolders);
        list.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        list.Insert(0, path);
        RecentFolders = list.Take(10).ToList();
        Save();
    }

    public string? GetCategory(string extension)
    {
        var ext = extension.Trim().ToLowerInvariant();
        foreach (var (category, extensions) in Formats)
        {
            if (extensions.Any(e => string.Equals(e.Trim(), ext, StringComparison.OrdinalIgnoreCase)))
                return category;
        }
        return null;
    }

    public static string? GetPlatformForExtension(string extension)
    {
        var ext = extension.ToLowerInvariant();
        foreach (var (platform, extensions) in PlatformExtensions)
        {
            if (extensions.Contains(ext)) return platform;
        }
        return null;
    }

    public string Tr(string key) => Loc.Get(key, Language);

    public void Save()
    {
        if (_restoring) return;
        try
        {
            var formatsNode = new JsonObject();
            foreach (var (category, extensions) in Formats)
                formatsNode[category] = ToJsonArray(extensions);

            var root = new JsonObject
            {
                ["formats"] = formatsNode,
                ["dark_mode"] = IsDark,
                ["theme_mode"] = ThemeMode,
                ["flatten_to_root"] = FlattenToRoot,
                ["recent_folders"] = ToJsonArray(RecentFolders),
                ["language"] = Language,
                ["detect_duplicates"] = DetectDuplicates,
                ["dry_run"] = DryRun,
                ["use_custom_font"] = UseCustomFont,
                ["font_name"] = FontName,
                ["font_path"] = FontService.ToStoredFontPath(FontPath),
            };
            Directory.CreateDirectory(DataDir);
            File.WriteAllText(SettingsFile, root.ToJsonString(JsonOpts));
        }
        catch (IOException)
        {
            // Settings are best-effort; never crash the organizer over them.
        }
    }

    public void ResetFormatsToDefaults()
    {
        Formats = new Dictionary<string, List<string>>(
            DefaultFormats.ToDictionary(k => k.Key, v => v.Value.ToList()));
        Save();
    }

    private void Raise(string name) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
