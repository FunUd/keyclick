using KeyClick.App.Overlay;
using KeyClick.AutomationHost.Uia;
using KeyClick.Contracts.Models;
using KeyClick.Core.Hint;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KeyClick.Core.Tests;

[TestClass]
public sealed class OverlayAndFilterTests
{
    [TestMethod]
    public void OverlayPositioner_ConvertsNegativeCoordinatesAndDpiScaling()
    {
        OverlayPositioner positioner = new();
        ScreenRect windowBounds = new(-1920, -200, 1200, 900);
        HintAssignment a = new("AA", new CandidateDto(1, new ScreenRect(-1770, -50, 100, 40), "Button", UiaActionKind.Invoke));

        IReadOnlyList<PositionedHintBadge> badges = positioner.ComputeLayout(
            windowBounds,
            dpiScaleX: 1.5,
            dpiScaleY: 1.5,
            [a],
            showControlTypeInDebug: false);

        Assert.AreEqual(1, badges.Count);
        Assert.AreEqual(100.0, badges[0].Left, 0.01); // (-1770 - -1920) / 1.5 = 100
        Assert.AreEqual(100.0, badges[0].Top, 0.01);  // (-50 - -200) / 1.5 = 100
    }

    [TestMethod]
    public void OverlayPositioner_AvoidsBadgeOverlapForAdjacentCandidates()
    {
        OverlayPositioner positioner = new();
        ScreenRect windowBounds = new(0, 0, 800, 600);
        HintAssignment a1 = new("AA", new CandidateDto(1, new ScreenRect(50, 50, 40, 20), "Button", UiaActionKind.Invoke));
        HintAssignment a2 = new("AS", new CandidateDto(2, new ScreenRect(52, 52, 40, 20), "Button", UiaActionKind.Invoke));

        IReadOnlyList<PositionedHintBadge> badges = positioner.ComputeLayout(windowBounds, 1.0, 1.0, [a1, a2], false);

        Assert.AreEqual(2, badges.Count);
        bool overlaps = badges[0].Left < badges[1].Left + badges[1].Width &&
                        badges[0].Left + badges[0].Width > badges[1].Left &&
                        badges[0].Top < badges[1].Top + badges[1].Height &&
                        badges[0].Top + badges[0].Height > badges[1].Top;
        Assert.IsFalse(overlaps, "Adjacent badges should be nudged apart.");
    }

    [TestMethod]
    public void CandidateFilter_DeduplicatesAndDetectsRedundantParentChild()
    {
        CandidateFilter filter = new();
        string k1 = filter.BuildDeduplicationKey([1, 2, 3], "Button", new ScreenRect(10, 10, 80, 24), "btnOk");
        string k2 = filter.BuildDeduplicationKey([1, 2, 3], "Button", new ScreenRect(10, 10, 80, 24), "btnOk");
        Assert.AreEqual(k1, k2);

        CandidateDto parent = new(1, new ScreenRect(10, 10, 80, 24), "Custom", UiaActionKind.Invoke);
        CandidateDto child = new(2, new ScreenRect(11, 10, 79, 24), "Button", UiaActionKind.Invoke);
        Assert.IsTrue(filter.AreParentAndChildRedundant(parent, child));
    }
}
