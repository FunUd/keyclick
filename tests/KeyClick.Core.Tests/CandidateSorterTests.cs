using KeyClick.Contracts.Models;
using KeyClick.Core.Hint;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KeyClick.Core.Tests;

[TestClass]
public sealed class CandidateSorterTests
{
    private readonly CandidateSorter _sorter = new();

    [TestMethod]
    public void Sort_OrdersWithinRowToleranceLeftToRight()
    {
        // Slightly misaligned buttons on the same visual toolbar row (within 12px)
        CandidateDto right = new(1, new ScreenRect(200, 100, 50, 24), "Button", UiaActionKind.Invoke);
        CandidateDto left = new(2, new ScreenRect(20, 106, 50, 24), "Button", UiaActionKind.Invoke);
        CandidateDto below = new(3, new ScreenRect(10, 150, 50, 24), "Button", UiaActionKind.Invoke);

        IReadOnlyList<CandidateDto> sorted = _sorter.Sort([right, below, left], rowTolerancePixels: 12);

        Assert.AreEqual(2, sorted[0].CandidateId);
        Assert.AreEqual(1, sorted[1].CandidateId);
        Assert.AreEqual(3, sorted[2].CandidateId);
    }

    [TestMethod]
    public void Sort_HandlesNegativeMonitorCoordinatesAndIdenticalBounds()
    {
        CandidateDto a = new(10, new ScreenRect(-800, -200, 40, 20), "Button", UiaActionKind.Invoke);
        CandidateDto b = new(5, new ScreenRect(-800, -200, 40, 20), "Button", UiaActionKind.Invoke);
        CandidateDto c = new(1, new ScreenRect(-1200, -200, 40, 20), "Button", UiaActionKind.Invoke);

        IReadOnlyList<CandidateDto> sorted = _sorter.Sort([a, b, c]);

        Assert.AreEqual(1, sorted[0].CandidateId);
        Assert.AreEqual(5, sorted[1].CandidateId);
        Assert.AreEqual(10, sorted[2].CandidateId);
    }
}
