namespace KeyClick.Contracts.Models;

/// <summary>
/// Represents an actionable or focusable UI element candidate returned from the UIA worker.
/// COM objects are never marshaled across processes; only lightweight metadata crosses IPC.
/// </summary>
public sealed record CandidateDto(
    int CandidateId,
    ScreenRect Bounds,
    string ControlTypeName,
    UiaActionKind ActionKind,
    UiaActionKind? AlternateActionKind = null);
