namespace Refii.Tests.Titles;

using System;
using System.Linq;
using GdUnit4;
using Refii.Game;
using Refii.Launcher.Core;
using Refii.Mods;
using Refii.Text;
using Refii.Titles.Fable2;
using static GdUnit4.Assertions;

/// <summary>Built-in first person: its pure rules, its settings, its key, its words and its wheel wedge.</summary>
[TestSuite]
public class FirstPersonRuleTests
{
    [TestCase]
    public void OnlyASharedScreenHasNoOwnCamera()
    {
        AssertThat(FirstPersonRule.OwnCamera(coopMode: 1, splitScreen: false)).IsFalse();
        AssertThat(FirstPersonRule.OwnCamera(coopMode: 1, splitScreen: true)).IsTrue();
        AssertThat(FirstPersonRule.OwnCamera(coopMode: 0, splitScreen: false)).IsTrue();
        AssertThat(FirstPersonRule.OwnCamera(coopMode: 2, splitScreen: false)).IsTrue();
    }

    [TestCase]
    public void WantedFollowsTheChoiceTheCameraAndTheScenesRule()
    {
        AssertThat(FirstPersonRule.Wanted(on: false, ownCamera: true, inInteractiveScene: false, scenes: true)).IsFalse();
        AssertThat(FirstPersonRule.Wanted(on: true, ownCamera: false, inInteractiveScene: false, scenes: true)).IsFalse();
        AssertThat(FirstPersonRule.Wanted(on: true, ownCamera: true, inInteractiveScene: false, scenes: true)).IsTrue();
        AssertThat(FirstPersonRule.Wanted(on: true, ownCamera: true, inInteractiveScene: true, scenes: true)).IsTrue();
        AssertThat(FirstPersonRule.Wanted(on: true, ownCamera: true, inInteractiveScene: true, scenes: false)).IsFalse();
        AssertThat(FirstPersonRule.Wanted(on: true, ownCamera: true, inInteractiveScene: false, scenes: false)).IsTrue();
    }

    [TestCase]
    public void OnlyAPlayerThisMachinePlaysIsHeld()
    {
        AssertThat(FirstPersonRule.Held(wanted: true, here: true)).IsTrue();
        AssertThat(FirstPersonRule.Held(wanted: true, here: false)).IsFalse();
        AssertThat(FirstPersonRule.Held(wanted: false, here: true)).IsFalse();
    }

    [TestCase]
    public void AStatementChangesWithWhatIsStatedAndNotOtherwise()
    {
        string held = FirstPersonRule.Statement(true, 80, true, true);
        AssertThat(FirstPersonRule.Statement(true, 80, true, true)).IsEqual(held);
        AssertThat(FirstPersonRule.Statement(true, 90, true, true)).IsNotEqual(held);
        AssertThat(FirstPersonRule.Statement(true, 80, false, true)).IsNotEqual(held);
        AssertThat(FirstPersonRule.Statement(true, 80, true, false)).IsNotEqual(held);
        string off = FirstPersonRule.Statement(false, 80, true, true);
        AssertThat(off).IsNotEqual(held);
        AssertThat(FirstPersonRule.Statement(false, 120, false, true)).IsEqual(off);
        AssertThat(FirstPersonRule.Statement(false, 80, true, false)).IsNotEqual(off);
    }

    [TestCase]
    public void TheFieldOfViewIsClamped()
    {
        AssertThat(FirstPersonRule.ClampFov(10)).IsEqual(50);
        AssertThat(FirstPersonRule.ClampFov(80)).IsEqual(80);
        AssertThat(FirstPersonRule.ClampFov(500)).IsEqual(120);
    }

    [TestCase]
    public void TheLabelSaysWhatChoosingItDoes()
    {
        AssertThat(FirstPersonRule.LabelKey(on: true)).IsEqual("{REFII_THIRD_PERSON}");
        AssertThat(FirstPersonRule.LabelKey(on: false)).IsEqual("{REFII_FIRST_PERSON}");
    }

    [TestCase]
    public void TheWedgeIsOneAModMayTakeBesideThePhotoAndPartnerWedges()
    {
        AssertThat(FirstPersonRule.WheelSector).IsNotEqual(ModWheel.TopSector);
        AssertThat(FirstPersonRule.WheelSector).IsNotEqual(GamePartnerPort.WheelSector);
        AssertThat(FirstPersonRule.WheelSector >= ModWheel.FirstSector && FirstPersonRule.WheelSector < ModWheel.CloseSector).IsTrue();
    }

    [TestCase]
    public void BothSettingsExistWithTheirDefaultsAndMetadata()
    {
        AssertThat(RuntimeCVarSet.TryGet(FirstPersonRule.ViewKey, out RuntimeCVarDefinition? view)).IsTrue();
        AssertThat(view!.DefaultValue).IsEqual("false");
        AssertThat(view.Type).IsEqual(RuntimeCVarType.Bool);
        AssertThat(RuntimeCVarSet.TryGet(FirstPersonRule.FovKey, out RuntimeCVarDefinition? fov)).IsTrue();
        AssertThat(fov!.DefaultValue).IsEqual(FirstPersonRule.DefaultFov.ToString());
        AssertThat(fov.Type).IsEqual(RuntimeCVarType.Int);
        AssertThat(SettingMetadata.HasExplicit(FirstPersonRule.ViewKey)).IsTrue();
        AssertThat(SettingMetadata.HasExplicit(FirstPersonRule.FovKey)).IsTrue();
        AssertThat(view.OwnerTitle).IsEqual(Refii.Core.Engine_Title.Fable2.Folder);
        AssertThat(fov.OwnerTitle).IsEqual(Refii.Core.Engine_Title.Fable2.Folder);
        AssertThat(FirstPersonRule.DefaultFov >= FirstPersonRule.MinFov && FirstPersonRule.DefaultFov <= FirstPersonRule.MaxFov).IsTrue();
    }

    [TestCase]
    public void TheKeyIsHAndNothingElseDefaultsToIt()
    {
        var mine = GameInput.DefaultKeyActions.Single(a => a.Name == FirstPersonRule.ToggleAction);
        AssertThat(mine.Defaults).IsEqual("H");
        AssertThat(mine.Press).IsEqual(GameInput.KeyPress.None);
        foreach (GameInput.KeyAction action in GameInput.DefaultKeyActions.Where(a => a.Name != FirstPersonRule.ToggleAction))
        {
            foreach (string key in action.Defaults.Split(','))
            {
                AssertThat(key.Trim()).OverrideFailureMessage($"{action.Name} also defaults to H").IsNotEqual("H");
            }
        }
    }

    [TestCase]
    public void TheWordsAreStatedInEveryCulture()
    {
        foreach (string key in new[] { "REFII_FIRST_PERSON", "REFII_THIRD_PERSON", "REFII_CONTROLS_KEY_TOGGLE_FIRST_PERSON" })
        {
            foreach (string culture in Engine_OwnWords.Cultures)
            {
                AssertThat(string.IsNullOrEmpty(Engine_OwnWords.Shared.Get(key, culture)))
                    .OverrideFailureMessage($"{key} has no {culture} line").IsFalse();
            }
        }
    }

    [TestCase]
    public void AWheelEntryAnswersItsLabelPerSeatAndFallsBackToItsLabel()
    {
        var entry = new ModWheel.Fixed("plain", "icon", () => { })
        {
            LabelFor = seat => seat == 2 ? "two" : "one",
        };
        AssertThat(entry.LabelOf(1)).IsEqual("one");
        AssertThat(entry.LabelOf(2)).IsEqual("two");
        AssertThat(entry.LabelOf(7)).IsEqual("one");
        AssertThat(new ModWheel.Fixed("plain", "icon", () => { }).LabelOf(2)).IsEqual("plain");
    }

    [TestCase]
    public void AToggleThenTheEchoOfTheSameValueChangesNothing()
    {
        var choice = new FirstPersonChoice();
        choice.Initialize(false);
        choice.Toggle();
        AssertThat(choice.External(true)).IsFalse();
        AssertThat(choice.Chosen).IsTrue();
        AssertThat(choice.Pending).IsTrue();
    }

    [TestCase]
    public void AnExternalChangeAppliesWhenNothingIsPendingAndIsIgnoredWhilePending()
    {
        var choice = new FirstPersonChoice();
        choice.Initialize(false);
        AssertThat(choice.External(true)).IsTrue();
        AssertThat(choice.Chosen).IsTrue();
        AssertThat(choice.Pending).IsFalse();
        choice.Toggle();
        AssertThat(choice.External(true)).IsFalse();
        AssertThat(choice.Chosen).IsFalse();
    }

    [TestCase]
    public void SeveralTogglesWithinTheWaitMakeOneWriteOfTheFinalValue()
    {
        var choice = new FirstPersonChoice();
        choice.Initialize(false);
        choice.Toggle();
        AssertThat(choice.Tick(2.0, out _)).IsFalse();
        choice.Toggle();
        choice.Toggle();
        AssertThat(choice.Tick(2.0, out _)).IsFalse();
        AssertThat(choice.Tick(1.5, out bool value)).IsTrue();
        AssertThat(value).IsTrue();
        choice.Wrote(value);
        AssertThat(choice.Tick(10.0, out _)).IsFalse();
    }

    [TestCase]
    public void TogglingBackToTheWrittenValueBeforeTheWaitWritesNothing()
    {
        var choice = new FirstPersonChoice();
        choice.Initialize(true);
        choice.Toggle();
        choice.Toggle();
        AssertThat(choice.Pending).IsFalse();
        AssertThat(choice.Tick(10.0, out _)).IsFalse();
        AssertThat(choice.Flush(out _)).IsFalse();
    }

    [TestCase]
    public void LeavingWritesAPendingValueAndAFailedWriteKeepsTheChoice()
    {
        var choice = new FirstPersonChoice();
        choice.Initialize(false);
        choice.Toggle();
        AssertThat(choice.Flush(out bool value)).IsTrue();
        AssertThat(value).IsTrue();
        choice.WriteFailed();
        AssertThat(choice.Chosen).IsTrue();
        AssertThat(choice.Pending).IsTrue();
    }

    [TestCase]
    public void TheChoiceIsKeptInMemoryAcrossTheSeatMovingToPlayerTwo()
    {
        var choice = new FirstPersonChoice();
        choice.Initialize(true);
        AssertThat(choice.IsSeatPlayer(1)).IsTrue();
        AssertThat(choice.MoveSeat(2)).IsTrue();
        AssertThat(choice.MoveSeat(2)).IsFalse();
        AssertThat(choice.IsSeatPlayer(2)).IsTrue();
        AssertThat(choice.IsSeatPlayer(1)).IsFalse();
        AssertThat(choice.Chosen).IsTrue();
    }

    [TestCase]
    public void AConfigValueIsParsedAsTheConfigReadsIt()
    {
        AssertThat(FirstPersonRule.ParseBool("true")).IsTrue();
        AssertThat(FirstPersonRule.ParseBool("\"on\"")).IsTrue();
        AssertThat(FirstPersonRule.ParseBool("false")).IsFalse();
    }
}
