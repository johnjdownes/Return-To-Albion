namespace Refii.Tests.Modding;

using System;
using System.IO;
using GdUnit4;
using Refii.Mods;
using static GdUnit4.Assertions;

/// <summary>The helper a built-in feature asks to stand down for a bundled mod.</summary>
[TestSuite]
public class ModSessionEnabledTests
{
    private static string TempRoot()
    {
        string root = Path.Combine(Path.GetTempPath(), "refii-enabled-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return root;
    }

    [TestCase]
    public void AnEnabledModAnswersTrueAnyOtherFalse()
    {
        string root = TempRoot();
        try
        {
            string ext = Refii.Core.Engine_Title.Active.ModExtension;
            string src = Path.Combine(root, "src");
            string mods = Path.Combine(root, "mods");
            Directory.CreateDirectory(Path.Combine(src, "first_person", "mod"));
            File.WriteAllText(Path.Combine(src, "first_person", "mod.toml"), "name = \"First Person\"\nversion = \"0.1.0\"\n");
            File.WriteAllText(Path.Combine(src, "first_person", "mod", "init.lua"), "Fp = 1\n");
            ModBundled.Install(src, mods, ext);
            File.WriteAllText(Path.Combine(mods, ModLoadOrder.Filename), "enabled = [\"quicksave\", \"first_person\"]\n");
            AssertThat(ModSession.IsEnabledInModsRoot(mods, "first_person")).IsTrue();
            AssertThat(ModSession.IsEnabledInModsRoot(mods, "FIRST_PERSON")).IsTrue();
            // Listed in loadorder.toml without an installed package on disk must answer false.
            AssertThat(ModSession.IsEnabledInModsRoot(mods, "quicksave")).IsFalse();
            AssertThat(ModSession.IsEnabledInModsRoot(mods, "skate")).IsFalse();
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [TestCase]
    public void ADisabledModAndAMissingRootAnswerFalse()
    {
        string root = TempRoot();
        try
        {
            File.WriteAllText(Path.Combine(root, ModLoadOrder.Filename), "enabled = [\"quicksave\"]\n");
            AssertThat(ModSession.IsEnabledInModsRoot(root, "first_person")).IsFalse();
        }
        finally
        {
            Directory.Delete(root, true);
        }

        AssertThat(ModSession.IsEnabledInModsRoot(Path.Combine(root, "missing"), "first_person")).IsFalse();
        AssertThat(ModSession.IsEnabledInModsRoot(null, "first_person")).IsFalse();
        AssertThat(ModSession.IsEnabledInModsRoot(string.Empty, "first_person")).IsFalse();
    }
}
