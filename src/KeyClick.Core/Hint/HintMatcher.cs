namespace KeyClick.Core.Hint;

/// <summary>
/// Result of evaluating a typed prefix against active hint assignments.
/// </summary>
public sealed record HintMatchResult(
    string Prefix,
    IReadOnlyList<HintAssignment> MatchingAssignments,
    HintAssignment? ExactMatch,
    bool IsInvalidPrefix);

/// <summary>
/// Evaluates typed hint prefixes against the active session's hint assignments.
/// </summary>
public interface IHintMatcher
{
    HintMatchResult Match(IReadOnlyList<HintAssignment> assignments, int hintLength, string prefix);
}

/// <summary>
/// Case-insensitive prefix matcher for fixed-length hint labels.
/// </summary>
public sealed class HintMatcher : IHintMatcher
{
    public HintMatchResult Match(IReadOnlyList<HintAssignment> assignments, int hintLength, string prefix)
    {
        ArgumentNullException.ThrowIfNull(assignments);

        string normalizedPrefix = string.IsNullOrEmpty(prefix)
            ? string.Empty
            : prefix.ToUpperInvariant();

        if (normalizedPrefix.Length == 0)
        {
            return new HintMatchResult(
                Prefix: string.Empty,
                MatchingAssignments: assignments,
                ExactMatch: null,
                IsInvalidPrefix: false);
        }

        List<HintAssignment> matches = [];
        HintAssignment? exact = null;

        foreach (HintAssignment item in assignments)
        {
            if (item.Label.StartsWith(normalizedPrefix, StringComparison.Ordinal))
            {
                matches.Add(item);
                if (normalizedPrefix.Length == hintLength &&
                    string.Equals(item.Label, normalizedPrefix, StringComparison.Ordinal))
                {
                    exact = item;
                }
            }
        }

        bool isInvalid = matches.Count == 0 || (normalizedPrefix.Length >= hintLength && exact is null);
        return new HintMatchResult(normalizedPrefix, matches, exact, isInvalid);
    }
}
