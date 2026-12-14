using GdUnit4;
using Refii.Ui;
using static GdUnit4.Assertions;

namespace Refii.Tests;

/// <summary>A changed menu text size waits until the menus are closed (releasing the books under an open list crashed the engine).</summary>
[TestSuite]
public sealed class MenuTextDeferralTests
{
    [TestCase]
    public void TheSizeWaitsOnEachFlag()
    {
        AssertThat(Engine_UiPresentationHost.MenuTextWaits(true, false, false, false)).IsTrue();
        AssertThat(Engine_UiPresentationHost.MenuTextWaits(false, true, false, false)).IsTrue();
        AssertThat(Engine_UiPresentationHost.MenuTextWaits(false, false, true, false)).IsTrue();
        AssertThat(Engine_UiPresentationHost.MenuTextWaits(false, false, false, true)).IsTrue();
        AssertThat(Engine_UiPresentationHost.MenuTextWaits(true, true, true, true)).IsTrue();
    }

    [TestCase]
    public void TheSizeAppliesWhenTheMenusAreClosed()
    {
        AssertThat(Engine_UiPresentationHost.MenuTextWaits(false, false, false, false)).IsFalse();
    }
}
