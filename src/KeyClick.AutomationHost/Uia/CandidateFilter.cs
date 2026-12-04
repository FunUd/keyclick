using System.Windows;
using System.Windows.Automation;
using KeyClick.Contracts.Models;

namespace KeyClick.AutomationHost.Uia;

/// <summary>
/// Evaluates candidate eligibility and handles RuntimeId/fallback deduplication and parent-child pruning.
/// </summary>
public interface ICandidateFilter
{
    bool IsBoundsEligible(ScreenRect elementBounds, ScreenRect windowBounds);
    string BuildDeduplicationKey(int[]? runtimeId, string controlTypeName, ScreenRect bounds, string? automationId);
    bool AreParentAndChildRedundant(CandidateDto parent, CandidateDto child);
}

/// <summary>
/// Default candidate eligibility and deduplication filter per spec Sections 8.3 and 8.5.
/// </summary>
public sealed class CandidateFilter : ICandidateFilter
{
    private const double MinElementSizePx = 2.0;
    private const double IdenticalBoundsTolerancePx = 2.0;

    public static bool TryExtractScreenRect(AutomationElement element, out ScreenRect rect)
    {
        rect = default;
        Rect bounding = element.Current.BoundingRectangle;
        return TryExtractScreenRect(bounding, out rect);
    }

    public static bool TryExtractScreenRect(Rect bounding, out ScreenRect rect)
    {
        rect = default;
        if (bounding.IsEmpty)
        {
            return false;
        }

        ScreenRect converted = new(bounding.Left, bounding.Top, bounding.Width, bounding.Height);
        if (!converted.IsValid)
        {
            return false;
        }

        rect = converted;
        return true;
    }

    public bool IsBoundsEligible(ScreenRect elementBounds, ScreenRect windowBounds)
    {
        if (!elementBounds.IsValid || !windowBounds.IsValid)
        {
            return false;
        }

        if (elementBounds.Width < MinElementSizePx || elementBounds.Height < MinElementSizePx)
        {
            return false;
        }

        ScreenRect intersection = elementBounds.Intersect(windowBounds);
        return intersection.IsValid &&
               intersection.Width >= MinElementSizePx &&
               intersection.Height >= MinElementSizePx;
    }

    public string BuildDeduplicationKey(
        int[]? runtimeId,
        string controlTypeName,
        ScreenRect bounds,
        string? automationId)
    {
        if (runtimeId is { Length: > 0 })
        {
            return "rid:" + string.Join('.', runtimeId);
        }

        return FormattableString.Invariant(
            $"fb:{controlTypeName}:{Math.Round(bounds.Left)}:{Math.Round(bounds.Top)}:{Math.Round(bounds.Width)}:{Math.Round(bounds.Height)}:{automationId ?? string.Empty}");
    }

    public bool AreParentAndChildRedundant(CandidateDto parent, CandidateDto child)
    {
        if (parent.ActionKind != child.ActionKind)
        {
            return false;
        }

        return Math.Abs(parent.Bounds.Left - child.Bounds.Left) <= IdenticalBoundsTolerancePx &&
               Math.Abs(parent.Bounds.Top - child.Bounds.Top) <= IdenticalBoundsTolerancePx &&
               Math.Abs(parent.Bounds.Width - child.Bounds.Width) <= IdenticalBoundsTolerancePx &&
               Math.Abs(parent.Bounds.Height - child.Bounds.Height) <= IdenticalBoundsTolerancePx;
    }
}
