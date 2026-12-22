namespace Refii.Tests.Level;

using GdUnit4;
using static GdUnit4.Assertions;
using Refii.Level;
using Refii.Titles.Fable2;

/// <summary>The weather Fable 2 states for the outdoor levels the game files under caves/.</summary>
[TestSuite]
public class Fable2LevelRulesTests
{
    [TestCase(@"Albion\Caves\Westcliff\WestcliffExterior", "westcliffexterior")]
    [TestCase("albion/caves/bloodstone/bloodstone_assault", "bloodstone_assault")]
    public void AnOpenAirLevelUnderCavesGetsOutdoorWeather(string levelPath, string name)
    {
        var entry = new LevelEntry { World = "albion", LevelPath = levelPath, Name = name, Group = "caves" };

        DynamicWeatherRule? rule = Fable2LevelRules.WeatherRule(entry);
        AssertThat(rule.HasValue).IsTrue();
        AssertThat(rule!.Value.Mode).IsEqual(DynamicWeatherMode.Random);
    }

    [TestCase]
    public void ARealCaveIsLeftToTheShell()
    {
        var entry = new LevelEntry
        {
            World = "albion",
            LevelPath = "albion/caves/dunecrest/waterfallcave",
            Name = "waterfallcave",
            Group = "caves",
        };

        AssertThat(Fable2LevelRules.WeatherRule(entry).HasValue).IsFalse();
    }
}
