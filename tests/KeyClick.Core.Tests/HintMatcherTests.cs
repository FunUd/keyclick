using KeyClick.Contracts.Models;
using KeyClick.Core.Hint;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KeyClick.Core.Tests;

[TestClass]
public sealed class HintMatcherTests
{
    private readonly HintMatcher _matcher = new();

    private static IReadOnlyList<HintAssignment> SampleAssignments() =>
    [
        new("AA", new CandidateDto(1, new ScreenRect(0, 0, 20, 20), "Button", UiaActionKind.Invoke)),
        new("AS", new CandidateDto(2, new ScreenRect(30, 0, 20, 20), "Button", UiaActionKind.Invoke)),
        new("SA", new CandidateDto(3, new ScreenRect(60, 0, 20, 20), "Edit", UiaActionKind.Focus))
    ];

    [TestMethod]
    public void Match_FiltersPrefixCaseInsensitively()
    {
        HintMatchResult result = _matcher.Match(SampleAssignments(), 2, "a");
        Assert.AreEqual("A", result.Prefix);
        Assert.AreEqual(2, result.MatchingAssignments.Count);
        Assert.IsNull(result.ExactMatch);
        Assert.IsFalse(result.IsInvalidPrefix);
    }

    [TestMethod]
    public void Match_FindsExactMatchAtFullLength()
    {
        HintMatchResult result = _matcher.Match(SampleAssignments(), 2, "as");
        Assert.IsNotNull(result.ExactMatch);
        Assert.AreEqual(2, result.ExactMatch.Candidate.CandidateId);
        Assert.IsFalse(result.IsInvalidPrefix);
    }

    [TestMethod]
    public void Match_MarksInvalidWhenNoPrefixMatches()
    {
        HintMatchResult result = _matcher.Match(SampleAssignments(), 2, "Z");
        Assert.AreEqual(0, result.MatchingAssignments.Count);
        Assert.IsNull(result.ExactMatch);
        Assert.IsTrue(result.IsInvalidPrefix);
    }

    [TestMethod]
    public void Match_EmptyPrefixReturnsAllAssignments()
    {
        IReadOnlyList<HintAssignment> all = SampleAssignments();
        HintMatchResult result = _matcher.Match(all, 2, string.Empty);
        Assert.AreEqual(all.Count, result.MatchingAssignments.Count);
        Assert.IsFalse(result.IsInvalidPrefix);
    }
}
