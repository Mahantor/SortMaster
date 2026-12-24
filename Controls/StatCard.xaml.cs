using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace FileOrganizerPro.Controls;

/// <summary>One metric row: label on the reading edge, number on the far edge.</summary>
public sealed partial class StatCard : UserControl
{
    public StatCard()
    {
        InitializeComponent();
        // Dependency property defaults never raise the changed callback, so the
        // template parts are seeded from the current values here.
        ValueText.Text = Value;
        LabelText.Text = Label;
        BadgeText.Text = Badge;
        BadgeText.Visibility = string.IsNullOrEmpty(Badge) ? Visibility.Collapsed : Visibility.Visible;
        AutomationProperties.SetName(this, Label);
    }

    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(StatCard),
        new PropertyMetadata(string.Empty, (d, e) =>
        {
            var card = (StatCard)d;
            card.LabelText.Text = (string)e.NewValue;
            AutomationProperties.SetName(card, (string)e.NewValue);
        }));

    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(string), typeof(StatCard),
        new PropertyMetadata("0", (d, e) =>
        {
            var card = (StatCard)d;
            card.ValueText.Text = (string)e.NewValue;
            if (!Equals(e.NewValue, e.OldValue)) Fx.Pop(card.ValueText);
        }));

    public static readonly DependencyProperty BadgeProperty = DependencyProperty.Register(
        nameof(Badge), typeof(string), typeof(StatCard),
        new PropertyMetadata(string.Empty, (d, e) =>
        {
            var card = (StatCard)d;
            var text = (string)e.NewValue;
            card.BadgeText.Text = text;
            card.BadgeText.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
        }));

    public string Label { get => (string)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public string Value { get => (string)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public string Badge { get => (string)GetValue(BadgeProperty); set => SetValue(BadgeProperty, value); }
}
