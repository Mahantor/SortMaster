using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace FileOrganizerPro.Controls;

/// <summary>Glyph + title + description row with a slot for a control on the far edge.</summary>
public sealed partial class SettingTile : UserControl
{
    public SettingTile()
    {
        InitializeComponent();
        // Dependency property defaults never raise the changed callback.
        IconGlyph.Glyph = Glyph;
        TitleText.Text = Title;
        DescText.Text = Description;
        ApplyTint(Tint);
    }

    public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register(
        nameof(Glyph), typeof(string), typeof(SettingTile),
        new PropertyMetadata("\uE8A5", (d, e) => ((SettingTile)d).IconGlyph.Glyph = (string)e.NewValue));

    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(SettingTile),
        new PropertyMetadata(string.Empty, (d, e) => ((SettingTile)d).TitleText.Text = (string)e.NewValue));

    public static readonly DependencyProperty DescriptionProperty = DependencyProperty.Register(
        nameof(Description), typeof(string), typeof(SettingTile),
        new PropertyMetadata(string.Empty, (d, e) => ((SettingTile)d).DescText.Text = (string)e.NewValue));

    public static readonly DependencyProperty TintProperty = DependencyProperty.Register(
        nameof(Tint), typeof(Color), typeof(SettingTile),
        new PropertyMetadata(Color.FromArgb(0xFF, 0x6E, 0x76, 0xF2), (d, e) => ((SettingTile)d).ApplyTint((Color)e.NewValue)));

    public static readonly DependencyProperty ControlProperty = DependencyProperty.Register(
        nameof(Control), typeof(object), typeof(SettingTile),
        new PropertyMetadata(null));

    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register(
        nameof(IsActive), typeof(bool), typeof(SettingTile),
        new PropertyMetadata(false, (d, e) => ((SettingTile)d).ApplyState()));

    public string Glyph { get => (string)GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Description { get => (string)GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }
    public Color Tint { get => (Color)GetValue(TintProperty); set => SetValue(TintProperty, value); }
    public object? Control { get => GetValue(ControlProperty); set => SetValue(ControlProperty, value); }

    /// <summary>An engaged option carries its glyph at full colour; a quiet one fades back.</summary>
    public bool IsActive { get => (bool)GetValue(IsActiveProperty); set => SetValue(IsActiveProperty, value); }

    private SolidColorBrush _on = null!;
    private SolidColorBrush _off = null!;

    private void ApplyTint(Color tint)
    {
        _on = new SolidColorBrush(tint);
        // Built once per tint, never per toggle: the brushes are derived from the literal
        // colour the page passed in, so no theme brush is resolved from code.
        _off = new SolidColorBrush(Color.FromArgb(0x8C, tint.R, tint.G, tint.B));
        ApplyState();
    }

    private void ApplyState() => IconGlyph.Foreground = IsActive ? _on : _off;
}
