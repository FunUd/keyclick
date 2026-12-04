using KeyClick.Contracts.Models;
using KeyClick.Core.Hint;

namespace KeyClick.App.Overlay;

/// <summary>
/// Represents a hint badge positioned in overlay-local DIP coordinates.
/// </summary>
public sealed record PositionedHintBadge(
    HintAssignment Assignment,
    double Left,
    double Top,
    double Width,
    double Height,
    string DisplayText);

/// <summary>
/// Converts physical screen candidate bounds into overlay-local DIP coordinates,
/// avoids label collisions, and clamps badges inside the overlay viewport.
/// </summary>
public sealed class OverlayPositioner
{
    private const double CharWidthDip = 8.2;
    private const double HorizontalPaddingDip = 10.0;
    private const double BadgeHeightDip = 20.0;
    private const double MinGapDip = 2.0;

    public IReadOnlyList<PositionedHintBadge> ComputeLayout(
        ScreenRect windowBoundsPx,
        double dpiScaleX,
        double dpiScaleY,
        IReadOnlyList<HintAssignment> assignments,
        bool showControlTypeInDebug)
    {
        ArgumentNullException.ThrowIfNull(assignments);

        if (!windowBoundsPx.IsValid || assignments.Count == 0)
        {
            return [];
        }

        double scaleX = dpiScaleX > 0 && double.IsFinite(dpiScaleX) ? dpiScaleX : 1.0;
        double scaleY = dpiScaleY > 0 && double.IsFinite(dpiScaleY) ? dpiScaleY : 1.0;

        double overlayWidth = windowBoundsPx.Width / scaleX;
        double overlayHeight = windowBoundsPx.Height / scaleY;

        List<PositionedHintBadge> placed = new(assignments.Count);

        foreach (HintAssignment item in assignments)
        {
            string displayText = showControlTypeInDebug
                ? $"{item.Label}:{item.Candidate.ControlTypeName}"
                : item.Label;

            double badgeWidth = Math.Max(26.0, displayText.Length * CharWidthDip + HorizontalPaddingDip);
            double badgeHeight = BadgeHeightDip;

            double anchorLeft = (item.Candidate.Bounds.Left - windowBoundsPx.Left) / scaleX;
            double anchorTop = (item.Candidate.Bounds.Top - windowBoundsPx.Top) / scaleY;

            (double finalLeft, double finalTop) = ResolveNonOverlappingPosition(
                anchorLeft,
                anchorTop,
                badgeWidth,
                badgeHeight,
                overlayWidth,
                overlayHeight,
                placed);

            placed.Add(new PositionedHintBadge(item, finalLeft, finalTop, badgeWidth, badgeHeight, displayText));
        }

        return placed;
    }

    private static (double Left, double Top) ResolveNonOverlappingPosition(
        double anchorLeft,
        double anchorTop,
        double width,
        double height,
        double overlayWidth,
        double overlayHeight,
        List<PositionedHintBadge> placed)
    {
        double clampedBaseLeft = Clamp(anchorLeft, 0, Math.Max(0, overlayWidth - width));
        double clampedBaseTop = Clamp(anchorTop, 0, Math.Max(0, overlayHeight - height));

        // Skip expensive collision search when badge count is very high so rendering remains fast.
        if (placed.Count > 600)
        {
            return (clampedBaseLeft, clampedBaseTop);
        }

        double stepX = width + MinGapDip;
        double stepY = height + MinGapDip;

        ReadOnlySpan<(double dx, double dy)> offsets =
        [
            (0, 0),
            (stepX, 0),
            (0, stepY),
            (-stepX, 0),
            (0, -stepY),
            (stepX, stepY),
            (-stepX, stepY),
            (stepX, -stepY)
        ];

        foreach ((double dx, double dy) in offsets)
        {
            double candidateLeft = Clamp(anchorLeft + dx, 0, Math.Max(0, overlayWidth - width));
            double candidateTop = Clamp(anchorTop + dy, 0, Math.Max(0, overlayHeight - height));

            if (!OverlapsAny(candidateLeft, candidateTop, width, height, placed))
            {
                return (candidateLeft, candidateTop);
            }
        }

        return (clampedBaseLeft, clampedBaseTop);
    }

    private static bool OverlapsAny(
        double left,
        double top,
        double width,
        double height,
        List<PositionedHintBadge> placed)
    {
        double right = left + width;
        double bottom = top + height;

        // Check recent items first since candidates are sorted top-to-bottom.
        for (int i = placed.Count - 1; i >= 0; i--)
        {
            PositionedHintBadge other = placed[i];
            if (top - (other.Top + other.Height) > 40)
            {
                break;
            }

            bool intersects = left < other.Left + other.Width &&
                              right > other.Left &&
                              top < other.Top + other.Height &&
                              bottom > other.Top;
            if (intersects)
            {
                return true;
            }
        }

        return false;
    }

    private static double Clamp(double value, double min, double max) =>
        value < min ? min : (value > max ? max : value);
}
