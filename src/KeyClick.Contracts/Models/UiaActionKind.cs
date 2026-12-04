namespace KeyClick.Contracts.Models;

/// <summary>
/// Semantic UI Automation operations supported by KeyClick.
/// </summary>
public enum UiaActionKind
{
    None = 0,
    Invoke = 1,
    Toggle = 2,
    Select = 3,
    Expand = 4,
    Focus = 5,
    ContextMenu = 6
}
