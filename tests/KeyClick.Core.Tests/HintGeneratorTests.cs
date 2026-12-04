using KeyClick.Contracts.Models;
using KeyClick.Core.Configuration;
using KeyClick.Core.Hint;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KeyClick.Core.Tests;

[TestClass]
public sealed class HintGeneratorTests
{
    private readonly HintGenerator _generator = new();

    [TestMethod]
    [DataRow(1, 2)]
    [DataRow(26, 2)]
    [DataRow(27, 2)]
    [DataRow(676, 2)]
    [DataRow(677, 3)]
    [DataRow(5000, 3)]
    public void Generate_ProducesUniqueFixedLengthLabels(int count, int expectedLength)
    {
        List<CandidateDto> candidates = CreateCandidates(count);

        HintGenerationResult result = _generator.Generate(candidates, AppSettings.DefaultHintAlphabet);

        Assert.AreEqual(expectedLength, result.HintLength);
        Assert.AreEqual(count, result.Assignments.Count);

        HashSet<string> labels = new(StringComparer.Ordinal);
        foreach (HintAssignment item in result.Assignments)
        {
            Assert.AreEqual(expectedLength, item.Label.Length);
            Assert.IsTrue(labels.Add(item.Label), $"Duplicate label generated: {item.Label}");
        }
    }

    [TestMethod]
    public void Generate_ReturnsEmptyForZeroCandidates()
    {
        HintGenerationResult result = _generator.Generate([]);
        Assert.AreEqual(2, result.HintLength);
        Assert.AreEqual(0, result.Assignments.Count);
    }

    [TestMethod]
    public void Generate_ThrowsWhenExceedingThreeCharCapacity()
    {
        List<CandidateDto> candidates = CreateCandidates(17577);
        bool threw = false;
        try
        {
            _ = _generator.Generate(candidates);
        }
        catch (ArgumentOutOfRangeException)
        {
            threw = true;
        }

        Assert.IsTrue(threw);
    }

    private static List<CandidateDto> CreateCandidates(int count)
    {
        List<CandidateDto> list = new(count);
        for (int i = 1; i <= count; i++)
        {
            list.Add(new CandidateDto(i, new ScreenRect(i * 10, 10, 40, 20), "Button", UiaActionKind.Invoke));
        }

        return list;
    }
}
