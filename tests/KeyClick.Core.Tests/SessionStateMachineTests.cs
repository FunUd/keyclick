using KeyClick.Core.Session;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KeyClick.Core.Tests;

[TestClass]
public sealed class SessionStateMachineTests
{
    [TestMethod]
    public void Lifecycle_HappyPathTransitionsToIdle()
    {
        SessionStateMachine sm = new();
        Assert.AreEqual(SessionState.Idle, sm.CurrentState);

        Assert.IsTrue(sm.TryBeginSession("s1"));
        Assert.IsFalse(sm.TryBeginSession("s2")); // Re-entrancy blocked
        Assert.IsTrue(sm.TryTransition("s1", SessionState.Scanning));
        Assert.IsTrue(sm.TryTransition("s1", SessionState.ShowingHints));
        Assert.IsTrue(sm.IsSelectionInputActive);
        Assert.IsTrue(sm.TryTransition("s1", SessionState.Filtering));
        Assert.IsTrue(sm.TryTransition("s1", SessionState.Executing));
        Assert.IsFalse(sm.IsSelectionInputActive);
        Assert.IsTrue(sm.TryTransition("s1", SessionState.Idle));
        Assert.IsNull(sm.ActiveSessionId);
    }

    [TestMethod]
    public void Lifecycle_RejectsWrongSessionIdAndInvalidTransitions()
    {
        SessionStateMachine sm = new();
        Assert.IsTrue(sm.TryBeginSession("s1"));
        Assert.IsFalse(sm.TryTransition("other", SessionState.Scanning));
        Assert.IsFalse(sm.TryTransition("s1", SessionState.Executing)); // Cannot jump directly from Capturing

        Assert.IsTrue(sm.TryTransition("s1", SessionState.Cancelling));
        Assert.IsTrue(sm.TryTransition("s1", SessionState.Idle));
    }

    [TestMethod]
    public void Lifecycle_ActionChoiceKeepsSelectionInputActive()
    {
        SessionStateMachine sm = new();
        Assert.IsTrue(sm.TryBeginSession("s1"));
        Assert.IsTrue(sm.TryTransition("s1", SessionState.Scanning));
        Assert.IsTrue(sm.TryTransition("s1", SessionState.ShowingHints));
        Assert.IsTrue(sm.TryTransition("s1", SessionState.Filtering));

        Assert.IsTrue(sm.TryTransition("s1", SessionState.ChoosingAction));
        Assert.IsTrue(sm.IsSelectionInputActive);
        Assert.IsTrue(sm.TryTransition("s1", SessionState.ShowingHints));
        Assert.IsTrue(sm.IsSelectionInputActive);
    }
}
