using System.Runtime.InteropServices;
using System.Windows.Automation;
using KeyClick.Contracts.Ipc;
using KeyClick.Contracts.Models;

namespace KeyClick.AutomationHost.Uia;

/// <summary>
/// Traverses a target window's UIA Control View tree to extract actionable/focusable candidates.
/// </summary>
public interface IElementScanner
{
    ScanOutput ScanWindow(ScanRequest request, ScreenRect windowBounds);
}

public sealed record ScanOutput(
    IReadOnlyList<CandidateDto> Candidates,
    Dictionary<int, AutomationElement> Handles,
    int VisitedNodeCount,
    bool TruncatedByLimit);

/// <summary>
/// Control View DFS scanner with depth/node/candidate caps and per-element COM exception isolation.
/// </summary>
public sealed class ElementScanner : IElementScanner
{
    private readonly IActionResolver _actionResolver;
    private readonly ICandidateFilter _candidateFilter;

    public ElementScanner(IActionResolver actionResolver, ICandidateFilter candidateFilter)
    {
        _actionResolver = actionResolver;
        _candidateFilter = candidateFilter;
    }

    public ScanOutput ScanWindow(ScanRequest request, ScreenRect windowBounds)
    {
        ArgumentNullException.ThrowIfNull(request);

        return ScanWindowWithCache(request, windowBounds, CreateScanCacheRequest());
    }

    private ScanOutput ScanWindowWithCache(ScanRequest request, ScreenRect windowBounds, CacheRequest cacheRequest)
    {
        AutomationElement root = AutomationElement.FromHandle((nint)request.WindowHandle);
        List<ScannedCandidate> accepted = [];
        HashSet<string> dedupKeys = new(StringComparer.Ordinal);
        int visitedCount = 0;
        bool truncated = false;
        int nextCandidateId = 1;

        Stack<(AutomationElement Element, int Depth, int? ParentCandidateId)> stack = new();
        stack.Push((root, 0, null));

        while (stack.Count > 0)
        {
            if (visitedCount >= request.MaxVisitedNodes || accepted.Count >= request.MaxCandidates)
            {
                truncated = true;
                break;
            }

            (AutomationElement current, int depth, int? parentCandidateId) = stack.Pop();
            visitedCount++;

            int? currentAcceptedId = parentCandidateId;

            try
            {
                // Do not promote the root Window element itself as a candidate.
                if (depth > 0 &&
                    TryEvaluateElement(current, windowBounds, out CandidateDto? dto, out string dedupKey))
                {
                    if (dedupKeys.Add(dedupKey))
                    {
                        CandidateDto assigned = dto! with { CandidateId = nextCandidateId++ };

                        // If parent had identical bounds & action, prefer the more specific child.
                        if (parentCandidateId.HasValue)
                        {
                            int parentIndex = accepted.FindIndex(c => c.Dto.CandidateId == parentCandidateId.Value);
                            if (parentIndex >= 0 &&
                                _candidateFilter.AreParentAndChildRedundant(accepted[parentIndex].Dto, assigned))
                            {
                                accepted.RemoveAt(parentIndex);
                            }
                        }

                        accepted.Add(new ScannedCandidate(assigned, current));
                        currentAcceptedId = assigned.CandidateId;

                        if (accepted.Count >= request.MaxCandidates)
                        {
                            truncated = true;
                            break;
                        }
                    }
                }
            }
            catch (Exception ex) when (IsRecoverableUiaException(ex))
            {
                // Skip only the failing node so the rest of the window remains usable.
            }

            if (depth >= request.MaxDepth)
            {
                continue;
            }

            PushChildrenInReverseOrder(current, cacheRequest, depth + 1, currentAcceptedId, stack);
        }

        Dictionary<int, AutomationElement> handles = new(accepted.Count);
        List<CandidateDto> dtos = new(accepted.Count);
        foreach (ScannedCandidate item in accepted)
        {
            dtos.Add(item.Dto);
            handles[item.Dto.CandidateId] = item.Element;
        }

        return new ScanOutput(dtos, handles, visitedCount, truncated);
    }

    private static CacheRequest CreateScanCacheRequest()
    {
        CacheRequest request = new()
        {
            TreeScope = TreeScope.Element,
            AutomationElementMode = AutomationElementMode.Full
        };
        request.Add(AutomationElement.IsControlElementProperty);
        request.Add(AutomationElement.IsEnabledProperty);
        request.Add(AutomationElement.IsOffscreenProperty);
        request.Add(AutomationElement.BoundingRectangleProperty);
        return request;
    }

    private bool TryEvaluateElement(
        AutomationElement element,
        ScreenRect windowBounds,
        out CandidateDto? dto,
        out string dedupKey)
    {
        dto = null;
        dedupKey = string.Empty;

        if (!element.Cached.IsControlElement || !element.Cached.IsEnabled || element.Cached.IsOffscreen)
        {
            return false;
        }

        if (!CandidateFilter.TryExtractScreenRect(element.Cached.BoundingRectangle, out ScreenRect bounds))
        {
            return false;
        }

        if (!_candidateFilter.IsBoundsEligible(bounds, windowBounds))
        {
            return false;
        }

        UiaActionKind action = _actionResolver.Resolve(element, out string controlTypeName);
        if (action == UiaActionKind.None)
        {
            return false;
        }

        int[]? runtimeId = null;
        try
        {
            runtimeId = element.GetRuntimeId();
        }
        catch (Exception ex) when (IsRecoverableUiaException(ex))
        {
            // Fallback key handles elements without RuntimeId.
        }

        string? automationId = null;
        try
        {
            automationId = element.Current.AutomationId;
        }
        catch (Exception ex) when (IsRecoverableUiaException(ex))
        {
        }

        dedupKey = _candidateFilter.BuildDeduplicationKey(runtimeId, controlTypeName, bounds, automationId);
        dto = new CandidateDto(0, bounds, controlTypeName, action);
        return true;
    }

    private static void PushChildrenInReverseOrder(
        AutomationElement parent,
        CacheRequest cacheRequest,
        int childDepth,
        int? parentCandidateId,
        Stack<(AutomationElement Element, int Depth, int? ParentCandidateId)> stack)
    {
        List<AutomationElement> children = [];
        try
        {
            AutomationElementCollection cachedChildren;
            using (cacheRequest.Activate())
            {
                cachedChildren = parent.FindAll(TreeScope.Children, Automation.ControlViewCondition);
            }

            for (int i = 0; i < cachedChildren.Count; i++)
            {
                children.Add(cachedChildren[i]);
            }
        }
        catch (Exception ex) when (IsRecoverableUiaException(ex))
        {
            children.Clear();
            try
            {
                TreeWalker walker = TreeWalker.ControlViewWalker;
                AutomationElement? child = walker.GetFirstChild(parent);
                while (child is not null)
                {
                    children.Add(child.GetUpdatedCache(cacheRequest));
                    child = walker.GetNextSibling(child);
                }
            }
            catch (Exception fallbackEx) when (IsRecoverableUiaException(fallbackEx))
            {
                // Keep any children discovered before the exception.
            }
        }

        for (int i = children.Count - 1; i >= 0; i--)
        {
            stack.Push((children[i], childDepth, parentCandidateId));
        }
    }

    internal static bool IsRecoverableUiaException(Exception ex) =>
        ex is ElementNotAvailableException
            or COMException
            or InvalidOperationException
            or UnauthorizedAccessException
            or NotSupportedException;

    private sealed record ScannedCandidate(CandidateDto Dto, AutomationElement Element);
}
