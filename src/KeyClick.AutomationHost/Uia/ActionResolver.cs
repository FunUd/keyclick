using System.Windows.Automation;
using KeyClick.Contracts.Models;

namespace KeyClick.AutomationHost.Uia;

/// <summary>
/// Flags representing UI Automation patterns supported by an element.
/// </summary>
[Flags]
public enum SupportedUiaPatterns
{
    None = 0,
    Invoke = 1 << 0,
    Toggle = 1 << 1,
    SelectionItem = 1 << 2,
    ExpandCollapse = 1 << 3,
    Value = 1 << 4
}
/// <summary>
/// Pure snapshot of an element's UIA control metadata used for deterministic action resolution.
/// </summary>
public readonly record struct ElementCapabilities(
    string ControlTypeName,
    bool IsKeyboardFocusable,
    SupportedUiaPatterns Patterns,
    bool IsValueReadOnly = true,
    bool IsCollapsed = false);

/// <summary>
/// Resolves the single semantic <see cref="UiaActionKind"/> to assign to a UI element candidate.
/// </summary>
public interface IActionResolver
{
    UiaActionKind Resolve(ElementCapabilities capabilities);
    UiaActionKind Resolve(ElementCapabilities capabilities, out UiaActionKind? alternateAction);
    UiaActionKind Resolve(AutomationElement element, out string controlTypeName);
    UiaActionKind Resolve(AutomationElement element, out string controlTypeName, out UiaActionKind? alternateAction);
    UiaActionKind ResolveWithCachedProperties(AutomationElement element, out string controlTypeName);
    UiaActionKind ResolveWithCachedProperties(
        AutomationElement element,
        out string controlTypeName,
        out UiaActionKind? alternateAction);
}

/// <summary>
/// Implements ControlType-prioritized UIA action resolution per spec Section 8.4.
/// </summary>
public sealed class ActionResolver : IActionResolver
{
    private static readonly HashSet<string> ContainerControlTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Pane",
        "Group",
        "Window",
        "ScrollBar",
        "Thumb",
        "TitleBar",
        "MenuBar",
        "ToolBar",
        "StatusBar",
        "Header",
        "Separator",
        "Image",
        "Table",
        "Tree",
        "List",
        "DataGrid",
        "Menu",
        "Calendar",
        "ToolTip"
    };

    public UiaActionKind Resolve(AutomationElement element, out string controlTypeName)
        => Resolve(element, out controlTypeName, out _);

    public UiaActionKind Resolve(
        AutomationElement element,
        out string controlTypeName,
        out UiaActionKind? alternateAction)
    {
        ArgumentNullException.ThrowIfNull(element);

        ControlType controlType = element.Current.ControlType;
        controlTypeName = NormalizeControlTypeName(controlType?.ProgrammaticName);
        bool isFocusable = element.Current.IsKeyboardFocusable;
        return ResolvePatterns(element, controlTypeName, isFocusable, out alternateAction);
    }

    public UiaActionKind ResolveWithCachedProperties(AutomationElement element, out string controlTypeName)
        => ResolveWithCachedProperties(element, out controlTypeName, out _);

    public UiaActionKind ResolveWithCachedProperties(
        AutomationElement element,
        out string controlTypeName,
        out UiaActionKind? alternateAction)
    {
        ArgumentNullException.ThrowIfNull(element);

        controlTypeName = NormalizeControlTypeName(element.Cached.ControlType?.ProgrammaticName);
        return ResolvePatterns(element, controlTypeName, element.Cached.IsKeyboardFocusable, out alternateAction);
    }

    private UiaActionKind ResolvePatterns(
        AutomationElement element,
        string controlTypeName,
        bool isFocusable,
        out UiaActionKind? alternateAction)
    {
        SupportedUiaPatterns patterns = SupportedUiaPatterns.None;
        bool isValueReadOnly = true;
        bool isCollapsed = false;

        if (element.TryGetCurrentPattern(InvokePattern.Pattern, out _))
        {
            patterns |= SupportedUiaPatterns.Invoke;
        }

        if (element.TryGetCurrentPattern(TogglePattern.Pattern, out _))
        {
            patterns |= SupportedUiaPatterns.Toggle;
        }

        if (element.TryGetCurrentPattern(SelectionItemPattern.Pattern, out _))
        {
            patterns |= SupportedUiaPatterns.SelectionItem;
        }

        if (element.TryGetCurrentPattern(ExpandCollapsePattern.Pattern, out object? expandObj) &&
            expandObj is ExpandCollapsePattern expandPattern)
        {
            patterns |= SupportedUiaPatterns.ExpandCollapse;
            try
            {
                isCollapsed = expandPattern.Current.ExpandCollapseState == ExpandCollapseState.Collapsed;
            }
            catch
            {
                isCollapsed = false;
            }
        }

        if (element.TryGetCurrentPattern(ValuePattern.Pattern, out object? valueObj) &&
            valueObj is ValuePattern valuePattern)
        {
            patterns |= SupportedUiaPatterns.Value;
            try
            {
                isValueReadOnly = valuePattern.Current.IsReadOnly;
            }
            catch
            {
                isValueReadOnly = true;
            }
        }

        ElementCapabilities caps = new(controlTypeName, isFocusable, patterns, isValueReadOnly, isCollapsed);
        return Resolve(caps, out alternateAction);
    }

    public UiaActionKind Resolve(ElementCapabilities capabilities) =>
        Resolve(capabilities, out _);

    public UiaActionKind Resolve(ElementCapabilities capabilities, out UiaActionKind? alternateAction)
    {
        string type = capabilities.ControlTypeName;
        SupportedUiaPatterns p = capabilities.Patterns;
        alternateAction = null;

        if (string.IsNullOrEmpty(type) || ContainerControlTypes.Contains(type))
        {
            return UiaActionKind.None;
        }

        UiaActionKind primaryAction = type switch
        {
            "Button" => ResolveButton(p),
            "SplitButton" => ResolveSplitButton(p),
            "Hyperlink" => p.HasFlag(SupportedUiaPatterns.Invoke) ? UiaActionKind.Invoke : UiaActionKind.None,
            "CheckBox" => ResolveCheckBox(p),
            "RadioButton" => ResolveSelectionOrFallback(p),
            "TabItem" => ResolveSelectionOrFallback(p),
            "MenuItem" => ResolveMenuItem(p, capabilities.IsCollapsed),
            "ComboBox" => ResolveComboBox(capabilities),
            "ListItem" => ResolveItem(capabilities),
            "DataItem" => ResolveItem(capabilities),
            "TreeItem" => ResolveItem(capabilities),
            "Edit" => capabilities.IsKeyboardFocusable || p.HasFlag(SupportedUiaPatterns.Value)
                ? UiaActionKind.Focus
                : UiaActionKind.None,
            "Document" => capabilities.IsKeyboardFocusable ? UiaActionKind.Focus : UiaActionKind.None,
            "Slider" => capabilities.IsKeyboardFocusable ? UiaActionKind.Focus : UiaActionKind.None,
            "Tab" => capabilities.IsKeyboardFocusable ? UiaActionKind.Focus : UiaActionKind.None,
            _ => ResolveGenericByPattern(p)
        };

        if (primaryAction == UiaActionKind.Select &&
            p.HasFlag(SupportedUiaPatterns.Invoke) &&
            type is "ListItem" or "DataItem" or "TreeItem")
        {
            alternateAction = UiaActionKind.Invoke;
        }

        return primaryAction;
    }

    public static string NormalizeControlTypeName(string? programmaticName)
    {
        if (string.IsNullOrWhiteSpace(programmaticName))
        {
            return "Unknown";
        }

        const string prefix = "ControlType.";
        return programmaticName.StartsWith(prefix, StringComparison.Ordinal)
            ? programmaticName[prefix.Length..]
            : programmaticName;
    }

    private static UiaActionKind ResolveButton(SupportedUiaPatterns p)
    {
        if (p.HasFlag(SupportedUiaPatterns.Invoke))
        {
            return UiaActionKind.Invoke;
        }

        if (p.HasFlag(SupportedUiaPatterns.Toggle))
        {
            return UiaActionKind.Toggle;
        }

        if (p.HasFlag(SupportedUiaPatterns.ExpandCollapse))
        {
            return UiaActionKind.Expand;
        }

        return UiaActionKind.None;
    }

    private static UiaActionKind ResolveSplitButton(SupportedUiaPatterns p)
    {
        if (p.HasFlag(SupportedUiaPatterns.Invoke))
        {
            return UiaActionKind.Invoke;
        }

        if (p.HasFlag(SupportedUiaPatterns.ExpandCollapse))
        {
            return UiaActionKind.Expand;
        }

        return UiaActionKind.None;
    }

    private static UiaActionKind ResolveCheckBox(SupportedUiaPatterns p)
    {
        if (p.HasFlag(SupportedUiaPatterns.Toggle))
        {
            return UiaActionKind.Toggle;
        }

        return p.HasFlag(SupportedUiaPatterns.Invoke) ? UiaActionKind.Invoke : UiaActionKind.None;
    }

    private static UiaActionKind ResolveSelectionOrFallback(SupportedUiaPatterns p)
    {
        if (p.HasFlag(SupportedUiaPatterns.SelectionItem))
        {
            return UiaActionKind.Select;
        }

        if (p.HasFlag(SupportedUiaPatterns.Toggle))
        {
            return UiaActionKind.Toggle;
        }

        return p.HasFlag(SupportedUiaPatterns.Invoke) ? UiaActionKind.Invoke : UiaActionKind.None;
    }

    private static UiaActionKind ResolveMenuItem(SupportedUiaPatterns p, bool isCollapsed)
    {
        if (p.HasFlag(SupportedUiaPatterns.ExpandCollapse) && isCollapsed)
        {
            return UiaActionKind.Expand;
        }

        if (p.HasFlag(SupportedUiaPatterns.Invoke))
        {
            return UiaActionKind.Invoke;
        }

        return p.HasFlag(SupportedUiaPatterns.ExpandCollapse) ? UiaActionKind.Expand : UiaActionKind.None;
    }

    private static UiaActionKind ResolveComboBox(ElementCapabilities caps)
    {
        SupportedUiaPatterns p = caps.Patterns;
        // Editable combo boxes prioritize Focus so the user can type immediately.
        if (p.HasFlag(SupportedUiaPatterns.Value) && !caps.IsValueReadOnly && caps.IsKeyboardFocusable)
        {
            return UiaActionKind.Focus;
        }

        if (p.HasFlag(SupportedUiaPatterns.ExpandCollapse))
        {
            return UiaActionKind.Expand;
        }

        return caps.IsKeyboardFocusable ? UiaActionKind.Focus : UiaActionKind.None;
    }

    private static UiaActionKind ResolveItem(ElementCapabilities caps)
    {
        SupportedUiaPatterns p = caps.Patterns;
        if (p.HasFlag(SupportedUiaPatterns.SelectionItem))
        {
            return UiaActionKind.Select;
        }

        if (p.HasFlag(SupportedUiaPatterns.Invoke))
        {
            return UiaActionKind.Invoke;
        }

        return caps.IsKeyboardFocusable ? UiaActionKind.Focus : UiaActionKind.None;
    }

    private static UiaActionKind ResolveGenericByPattern(SupportedUiaPatterns p)
    {
        if (p.HasFlag(SupportedUiaPatterns.Invoke))
        {
            return UiaActionKind.Invoke;
        }

        if (p.HasFlag(SupportedUiaPatterns.Toggle))
        {
            return UiaActionKind.Toggle;
        }

        if (p.HasFlag(SupportedUiaPatterns.SelectionItem))
        {
            return UiaActionKind.Select;
        }

        if (p.HasFlag(SupportedUiaPatterns.ExpandCollapse))
        {
            return UiaActionKind.Expand;
        }

        return UiaActionKind.None;
    }

}
