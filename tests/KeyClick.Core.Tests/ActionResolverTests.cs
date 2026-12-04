using KeyClick.AutomationHost.Uia;
using KeyClick.Contracts.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KeyClick.Core.Tests;

[TestClass]
public sealed class ActionResolverTests
{
    private readonly ActionResolver _resolver = new();

    [TestMethod]
    public void Resolve_StandardControlTypeMappings()
    {
        Assert.AreEqual(UiaActionKind.Invoke, _resolver.Resolve(new ElementCapabilities("Button", true, SupportedUiaPatterns.Invoke)));
        Assert.AreEqual(UiaActionKind.Toggle, _resolver.Resolve(new ElementCapabilities("Button", true, SupportedUiaPatterns.Toggle)));
        Assert.AreEqual(UiaActionKind.Invoke, _resolver.Resolve(new ElementCapabilities("Hyperlink", true, SupportedUiaPatterns.Invoke)));
        Assert.AreEqual(UiaActionKind.Toggle, _resolver.Resolve(new ElementCapabilities("CheckBox", true, SupportedUiaPatterns.Toggle)));
        Assert.AreEqual(UiaActionKind.Select, _resolver.Resolve(new ElementCapabilities("RadioButton", true, SupportedUiaPatterns.SelectionItem)));
        Assert.AreEqual(UiaActionKind.Select, _resolver.Resolve(new ElementCapabilities("TabItem", true, SupportedUiaPatterns.SelectionItem)));
        Assert.AreEqual(UiaActionKind.Select, _resolver.Resolve(new ElementCapabilities("ListItem", true, SupportedUiaPatterns.SelectionItem)));
        Assert.AreEqual(UiaActionKind.Select, _resolver.Resolve(new ElementCapabilities("DataItem", true, SupportedUiaPatterns.SelectionItem)));
        Assert.AreEqual(UiaActionKind.Select, _resolver.Resolve(new ElementCapabilities("TreeItem", true, SupportedUiaPatterns.SelectionItem)));
        Assert.AreEqual(UiaActionKind.Focus, _resolver.Resolve(new ElementCapabilities("Edit", true, SupportedUiaPatterns.Value, IsValueReadOnly: false)));
        Assert.AreEqual(UiaActionKind.Focus, _resolver.Resolve(new ElementCapabilities("Document", true, SupportedUiaPatterns.None)));
        Assert.AreEqual(UiaActionKind.Focus, _resolver.Resolve(new ElementCapabilities("Slider", true, SupportedUiaPatterns.None)));
        Assert.AreEqual(UiaActionKind.Focus, _resolver.Resolve(new ElementCapabilities("Tab", true, SupportedUiaPatterns.None)));
    }

    [TestMethod]
    public void Resolve_ListItemsExposeOpenAsAnAlternativeWhenInvokeIsAvailable()
    {
        UiaActionKind primary = _resolver.Resolve(
            new ElementCapabilities(
                "ListItem",
                true,
                SupportedUiaPatterns.SelectionItem | SupportedUiaPatterns.Invoke),
            out UiaActionKind? alternative);

        Assert.AreEqual(UiaActionKind.Select, primary);
        Assert.AreEqual(UiaActionKind.Invoke, alternative);
    }

    [TestMethod]
    public void Resolve_MenuItemAndComboBoxRules()
    {
        Assert.AreEqual(
            UiaActionKind.Expand,
            _resolver.Resolve(new ElementCapabilities("MenuItem", true, SupportedUiaPatterns.ExpandCollapse | SupportedUiaPatterns.Invoke, IsCollapsed: true)));
        Assert.AreEqual(
            UiaActionKind.Invoke,
            _resolver.Resolve(new ElementCapabilities("MenuItem", true, SupportedUiaPatterns.Invoke, IsCollapsed: false)));
        Assert.AreEqual(
            UiaActionKind.Focus,
            _resolver.Resolve(new ElementCapabilities("ComboBox", true, SupportedUiaPatterns.ExpandCollapse | SupportedUiaPatterns.Value, IsValueReadOnly: false)));
        Assert.AreEqual(
            UiaActionKind.Expand,
            _resolver.Resolve(new ElementCapabilities("ComboBox", true, SupportedUiaPatterns.ExpandCollapse | SupportedUiaPatterns.Value, IsValueReadOnly: true)));
    }

    [TestMethod]
    public void Resolve_ExcludesGenericContainersAndPatternlessButtons()
    {
        Assert.AreEqual(UiaActionKind.None, _resolver.Resolve(new ElementCapabilities("Pane", true, SupportedUiaPatterns.Invoke)));
        Assert.AreEqual(UiaActionKind.None, _resolver.Resolve(new ElementCapabilities("Group", true, SupportedUiaPatterns.None)));
        Assert.AreEqual(UiaActionKind.None, _resolver.Resolve(new ElementCapabilities("Button", true, SupportedUiaPatterns.None)));
        Assert.AreEqual(UiaActionKind.Invoke, _resolver.Resolve(new ElementCapabilities("Custom", true, SupportedUiaPatterns.Invoke)));
    }
}
