using Microsoft.UI.Xaml.Media;

namespace FileOrganizerPro.Models;

public sealed record LogLine(string Time, string Text, SolidColorBrush Tint);

public sealed record CategoryItem(string Name, int Count, string Initial, SolidColorBrush Tint);
