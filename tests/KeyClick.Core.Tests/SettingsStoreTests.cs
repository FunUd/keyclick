using System.IO;
using KeyClick.Core.Configuration;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KeyClick.Core.Tests;

[TestClass]
public sealed class SettingsStoreTests
{
    private string _tempDir = string.Empty;

    [TestInitialize]
    public void Init()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "keyclick-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [TestMethod]
    public void Load_CreatesDefaultFileWhenMissing()
    {
        string path = Path.Combine(_tempDir, "settings.json");
        SettingsStore store = new(path);

        SettingsLoadResult result = store.Load();

        Assert.IsTrue(result.CreatedDefaultFile);
        Assert.IsFalse(result.RecoveredFromCorruption);
        Assert.IsTrue(File.Exists(path));
        Assert.AreEqual(AppSettings.DefaultHotkey, result.Settings.Hotkey);
        Assert.AreEqual(AppSettings.DefaultHintAlphabet, result.Settings.HintAlphabet);
        Assert.IsFalse(result.Settings.StartWithWindows);
    }

    [TestMethod]
    public void Load_RecoversGracefullyFromMalformedJson()
    {
        string path = Path.Combine(_tempDir, "settings.json");
        File.WriteAllText(path, "{ invalid json !!!");
        SettingsStore store = new(path);

        SettingsLoadResult result = store.Load();

        Assert.IsTrue(result.RecoveredFromCorruption);
        Assert.AreEqual(AppSettings.DefaultHotkey, result.Settings.Hotkey);
        Assert.IsTrue(result.Warnings.Count > 0);
    }

    [TestMethod]
    public void Load_IgnoresUnknownFieldsAndNormalizesOutOfRangeValues()
    {
        string path = Path.Combine(_tempDir, "settings.json");
        File.WriteAllText(path, """
            {
              "Hotkey": "Alt+K",
              "HintAlphabet": "INVALID",
              "MaxCandidates": 999999,
              "ScanTimeoutMilliseconds": 10,
              "UnknownFutureSetting": true
            }
            """);
        SettingsStore store = new(path);

        SettingsLoadResult result = store.Load();

        Assert.IsFalse(result.RecoveredFromCorruption);
        Assert.AreEqual("Alt+K", result.Settings.Hotkey);
        Assert.AreEqual(AppSettings.DefaultHintAlphabet, result.Settings.HintAlphabet);
        Assert.AreEqual(AppSettings.DefaultMaxCandidatesLimit, result.Settings.MaxCandidates);
        Assert.AreEqual(AppSettings.DefaultScanTimeoutMs, result.Settings.ScanTimeoutMilliseconds);
        Assert.IsTrue(result.Warnings.Count >= 3);
    }

    [TestMethod]
    public void Load_NormalizesContextMenuModeKey()
    {
        string path = Path.Combine(_tempDir, "settings.json");
        File.WriteAllText(path, """{"ContextMenuModeKey":" f4 "}""");
        SettingsStore store = new(path);

        SettingsLoadResult result = store.Load();

        Assert.AreEqual("F4", result.Settings.ContextMenuModeKey);
        Assert.AreEqual(0, result.Warnings.Count);
    }

    [TestMethod]
    public void Load_ResetsInvalidContextMenuModeKey()
    {
        string path = Path.Combine(_tempDir, "settings.json");
        File.WriteAllText(path, """{"ContextMenuModeKey":"A"}""");
        SettingsStore store = new(path);

        SettingsLoadResult result = store.Load();

        Assert.AreEqual(AppSettings.DefaultContextMenuModeKey, result.Settings.ContextMenuModeKey);
        Assert.AreEqual(1, result.Warnings.Count);
    }

    [TestMethod]
    public void HotkeyGesture_ParsesAndFormatsValidGestures()
    {
        Assert.IsTrue(HotkeyGesture.TryParse("ctrl + shift + space", out HotkeyGesture g1));
        Assert.AreEqual("Ctrl+Shift+Space", g1.ToString());
        Assert.AreEqual(HotkeyModifiers.Control | HotkeyModifiers.Shift, g1.Modifiers);
        Assert.AreEqual(0x20, g1.VirtualKey);

        Assert.IsTrue(HotkeyGesture.TryParse("Alt+F12", out HotkeyGesture g2));
        Assert.AreEqual("Alt+F12", g2.ToString());

        Assert.IsFalse(HotkeyGesture.TryParse("Space", out _)); // Requires at least one modifier
        Assert.IsFalse(HotkeyGesture.TryParse("Ctrl+InvalidKey", out _));
    }
}
