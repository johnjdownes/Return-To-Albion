using System;
using System.Collections.Generic;
using GdUnit4;
using Refii.Core;
using Refii.Ui;
using static GdUnit4.Assertions;

namespace Refii.Tests;

/// <summary>Verifies cross-platform RAM tier classification, config override precedence, and low-RAM book prebuild gating.</summary>
[TestSuite]
public sealed class EngineMemoryTierTests
{
    [TestCase]
    public void ClassifiesTotalMemoryBytesIntoLowMediumAndHigh()
    {
        AssertThat(Engine_MemoryTier.ClassifyTotalMemoryBytes(0)).IsEqual(MemoryTier.High);
        AssertThat(Engine_MemoryTier.ClassifyTotalMemoryBytes(-1)).IsEqual(MemoryTier.High);
        AssertThat(Engine_MemoryTier.ClassifyTotalMemoryBytes(6L << 30)).IsEqual(MemoryTier.Low);
        AssertThat(Engine_MemoryTier.ClassifyTotalMemoryBytes(Engine_MemoryTier.LowRamThresholdBytes - 1)).IsEqual(MemoryTier.Low);
        AssertThat(Engine_MemoryTier.ClassifyTotalMemoryBytes(Engine_MemoryTier.LowRamThresholdBytes)).IsEqual(MemoryTier.Medium);
        AssertThat(Engine_MemoryTier.ClassifyTotalMemoryBytes(8L << 30)).IsEqual(MemoryTier.Medium);
        AssertThat(Engine_MemoryTier.ClassifyTotalMemoryBytes(Engine_MemoryTier.HighRamThresholdBytes - 1)).IsEqual(MemoryTier.Medium);
        AssertThat(Engine_MemoryTier.ClassifyTotalMemoryBytes(Engine_MemoryTier.HighRamThresholdBytes)).IsEqual(MemoryTier.High);
        AssertThat(Engine_MemoryTier.ClassifyTotalMemoryBytes(16L << 30)).IsEqual(MemoryTier.High);
    }

    [TestCase]
    public void ResolvesLowRamModeWithLegacyFallbackAndPrecedence()
    {
        var empty = new Dictionary<string, string>();
        AssertThat(Engine_MemoryTier.ResolveLowRamMode(empty, lowRamHardware: true)).IsTrue();
        AssertThat(Engine_MemoryTier.ResolveLowRamMode(empty, lowRamHardware: false)).IsFalse();

        var legacyOnly = new Dictionary<string, string> { [Engine_MemoryTier.LegacyLowRamModeKey] = "on" };
        AssertThat(Engine_MemoryTier.ResolveLowRamMode(legacyOnly, lowRamHardware: false)).IsTrue();

        var preferredWins = new Dictionary<string, string>
        {
            [Engine_MemoryTier.LowRamModeKey] = "off",
            [Engine_MemoryTier.LegacyLowRamModeKey] = "on",
        };
        AssertThat(Engine_MemoryTier.ResolveLowRamMode(preferredWins, lowRamHardware: true)).IsFalse();

        var autoFallsBackToHardware = new Dictionary<string, string>
        {
            [Engine_MemoryTier.LowRamModeKey] = "auto",
            [Engine_MemoryTier.LegacyLowRamModeKey] = "off",
        };
        AssertThat(Engine_MemoryTier.ResolveLowRamMode(autoFallsBackToHardware, lowRamHardware: true)).IsTrue();
    }

    [TestCase]
    public void ResolvesEffectiveTierFromHardwareAndLowRamToggle()
    {
        AssertThat(Engine_MemoryTier.ResolveEffectiveTier(MemoryTier.High, isLowRam: true)).IsEqual(MemoryTier.Low);
        AssertThat(Engine_MemoryTier.ResolveEffectiveTier(MemoryTier.Medium, isLowRam: true)).IsEqual(MemoryTier.Low);
        AssertThat(Engine_MemoryTier.ResolveEffectiveTier(MemoryTier.Low, isLowRam: false)).IsEqual(MemoryTier.Medium);
        AssertThat(Engine_MemoryTier.ResolveEffectiveTier(MemoryTier.Medium, isLowRam: false)).IsEqual(MemoryTier.Medium);
        AssertThat(Engine_MemoryTier.ResolveEffectiveTier(MemoryTier.High, isLowRam: false)).IsEqual(MemoryTier.High);
    }

    [TestCase]
    public void UiBookPrebuildHonorsCoreBooksAndLowRamGate()
    {
        AssertThat(Engine_UiBookPrebuild.Wants("pause", lowRam: false)).IsTrue();
        AssertThat(Engine_UiBookPrebuild.Wants("items", lowRam: false)).IsTrue();
        AssertThat(Engine_UiBookPrebuild.Wants("abilities", lowRam: false)).IsFalse();
        AssertThat(Engine_UiBookPrebuild.Wants("pause", lowRam: true)).IsFalse();
        AssertThat(Engine_UiBookPrebuild.Wants("items", lowRam: true)).IsFalse();
    }

    [TestCase]
    public void LoadCollectionArmsAreOffUnlessConfiguredAndOmittedFromPresets()
    {
        var none = new Dictionary<string, string>();
        AssertThat(Engine_MemoryTier.LoadPlanFrom(none)).IsEqual(default(Engine_MemoryTier.LoadPlan));
        AssertThat(Engine_MemoryTier.LoadPlanFrom(none).Any).IsFalse();
        foreach (string key in new[] { Engine_MemoryTier.BigCoreThreadKey, Engine_MemoryTier.NonBlockingKey, Engine_MemoryTier.CeilingKey })
        {
            foreach (var profile in new[] { Refii.Launcher.Core.SettingMetadata.DesktopForwardPlus, Refii.Launcher.Core.SettingMetadata.MobilePhone })
            {
                foreach (string preset in Refii.Launcher.Core.GraphicsPresets.Order)
                {
                    AssertThat(Refii.Launcher.Core.GraphicsPresets.Values(preset, profile)!.ContainsKey(key)).IsFalse();
                }
            }
        }
    }

    [TestCase]
    public void LoadCollectionArmsParseTheirKeys()
    {
        AssertThat(Engine_MemoryTier.LoadPlanFrom(new Dictionary<string, string> { [Engine_MemoryTier.BigCoreThreadKey] = "true" }))
            .IsEqual(new Engine_MemoryTier.LoadPlan(true, false, 0));
        AssertThat(Engine_MemoryTier.LoadPlanFrom(new Dictionary<string, string> { [Engine_MemoryTier.NonBlockingKey] = "true" }))
            .IsEqual(new Engine_MemoryTier.LoadPlan(false, true, 0));
        AssertThat(Engine_MemoryTier.LoadPlanFrom(new Dictionary<string, string> { [Engine_MemoryTier.CeilingKey] = "1536" }))
            .IsEqual(new Engine_MemoryTier.LoadPlan(false, false, 1536L << 20));
        AssertThat(Engine_MemoryTier.LoadPlanFrom(new Dictionary<string, string> { [Engine_MemoryTier.CeilingKey] = "-5" }).Any).IsFalse();
    }

    [TestCase]
    public void LoadCollectionTriggersAtCeilingOrHeadroomFloor()
    {
        long ceiling = 1536L << 20;
        long floor = Engine_MemoryTier.LoadHeadroomFloorBytes;
        AssertThat(Engine_MemoryTier.NearLimit(ceiling - 1, ceiling, floor)).IsFalse();
        AssertThat(Engine_MemoryTier.NearLimit(ceiling, ceiling, floor + (1L << 30))).IsTrue();
        AssertThat(Engine_MemoryTier.NearLimit(1L << 28, ceiling, floor - 1)).IsTrue();
        AssertThat(Engine_MemoryTier.NearLimit(1L << 28, ceiling, -1)).IsTrue();
    }

    [TestCase]
    public void HeadroomSumsMemAvailableAndSwapFree()
    {
        AssertThat(Engine_MemoryTier.HeadroomBytes("MemTotal: 9 kB\nMemAvailable:    1000 kB\nSwapTotal: 5 kB\nSwapFree:   24 kB\n")).IsEqual(1024L * 1024);
        AssertThat(Engine_MemoryTier.HeadroomBytes("MemAvailable:    1000 kB\n")).IsEqual(1000L * 1024);
        AssertThat(Engine_MemoryTier.HeadroomBytes("MemTotal: 9 kB\nSwapFree: 24 kB\n")).IsEqual(-1L);
        AssertThat(Engine_MemoryTier.HeadroomBytes("MemAvailable: lots\n")).IsEqual(-1L);
    }

    [TestCase]
    public void ReadTotalMemoryBytesMatchesProcMeminfoWhenAvailable()
    {
        long procKb = Engine_MemoryTier.ReadProcMeminfoKilobytes("MemTotal:");
        if (procKb > 0)
        {
            bool desktopLinux = OperatingSystem.IsLinux() && !OperatingSystem.IsAndroid();
            long expected = Engine_MemoryTier.TotalMemoryBytes(
                procKb * 1024L, GC.GetGCMemoryInfo().TotalAvailableMemoryBytes, desktopLinux);
            AssertThat(Engine_MemoryTier.ReadTotalMemoryBytes()).IsEqual(expected);
        }
    }

    [TestCase]
    public void DesktopLinuxTakesTheSmallerOfMeminfoAndTheCgroupLimit()
    {
        const long Machine = 32L << 30;
        const long Cgroup = 6L << 30;

        // A container or Flatpak scope limited to 6 GiB on a 32 GiB machine is a Low-tier machine.
        AssertThat(Engine_MemoryTier.TotalMemoryBytes(Machine, Cgroup, desktopLinux: true)).IsEqual(Cgroup);
        AssertThat(Engine_MemoryTier.ClassifyTotalMemoryBytes(
            Engine_MemoryTier.TotalMemoryBytes(Machine, Cgroup, desktopLinux: true))).IsEqual(MemoryTier.Low);

        // Android and anywhere else keep /proc/meminfo, as before.
        AssertThat(Engine_MemoryTier.TotalMemoryBytes(Machine, Cgroup, desktopLinux: false)).IsEqual(Machine);

        // One source unread: the other.
        AssertThat(Engine_MemoryTier.TotalMemoryBytes(-1, Cgroup, desktopLinux: true)).IsEqual(Cgroup);
        AssertThat(Engine_MemoryTier.TotalMemoryBytes(Machine, 0, desktopLinux: true)).IsEqual(Machine);
        AssertThat(Engine_MemoryTier.TotalMemoryBytes(-1, 0, desktopLinux: true)).IsEqual(0L);

        AssertThat(Engine_MemoryTier.CombinedHeadroomBytes(10L << 30, 1L << 30, desktopLinux: true)).IsEqual(1L << 30);
        AssertThat(Engine_MemoryTier.CombinedHeadroomBytes(10L << 30, 1L << 30, desktopLinux: false)).IsEqual(10L << 30);
        AssertThat(Engine_MemoryTier.CombinedHeadroomBytes(-1, 1L << 30, desktopLinux: true)).IsEqual(1L << 30);
        AssertThat(Engine_MemoryTier.CombinedHeadroomBytes(-1, -1, desktopLinux: true)).IsEqual(-1L);
    }
}
