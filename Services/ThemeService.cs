using System.IO;
using System.Security;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace FileOrganizerPro.Services;

/// <summary>
/// Swaps the merged palette dictionary at runtime (ThemeResource references
/// re-resolve, so every bound surface repaints without rebuilding pages) and
/// publishes the resolved font through the app-level theme font keys.
/// </summary>
public static class ThemeService
{
    private const string DarkUri = "ms-appx:///Styles/Palette.Dark.xaml";
    private const string LightUri = "ms-appx:///Styles/Palette.Light.xaml";
    private static int _paletteIndex = 1;
    private static int _fontIndex = -1;
    private static bool _isDark = true;

    public static bool IsDark => _isDark;

    public static void Initialize()
    {
        var dictionaries = Application.Current.Resources.MergedDictionaries;
        for (var i = 0; i < dictionaries.Count; i++)
        {
            if (dictionaries[i].Source?.ToString().Contains("Palette.", StringComparison.OrdinalIgnoreCase) == true)
            {
                _paletteIndex = i;
                break;
            }
        }

        // Last so it shadows the font keys coming from XamlControlsResources.
        _fontIndex = dictionaries.Count;
        dictionaries.Add(new ResourceDictionary());
    }

    public static void Apply(AppSettingsStore settings, FrameworkElement root, Control? fontHost)
    {
        _isDark = settings.ThemeMode switch
        {
            "light" => false,
            "auto" => !IsSystemLight(),
            _ => true,
        };

        var target = new Uri(_isDark ? DarkUri : LightUri);
        var dictionaries = Application.Current.Resources.MergedDictionaries;
        if (dictionaries[_paletteIndex].Source != target)
            dictionaries[_paletteIndex] = new ResourceDictionary { Source = target };

        root.RequestedTheme = _isDark ? ElementTheme.Dark : ElementTheme.Light;
        ApplyFont(settings, fontHost);
    }

    /// <summary>True when the system app mode is light (registry AppsUseLightTheme).</summary>
    public static bool IsSystemLight()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int v && v != 0;
        }
        catch (SecurityException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
        catch (PlatformNotSupportedException)
        {
            return false;
        }
    }

    public static void ApplyFont(AppSettingsStore settings, Control? fontHost)
    {
        var family = ResolveFamily(settings);
        var font = new FontFamily(family);

        // XamlAutoFontFamily is the default for text and ContentControlThemeFontFamily
        // the one for controls; overriding both re-skins the whole app. Writing these keys
        // onto Application.Current.Resources only reaches controls created afterwards, so
        // the whole dictionary is swapped — the same lever the palette swap uses — which is
        // what makes already-painted text re-resolve.
        var dictionaries = Application.Current.Resources.MergedDictionaries;
        var fonts = new ResourceDictionary
        {
            ["AppFont"] = font,
            ["XamlAutoFontFamily"] = font,
            ["ContentControlThemeFontFamily"] = font,
        };
        if (_fontIndex >= 0 && _fontIndex < dictionaries.Count)
            dictionaries[_fontIndex] = fonts;
        else
        {
            _fontIndex = dictionaries.Count;
            dictionaries.Add(fonts);
        }

        if (fontHost is not null)
        {
            fontHost.FontFamily = font;
            fontHost.FontSize = 14;
        }
    }

    private static string ResolveFamily(AppSettingsStore settings)
    {
        // DirectWrite only reads font files, so a picked file is referenced as a
        // ms-appx source (unpackaged apps resolve that under the executable folder).
        if (settings.UseCustomFont && !string.IsNullOrWhiteSpace(settings.FontName))
        {
            return !string.IsNullOrWhiteSpace(settings.FontPath) && File.Exists(settings.FontPath)
                ? FontSource(settings.FontName, settings.FontPath)
                : settings.FontName;
        }

        var preferred = settings.RightToLeft
            ? new[] { "Vazirmatn", "Tahoma", "Segoe UI" }
            : new[] { "Segoe UI Variable Text", "Segoe UI" };

        foreach (var name in preferred)
        {
            if (FontService.IsAvailable(name)) return name;
        }
        return "Segoe UI";
    }

    private static string FontSource(string family, string path)
    {
        var root = AppContext.BaseDirectory.TrimEnd('\\', '/');
        var full = Path.GetFullPath(path);
        if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return family;

        var relative = full[(root.Length + 1)..].Replace(Path.DirectorySeparatorChar, '/');
        return $"ms-appx:///{relative}#{family}";
    }
}
