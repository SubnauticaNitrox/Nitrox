using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Avalonia.Xaml.Interactivity;

namespace Nitrox.Launcher.Models.Behaviors;

/// <summary>
/// Animates vertical mouse-wheel scrolling of a <see cref="ScrollViewer"/> using <see cref="TopLevel.RequestAnimationFrame"/>.
/// </summary>
public partial class SmoothScrollBehavior : StyledElementBehavior<ScrollViewer>
{
    private const double ANIMATION_DURATION_MS = 170;
    private const double EDGE_TOLERANCE = 0.5;

    private static readonly SineEaseOut scrollEasing = new();

    private long animationStartTimestamp;
    private bool isAnimating;
    private bool isFrameRequested;
    private double startOffset;
    private double targetOffset;

    private ScrollContentPresenter? scp;

    [GeneratedDirectProperty]
    public partial double ScrollStepSize { get; set; } = 100;

    protected override void OnAttached()
    {
        base.OnAttached();
        AssociatedObject!.AddHandler(InputElement.PointerWheelChangedEvent, OnPointerWheelChanged, RoutingStrategies.Tunnel | RoutingStrategies.Bubble);
        AssociatedObject.Loaded += AssociatedObject_Loaded;
    }

    protected override void OnDetaching()
    {
        base.OnDetaching();
        isAnimating = false;
        scp = null;
        AssociatedObject!.Loaded -= AssociatedObject_Loaded;
        AssociatedObject.RemoveHandler(InputElement.PointerWheelChangedEvent, OnPointerWheelChanged);
    }

    private void AssociatedObject_Loaded(object? sender, RoutedEventArgs e)
    {
        if (AssociatedObject is null)
        {
            return;
        }

        scp = AssociatedObject.Presenter as ScrollContentPresenter;
        AssociatedObject.Loaded -= AssociatedObject_Loaded;
    }

    private void OnPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (!IsEnabled)
        {
            e.Handled = !scp?.IsScrollChainingEnabled ?? false;
            return;
        }

        // Touchpads already send smooth per-pixel deltas: animating those adds lag, so let the presenter apply them directly
        if (e.PlatformDeltaInfo.Unit == PointerWheelPlatformDeltaUnit.Pixels)
        {
            isAnimating = false;
            return;
        }

        scp ??= AssociatedObject?.Presenter as ScrollContentPresenter;
        if (scp is null)
        {
            return;
        }

        // Leave horizontal gestures to horizontal scrolling when this presenter can scroll horizontally
        // otherwise Shift+wheel would stop scrolling a vertical-only list.
        if ((e.Delta.X != 0 || e.KeyModifiers.HasFlag(KeyModifiers.Shift)) &&
            scp.Extent.Width - scp.Viewport.Width > EDGE_TOLERANCE)
        {
            return;
        }

        // Walk from the event source to this presenter so nested ScrollViewers can consume events they can still scroll
        object? src = e.Source;
        while (src != null && !ReferenceEquals(src, scp))
        {
            if (src is ScrollContentPresenter nested)
            {
                if (CanNestedPresenterHandle(nested, e))
                {
                    return;
                }

                src = nested.GetVisualParent();
            }
            else if (src is Visual visual)
            {
                src = visual.GetVisualParent();
            }
            else
            {
                // Prevent infinite loop on non-visual elements
                break;
            }
        }

        if (!ReferenceEquals(src, scp))
        {
            e.Handled = !(src as ScrollContentPresenter)?.IsScrollChainingEnabled ?? false;
            return;
        }

        // Purely horizontal gesture so there's nothing to animate vertically
        if (e.Delta.Y == 0)
        {
            e.Handled = !scp.IsScrollChainingEnabled;
            return;
        }

        double x = scp.Offset.X;
        double y = scp.Offset.Y;
        double maxOffsetY = scp.Extent.Height - scp.Viewport.Height;

        ILogicalScrollable? scrollable = scp.Child as ILogicalScrollable;
        bool isLogical = scrollable?.IsLogicalScrollEnabled == true;
        if (maxOffsetY > 0)
        {
            double height = isLogical ? scrollable!.ScrollSize.Height : ScrollStepSize;
            y = double.Clamp(y - e.Delta.Y * height, 0, maxOffsetY);
        }

        Vector newOffset = SnapOffset(new Vector(x, y), e.Delta.Y, true);
        double step = double.Abs(newOffset.Y - scp.Offset.Y);
        if (step > 0)
        {
            AnimateScroll(e.Delta.Y > 0 ? -step : step);
        }

        bool offsetChanged = newOffset != scp.Offset;
        e.Handled = !scp.IsScrollChainingEnabled || offsetChanged;
    }

    private static bool CanNestedPresenterHandle(ScrollContentPresenter presenter, PointerWheelEventArgs e)
    {
        bool horizontal = e.Delta.X != 0 || e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        double delta = horizontal && e.Delta.X != 0 ? e.Delta.X : e.Delta.Y;
        double maxOffset = horizontal
            ? presenter.Extent.Width - presenter.Viewport.Width
            : presenter.Extent.Height - presenter.Viewport.Height;

        if (maxOffset <= EDGE_TOLERANCE)
        {
            return false;
        }

        // Positive delta always scrolls toward offset 0 on both axes
        double offset = horizontal ? presenter.Offset.X : presenter.Offset.Y;
        return delta > 0
            ? offset > EDGE_TOLERANCE
            : offset < maxOffset - EDGE_TOLERANCE;
    }

    private void AnimateScroll(double delta)
    {
        double currentOffset = AssociatedObject!.Offset.Y;
        double maxOffset = double.Max(0, AssociatedObject.Extent.Height - AssociatedObject.Viewport.Height);

        // Add new wheel steps to the pending target, clamped to the scrollable range
        double nextTarget = double.Clamp((isAnimating ? targetOffset : currentOffset) + delta, 0, maxOffset);
        if (Math.Abs(nextTarget - currentOffset) < double.Epsilon)
        {
            isAnimating = false;
            return;
        }

        targetOffset = nextTarget;
        startOffset = currentOffset;

        // Start the monotonic clock immediately so the very first animation frame already advances
        animationStartTimestamp = Stopwatch.GetTimestamp();
        isAnimating = true;
        RequestFrame();
    }

    private void RequestFrame()
    {
        // Rapid wheel events update the target without queuing another callback for the same frame
        if (isFrameRequested)
        {
            return;
        }

        if (TopLevel.GetTopLevel(AssociatedObject) is not { } topLevel)
        {
            isAnimating = false;
            return;
        }

        isFrameRequested = true;
        topLevel.RequestAnimationFrame(OnAnimationFrame);
    }

    private void OnAnimationFrame(TimeSpan _)
    {
        isFrameRequested = false;
        if (!isAnimating || AssociatedObject == null)
        {
            return;
        }

        double progress = double.Clamp(Stopwatch.GetElapsedTime(animationStartTimestamp).TotalMilliseconds / ANIMATION_DURATION_MS, 0, 1);
        double offset = progress >= 1 ? targetOffset : startOffset + scrollEasing.Ease(progress) * (targetOffset - startOffset);
        AssociatedObject.Offset = AssociatedObject.Offset.WithY(offset);

        if (progress >= 1)
        {
            isAnimating = false;
            return;
        }

        RequestFrame();
    }

    private static (double previous, double next) FindNearestSnapPoint(List<double> snapPoints, double value)
    {
        int point = snapPoints.BinarySearch(value, Comparer<double>.Default);
        double previousSnapPoint, nextSnapPoint;

        if (point < 0)
        {
            point = ~point;
            previousSnapPoint = snapPoints[int.Max(0, point - 1)];
            nextSnapPoint = point >= snapPoints.Count ? snapPoints.Last() : snapPoints[int.Max(0, point)];
        }
        else
        {
            previousSnapPoint = nextSnapPoint = snapPoints[int.Max(0, point)];
        }

        return (previousSnapPoint, nextSnapPoint);
    }

    private IScrollSnapPointsInfo? GetScrollSnapPointsInfo(object? content)
    {
        object? scrollable = scp!.Content switch
        {
            ItemsControl itemsControl => itemsControl.Presenter?.Panel,
            ItemsPresenter itemsPresenter => itemsPresenter.Panel,
            _ => content
        };

        return scrollable as IScrollSnapPointsInfo;
    }

    private Vector SnapOffset(Vector offset, double direction = 0, bool snapToNext = false)
    {
        if (scp!.VerticalSnapPointsType == SnapPointsType.None || (snapToNext && direction == 0) || GetScrollSnapPointsInfo(scp.Content) is not { } scrollSnapPointsInfo)
        {
            return offset;
        }

        bool areVerticalSnapPointsRegular = scrollSnapPointsInfo.AreVerticalSnapPointsRegular;
        List<double> verticalSnapPoints = [];
        double verticalSnapPoint = 0;
        double verticalSnapPointOffset = 0;

        if (areVerticalSnapPointsRegular)
        {
            verticalSnapPoint = scrollSnapPointsInfo.GetRegularSnapPoints(Orientation.Vertical, scp.VerticalSnapPointsAlignment, out verticalSnapPointOffset);
        }
        else
        {
            verticalSnapPoints = [..scrollSnapPointsInfo.GetIrregularSnapPoints(Orientation.Vertical, scp.VerticalSnapPointsAlignment)];
            if (verticalSnapPoints.Count == 0)
            {
                return offset;
            }
        }

        Vector diff = GetAlignmentDiff();
        double estimatedOffsetY = offset.Y + diff.Y;
        double previousSnapPoint, nextSnapPoint;

        if (areVerticalSnapPointsRegular)
        {
            previousSnapPoint = (int)(estimatedOffsetY / verticalSnapPoint) * verticalSnapPoint + verticalSnapPointOffset;
            nextSnapPoint = previousSnapPoint + verticalSnapPoint;
        }
        else
        {
            (previousSnapPoint, nextSnapPoint) = FindNearestSnapPoint(verticalSnapPoints, estimatedOffsetY);
        }

        double midPoint = (previousSnapPoint + nextSnapPoint) / 2;
        double nearestSnapPoint = snapToNext
            ? direction > 0 ? previousSnapPoint : nextSnapPoint
            : estimatedOffsetY < midPoint
                ? previousSnapPoint
                : nextSnapPoint;

        return offset.WithY(nearestSnapPoint - diff.Y);

        Vector GetAlignmentDiff()
        {
            Vector vector = default;

            switch (scp!.VerticalSnapPointsAlignment)
            {
                case SnapPointsAlignment.Center:
                    vector += new Vector(0, scp!.Viewport.Height / 2);
                    break;
                case SnapPointsAlignment.Far:
                    vector += new Vector(0, scp!.Viewport.Height);
                    break;
            }

            switch (scp!.HorizontalSnapPointsAlignment)
            {
                case SnapPointsAlignment.Center:
                    vector += new Vector(scp!.Viewport.Width / 2, 0);
                    break;
                case SnapPointsAlignment.Far:
                    vector += new Vector(scp!.Viewport.Width, 0);
                    break;
            }

            return vector;
        }
    }
}
