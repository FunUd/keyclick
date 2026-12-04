using KeyClick.Core.Input;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KeyClick.Core.Tests;

[TestClass]
public sealed class KeyInputParserTests
{
    private readonly KeyInputParser _parser = new();

    [TestMethod]
    public void Parse_AlphabetBackspaceAndEscape()
    {
        Assert.AreEqual(new KeyAction(KeyActionKind.AlphabetChar, 'A'), _parser.Parse('A', false, false, false));
        Assert.AreEqual(new KeyAction(KeyActionKind.AlphabetChar, 'Z'), _parser.Parse('Z', false, false, false));
        Assert.AreEqual(new KeyAction(KeyActionKind.Backspace), _parser.Parse(0x08, false, false, false));
        Assert.AreEqual(new KeyAction(KeyActionKind.Cancel), _parser.Parse(0x1B, false, false, false));
    }

    [TestMethod]
    public void Parse_TabTogglesContextMenuMode()
    {
        Assert.AreEqual(new KeyAction(KeyActionKind.ToggleContextMenuMode), _parser.Parse(0x09, false, false, false));
    }

    [TestMethod]
    public void Parse_ConfiguredFunctionKeyTogglesContextMenuMode()
    {
        KeyInputParser parser = new("F4");

        Assert.AreEqual(KeyActionKind.PassThroughAndCancel, parser.Parse(0x09, false, false, false).Kind);
        Assert.AreEqual(KeyActionKind.ToggleContextMenuMode, parser.Parse(0x73, false, false, false).Kind);
    }

    [TestMethod]
    public void Parse_IgnoresBareModifierKeys()
    {
        Assert.AreEqual(KeyActionKind.Ignore, _parser.Parse(0xA0, false, false, false).Kind); // LShift
        Assert.AreEqual(KeyActionKind.Ignore, _parser.Parse(0xA2, true, false, false).Kind);  // LCtrl
        Assert.AreEqual(KeyActionKind.Ignore, _parser.Parse(0x12, false, true, false).Kind);  // Alt
    }

    [TestMethod]
    public void Parse_ModifiedOrNonHintKeysPassThroughAndCancel()
    {
        Assert.AreEqual(KeyActionKind.PassThroughAndCancel, _parser.Parse('C', ctrlDown: true, false, false).Kind);
        Assert.AreEqual(KeyActionKind.PassThroughAndCancel, _parser.Parse('F', false, altDown: true, false).Kind);
        Assert.AreEqual(KeyActionKind.PassThroughAndCancel, _parser.Parse('R', false, false, winDown: true).Kind);
        Assert.AreEqual(KeyActionKind.PassThroughAndCancel, _parser.Parse(0x20, false, false, false).Kind); // Space
        Assert.AreEqual(KeyActionKind.PassThroughAndCancel, _parser.Parse(0x0D, false, false, false).Kind); // Enter
    }
}
