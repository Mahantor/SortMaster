using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media.Animation;

namespace FileOrganizerPro.Controls;

/// <summary>
/// Micro animations for the shell and a UI-thread marshalling helper for engine events.
/// </summary>
public static class Fx
{
    private static readonly TimeSpan PopDuration = TimeSpan.FromMilliseconds(240);

    /// <summary>Small scale pulse, used when a counter changes.</summary>
    public static void Pop(FrameworkElement element)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var compositor = visual.Compositor;
        var animation = compositor.CreateScalarKeyFrameAnimation();
        animation.InsertKeyFrame(0f, 1.14f);
        animation.InsertKeyFrame(0.55f, 0.98f);
        animation.InsertKeyFrame(1f, 1f);
        animation.Duration = PopDuration;
        visual.StartAnimation("Scale.X", animation);
        visual.StartAnimation("Scale.Y", animation);
    }

    /// <summary>Tween an element's opacity and keep the result. A composition animation
    /// would snap back to the base value once it finishes, so this uses a held XAML animation.</summary>
    public static void Fade(UIElement element, double to, int milliseconds = 200)
    {
        var animation = new DoubleAnimation
        {
            From = element.Opacity,
            To = to,
            Duration = TimeSpan.FromMilliseconds(milliseconds),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        Storyboard.SetTarget(animation, element);
        Storyboard.SetTargetProperty(animation, nameof(UIElement.Opacity));

        var storyboard = new Storyboard { FillBehavior = FillBehavior.HoldEnd };
        storyboard.Children.Add(animation);
        storyboard.Begin();
    }

    public static void OnUi(DispatcherQueue queue, Action action)
    {
        if (queue.HasThreadAccess) action();
        else queue.TryEnqueue(new DispatcherQueueHandler(action));
    }
}
