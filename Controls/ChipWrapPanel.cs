using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace FileOrganizerPro.Controls;

/// <summary>
/// Lays children out left to right (right to left when the inherited FlowDirection says so),
/// wrapping on the available width. ItemsWrapGrid is the obvious choice and is not usable here:
/// every cell takes one shared width, so the widest token in the set decides whether the rest
/// get clipped.
/// </summary>
public sealed class ChipWrapPanel : Panel
{
    public static readonly DependencyProperty ColumnSpacingProperty = DependencyProperty.Register(
        nameof(ColumnSpacing), typeof(double), typeof(ChipWrapPanel), new PropertyMetadata(7.0));

    public static readonly DependencyProperty RowSpacingProperty = DependencyProperty.Register(
        nameof(RowSpacing), typeof(double), typeof(ChipWrapPanel), new PropertyMetadata(7.0));

    public double ColumnSpacing
    {
        get => (double)GetValue(ColumnSpacingProperty);
        set => SetValue(ColumnSpacingProperty, value);
    }

    public double RowSpacing
    {
        get => (double)GetValue(RowSpacingProperty);
        set => SetValue(RowSpacingProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double limit = double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width;
        double rowWidth = 0;
        double rowHeight = 0;
        double widest = 0;
        double height = 0;

        foreach (UIElement child in Children)
        {
            child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var size = child.DesiredSize;

            if (rowWidth > 0 && limit > 0 && rowWidth + size.Width > limit)
            {
                widest = Math.Max(widest, rowWidth - ColumnSpacing);
                height += rowHeight + RowSpacing;
                rowWidth = 0;
                rowHeight = 0;
            }

            rowWidth += size.Width + ColumnSpacing;
            rowHeight = Math.Max(rowHeight, size.Height);
        }

        widest = Math.Max(widest, Math.Max(0, rowWidth - ColumnSpacing));
        height += rowHeight;

        return new Size(limit > 0 ? Math.Min(widest, limit) : widest, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        bool rightToLeft = FlowDirection == FlowDirection.RightToLeft;
        double x = rightToLeft ? finalSize.Width : 0;
        double y = 0;
        double rowHeight = 0;

        foreach (UIElement child in Children)
        {
            double width = child.DesiredSize.Width;
            double height = child.DesiredSize.Height;
            bool occupied = rightToLeft ? x < finalSize.Width : x > 0;

            if (occupied && (rightToLeft ? x - width < 0 : x + width > finalSize.Width))
            {
                y += rowHeight + RowSpacing;
                rowHeight = 0;
                x = rightToLeft ? finalSize.Width : 0;
            }

            if (rightToLeft)
            {
                x -= width;
                child.Arrange(new Rect(x, y, width, height));
                x -= ColumnSpacing;
            }
            else
            {
                child.Arrange(new Rect(x, y, width, height));
                x += width + ColumnSpacing;
            }

            rowHeight = Math.Max(rowHeight, height);
        }

        return finalSize;
    }
}
