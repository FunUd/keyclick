using KeyClick.Contracts.Models;

namespace KeyClick.Core.Hint;

/// <summary>
/// Orders UI element candidates deterministically in visual reading order (top-to-bottom, left-to-right).
/// </summary>
public interface ICandidateSorter
{
    IReadOnlyList<CandidateDto> Sort(IReadOnlyList<CandidateDto> candidates, double rowTolerancePixels = 12.0);
}

/// <summary>
/// Sorts candidates into visual rows using a configurable vertical tolerance, then left-to-right within each row.
/// </summary>
public sealed class CandidateSorter : ICandidateSorter
{
    public IReadOnlyList<CandidateDto> Sort(IReadOnlyList<CandidateDto> candidates, double rowTolerancePixels = 12.0)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        if (candidates.Count <= 1)
        {
            return candidates.ToArray();
        }

        double tolerance = double.IsFinite(rowTolerancePixels) && rowTolerancePixels >= 0
            ? rowTolerancePixels
            : 0.0;

        // First sort strictly by Top (then Left, then CandidateId) so row bucketing is transitive and deterministic.
        List<CandidateDto> byY = [.. candidates];
        byY.Sort(static (a, b) =>
        {
            int cmpTop = a.Bounds.Top.CompareTo(b.Bounds.Top);
            if (cmpTop != 0)
            {
                return cmpTop;
            }

            int cmpLeft = a.Bounds.Left.CompareTo(b.Bounds.Left);
            return cmpLeft != 0 ? cmpLeft : a.CandidateId.CompareTo(b.CandidateId);
        });

        List<CandidateDto> result = new(byY.Count);
        int rowStart = 0;
        double rowAnchorTop = byY[0].Bounds.Top;

        for (int i = 1; i < byY.Count; i++)
        {
            if (byY[i].Bounds.Top - rowAnchorTop > tolerance)
            {
                AppendSortedRow(byY, rowStart, i - rowStart, result);
                rowStart = i;
                rowAnchorTop = byY[i].Bounds.Top;
            }
        }

        AppendSortedRow(byY, rowStart, byY.Count - rowStart, result);
        return result;
    }

    private static void AppendSortedRow(List<CandidateDto> items, int start, int count, List<CandidateDto> destination)
    {
        items.Sort(start, count, RowXComparer.Instance);
        for (int i = 0; i < count; i++)
        {
            destination.Add(items[start + i]);
        }
    }

    private sealed class RowXComparer : IComparer<CandidateDto>
    {
        public static readonly RowXComparer Instance = new();

        public int Compare(CandidateDto? x, CandidateDto? y)
        {
            if (ReferenceEquals(x, y))
            {
                return 0;
            }

            if (x is null)
            {
                return -1;
            }

            if (y is null)
            {
                return 1;
            }

            int cmpLeft = x.Bounds.Left.CompareTo(y.Bounds.Left);
            if (cmpLeft != 0)
            {
                return cmpLeft;
            }

            int cmpTop = x.Bounds.Top.CompareTo(y.Bounds.Top);
            return cmpTop != 0 ? cmpTop : x.CandidateId.CompareTo(y.CandidateId);
        }
    }
}
