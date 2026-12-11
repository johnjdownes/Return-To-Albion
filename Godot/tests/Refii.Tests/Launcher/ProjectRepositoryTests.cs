using System;
using System.IO;
using GdUnit4;
using Refii.Core;
using Refii.Launcher.Core;
using static GdUnit4.Assertions;

namespace Refii.Tests.Launcher;

/// <summary>
/// Which GitHub project the launcher reads releases, news, contributors and patches from: this
/// repository by default, with the original project's address in an older player config read as this one.
/// </summary>
[TestSuite]
public class ProjectRepositoryTests
{
    private static string[] RetiredNames => GitHubApi.RetiredRepositories;

    [TestCase]
    public void AnOriginalNameInAnOlderConfigIsReadAsThisRepository()
    {
        foreach (string stored in new[]
                 {
                     "Fable2Recomp/Fable-Return-to-Albion",
                     "Fable2Recomp/Fable2Remake",
                     "  fable2recomp/fable2remake ",
                     "FABLE2RECOMP/FABLE-RETURN-TO-ALBION",
                 })
        {
            AssertThat(GitHubApi.RetireOriginal(stored, RetiredNames, GitHubApi.Repository))
                .IsEqual("johnjdownes/Return-To-Albion");
        }
    }

    [TestCase]
    public void AnOriginalPageIsReadAsThisPageWithOrWithoutATrailingSlash()
    {
        string[] pages = GitHubApi.RetiredForms("https://github.com/");
        foreach (string page in pages)
        {
            AssertThat(GitHubApi.RetireOriginal(page, pages, GitHubApi.RepositoryPage)).IsEqual(GitHubApi.RepositoryPage);
            AssertThat(GitHubApi.RetireOriginal(page + "/", pages, GitHubApi.RepositoryPage)).IsEqual(GitHubApi.RepositoryPage);
        }

        AssertThat(pages[1]).IsEqual("https://github.com/Fable2Recomp/Fable2Remake");
    }

    [TestCase]
    public void AnyOtherStoredValueIsKeptAsItIs()
    {
        AssertThat(GitHubApi.RetireOriginal("someone/their-fork", RetiredNames, GitHubApi.Repository)).IsEqual("someone/their-fork");
        AssertThat(GitHubApi.RetireOriginal(string.Empty, RetiredNames, GitHubApi.Repository)).IsEqual(string.Empty);
        AssertThat(GitHubApi.RetireOriginal(" someone/their-fork/", RetiredNames, GitHubApi.Repository)).IsEqual(" someone/their-fork/");
    }

    [TestCase]
    public void TheBundledConfigNamesThisRepositoryAndNotTheOriginal()
    {
        string text = File.ReadAllText(Path.Combine(ProjectDirectory(), "assets", "launcher", "config.cfg"));

        AssertThat(text.Contains("Name=johnjdownes/Return-To-Albion")).IsTrue();
        AssertThat(text.Contains("PatchesLocation=https://raw.githubusercontent.com/johnjdownes/Return-To-Albion/main/src/hooks.cpp")).IsTrue();
        AssertThat(text.Contains("ProjectPage=https://github.com/johnjdownes/Return-To-Albion")).IsTrue();
        AssertThat(text.Contains("Fable2Recomp")).IsFalse();
    }

    [TestCase]
    public void AnOlderPlayerConfigReadsThisRepositoryThroughTheBundledDefaults()
    {
        string bundled = File.ReadAllText(Path.Combine(ProjectDirectory(), "assets", "launcher", "config.cfg"));
        string path = Path.Combine(Path.GetTempPath(), "refii-ini-" + Path.GetRandomFileName(), "config.cfg");
        try
        {
            Ini.LoadDefaultsFromText(bundled);
            foreach (string name in new[] { "Fable2Remake", "Fable-Return-to-Albion" })
            {
                Ini.LoadFromText(
                    "[Github]\nName=Fable2Recomp/" + name +
                    "\nPatchesLocation=https://raw.githubusercontent.com/Fable2Recomp/" + name + "/main/src/hooks.cpp\n" +
                    "[About]\nProjectPage=https://github.com/Fable2Recomp/" + name + "\n",
                    path);

                AssertThat(GitHubApi.GetRepositoryName()).IsEqual("johnjdownes/Return-To-Albion");
                AssertThat(GitHubApi.GetProjectPage()).IsEqual("https://github.com/johnjdownes/Return-To-Albion");
                AssertThat(PatchSource.GetPatchesLocation())
                    .IsEqual("https://raw.githubusercontent.com/johnjdownes/Return-To-Albion/main/src/hooks.cpp");
            }

            Ini.LoadFromText(
                "[Github]\nName=someone/their-fork\nPatchesLocation=https://example.invalid/hooks.cpp\n" +
                "[About]\nProjectPage=https://example.invalid/page\n",
                path);
            AssertThat(GitHubApi.GetRepositoryName()).IsEqual("someone/their-fork");
            AssertThat(GitHubApi.GetProjectPage()).IsEqual("https://example.invalid/page");
            AssertThat(PatchSource.GetPatchesLocation()).IsEqual("https://example.invalid/hooks.cpp");
        }
        finally
        {
            Ini.LoadDefaultsFromText(string.Empty);
            Ini.LoadFromText(string.Empty, path);
        }
    }

    private static string ProjectDirectory() =>
        Engine_NativeLibraries.FindProjectDirectory(AppContext.BaseDirectory)
        ?? throw new InvalidOperationException("The game project was not found above " + AppContext.BaseDirectory);
}
