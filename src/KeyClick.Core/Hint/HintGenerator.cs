using KeyClick.Contracts.Models;
using KeyClick.Core.Configuration;

namespace KeyClick.Core.Hint;

/// <summary>
/// Associates a generated hint label with its target UI candidate.
/// </summary>
public sealed record HintAssignment(string Label, CandidateDto Candidate);

/// <summary>
/// Output of hint generation for a set of sorted candidates.
/// </summary>
public sealed record HintGenerationResult(int HintLength, IReadOnlyList<HintAssignment> Assignments);

/// <summary>
/// Generates fixed-length, collision-free alphabetic hint labels for UI candidates.
/// </summary>
public interface IHintGenerator
{
    HintGenerationResult Generate(
        IReadOnlyList<CandidateDto> sortedCandidates,
        string alphabet = AppSettings.DefaultHintAlphabet,
        int minHintLength = AppSettings.DefaultMinHintLength);
}

/// <summary>
/// Deterministic hint label generator producing 2-character labels up to 676 candidates
/// and 3-character labels up to 17,576 candidates (for a 26-letter alphabet).
/// </summary>
public sealed class HintGenerator : IHintGenerator
{
    public HintGenerationResult Generate(
        IReadOnlyList<CandidateDto> sortedCandidates,
        string alphabet = AppSettings.DefaultHintAlphabet,
        int minHintLength = AppSettings.DefaultMinHintLength)
    {
        ArgumentNullException.ThrowIfNull(sortedCandidates);
        if (string.IsNullOrWhiteSpace(alphabet) || alphabet.Length < 2)
        {
            throw new ArgumentException("Hint alphabet must contain at least 2 characters.", nameof(alphabet));
        }

        string normalizedAlphabet = ValidateAlphabet(alphabet);

        if (minHintLength is < 2 or > 3)
        {
            throw new ArgumentOutOfRangeException(nameof(minHintLength), "Minimum hint length must be 2 or 3.");
        }

        int count = sortedCandidates.Count;
        if (count == 0)
        {
            return new HintGenerationResult(minHintLength, []);
        }

        int n = normalizedAlphabet.Length;
        int twoCharCapacity = n * n;
        int threeCharCapacity = n * n * n;

        int hintLength;
        if (minHintLength == 2 && count <= twoCharCapacity)
        {
            hintLength = 2;
        }
        else if (count <= threeCharCapacity)
        {
            hintLength = 3;
        }
        else
        {
            throw new ArgumentOutOfRangeException(
                nameof(sortedCandidates),
                $"Candidate count ({count}) exceeds maximum 3-letter capacity ({threeCharCapacity}).");
        }

        List<HintAssignment> assignments = new(count);
        char[] buffer = new char[hintLength];

        for (int index = 0; index < count; index++)
        {
            EncodeIndex(index, normalizedAlphabet, buffer);
            assignments.Add(new HintAssignment(new string(buffer), sortedCandidates[index]));
        }

        return new HintGenerationResult(hintLength, assignments);
    }

    private static string ValidateAlphabet(string raw)
    {
        string upper = raw.Trim().ToUpperInvariant();
        HashSet<char> seen = new(upper.Length);
        foreach (char c in upper)
        {
            if (c is < 'A' or > 'Z')
            {
                throw new ArgumentException($"Alphabet contains non-ASCII letter '{c}'.", nameof(raw));
            }

            if (!seen.Add(c))
            {
                throw new ArgumentException($"Alphabet contains duplicate letter '{c}'.", nameof(raw));
            }
        }

        return upper;
    }

    private static void EncodeIndex(int index, string alphabet, char[] buffer)
    {
        int baseN = alphabet.Length;
        int remaining = index;
        for (int pos = buffer.Length - 1; pos >= 0; pos--)
        {
            buffer[pos] = alphabet[remaining % baseN];
            remaining /= baseN;
        }
    }
}
