using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Reactive;

namespace Nitrox.Launcher.Models.Design;

/// <summary>
///     Container class for our attached properties.
/// </summary>
public partial class NitroxAttached : AvaloniaObject
{
    internal static readonly AsyncCommandButtonTagger AsyncCommandButtonTagger;

    static NitroxAttached()
    {
        InputElement.LostFocusEvent.Raised.Subscribe(new AnonymousObserver<(object, RoutedEventArgs)>(HasUserInteractedOnNext));
        InputElement.TextInputEvent.Raised.Subscribe(new AnonymousObserver<(object, RoutedEventArgs)>(HasUserInteractedOnNext));
        AutoScrollToHomeProperty.Changed.AddClassHandler<ScrollViewer, bool>(OnAutoScrollToHomeChanged);
        PrimaryScrollWheelDirectionProperty.Changed.AddClassHandler<ScrollViewer, Orientation>(OnPrimaryScrollWheelDirectionChanged);
        IsNumericInputProperty.Changed.AddClassHandler<InputElement, bool>(OnIsNumericInputChanged);
        AsyncCommandButtonTagger = new AsyncCommandButtonTagger("busy");

        void HasUserInteractedOnNext((object Sender, RoutedEventArgs EventArgs) args)
        {
            if (args.Sender is InputElement element)
            {
                SetHasUserInteracted(element, true);
            }
        }
    }

    [GeneratedAttachedProperty(DefaultValue = 8d)]
    public static partial double GetGapWidth(RadioButton element);

    [GeneratedAttachedProperty]
    public static partial bool GetSelected(Interactive element);

    [GeneratedAttachedProperty]
    public static partial bool GetAutoScrollToHome(ScrollViewer element);

    /// <summary>
    ///     Changes scroll wheel input to move scroll viewer left and right if set to <see cref="Orientation.Horizontal" />.
    /// </summary>
    [GeneratedAttachedProperty(DefaultValue = Orientation.Vertical)]
    public static partial Orientation GetPrimaryScrollWheelDirection(ScrollViewer element);

    [GeneratedAttachedProperty]
    public static partial bool GetIsNumericInput(InputElement element);

    [GeneratedAttachedProperty]
    public static partial bool GetHasUserInteracted(InputElement element);

    [GeneratedAttachedProperty(DefaultValue = true)]
    public static partial bool GetUseCustomTitleBar(Window window);

    private static void OnAutoScrollToHomeChanged(ScrollViewer scrollViewer, AvaloniaPropertyChangedEventArgs<bool> e)
    {
        if (e.NewValue.GetValueOrDefault())
        {
            scrollViewer.AttachedToVisualTree += VisualAttached;
        }
        else
        {
            scrollViewer.AttachedToVisualTree -= VisualAttached;
        }

        static void VisualAttached(object sender, VisualTreeAttachmentEventArgs e) => (sender as ScrollViewer)?.ScrollToHome();
    }

    private static void OnPrimaryScrollWheelDirectionChanged(ScrollViewer scrollViewer, AvaloniaPropertyChangedEventArgs<Orientation> e)
    {
        switch (e.NewValue.GetValueOrDefault())
        {
            case Orientation.Horizontal:
                scrollViewer.PointerWheelChanged += RotatedOrientationWheelHandler;
                break;
            case Orientation.Vertical:
                scrollViewer.PointerWheelChanged -= RotatedOrientationWheelHandler;
                break;
        }

        static void RotatedOrientationWheelHandler(object sender, PointerWheelEventArgs e)
        {
            ScrollViewer scrollViewer = sender as ScrollViewer;
            if (scrollViewer == null)
            {
                return;
            }
            if (GetPrimaryScrollWheelDirection(scrollViewer) == Orientation.Vertical)
            {
                return;
            }

            if (e.Delta.Y < 0)
            {
                for (int i = 0; i <= -e.Delta.Y; i++)
                {
                    scrollViewer.LineRight();
                }
            }
            else
            {
                for (int i = 0; i <= e.Delta.Y; i++)
                {
                    scrollViewer.LineLeft();
                }
            }
            e.Handled = true;
        }
    }

    private static void OnIsNumericInputChanged(InputElement inputElement, AvaloniaPropertyChangedEventArgs<bool> e)
    {
        if (e.NewValue.GetValueOrDefault())
        {
            inputElement.KeyDown += OnKeyDown;
        }
        else
        {
            inputElement.KeyDown -= OnKeyDown;
        }

        static void OnKeyDown(object sender, KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Up:
                case Key.Down:
                    if (sender is not TextBox textBox)
                    {
                        throw new NotSupportedException($"{sender.GetType()} is not supported by property {nameof(IsNumericInputProperty)}");
                    }

                    string previousText = textBox.Text;
                    if (int.TryParse(textBox.Text, out int val))
                    {
                        val += e.Key == Key.Up ? 1 : -1;
                    }
                    textBox.Text = Math.Clamp(val, 0, int.MaxValue).ToString();
                    if (textBox.Text.Length > textBox.MaxLength)
                    {
                        textBox.Text = previousText;
                    }
                    break;
            }
        }
    }
}
