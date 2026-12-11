using System;
using System.Globalization;
using Refii.Core;
using Refii.Text;

namespace Refii.Ui;

/// <summary>
/// THE IN-GAME BENCHMARK ROW (9B-4 AAA-15): one row on its own page, opened from the options menu. A on
/// it arms a run of the title's route (<see cref="Engine_Benchmark.ArmForActiveTitle"/>); the run starts a
/// few seconds after the menu closes, flies the route and posts the result. The row's caption says where
/// the run is (Start, Ready, Running), and its description repeats the last run's figures.
/// </summary>
/// <remarks>
/// Not a settings page: nothing is stored, so there is no commit and no listener; A acts on the row
/// (<see cref="RowsTakeAccept"/>). A title with no route shows the row as not available.
/// </remarks>
public sealed class Engine_UiBenchmarkPage : Engine_UiHostOptionsPage
{
	/// <summary>The menu command that opens the page.</summary>
	public const string OpenCommand = "options:benchmark";

	/// <summary>The one page.</summary>
	public static Engine_UiBenchmarkPage Page { get; } = new();

	private Engine_UiBenchmarkPage()
	{
	}

	/// <inheritdoc />
	public override string Name => "Benchmark";

	/// <inheritdoc />
	public override string Title => Engine_OwnWords.Say("REFII_BENCHMARK");

	/// <inheritdoc />
	public override int Count => 1;

	/// <inheritdoc />
	public override string RowTitle(int row) => Engine_OwnWords.Say("REFII_BENCHMARK_RUN");

	/// <inheritdoc />
	public override int Choices(int row) => 1;

	/// <inheritdoc />
	public override string Caption(int row, int index) => Engine_OwnWords.Say(CaptionKey(
		Engine_TitleGame.Active.BenchmarkRoute is not null, Engine_Benchmark.Current?.State));

	/// <summary>The caption's key for a title with or without a route and the shared run's state.</summary>
	public static string CaptionKey(bool hasRoute, Engine_Benchmark.Phase? state) =>
		!hasRoute ? "REFII_BENCHMARK_UNAVAILABLE"
		: state switch
		{
			Engine_Benchmark.Phase.Armed => "REFII_BENCHMARK_ARMED",
			Engine_Benchmark.Phase.Settling or Engine_Benchmark.Phase.Measuring => "REFII_BENCHMARK_RUNNING",
			_ => "REFII_BENCHMARK_START",
		};

	/// <inheritdoc />
	public override string Description(int row)
	{
		string text = Engine_OwnWords.Say("REFII_BENCHMARK_RUN_DESC");
		if (Engine_Benchmark.LastReport is { } last)
		{
			text += "\n" + Engine_OwnWords.Say("REFII_BENCHMARK_LAST",
				last.AverageFps.ToString("F0", CultureInfo.InvariantCulture),
				last.OnePercentLowFps.ToString("F0", CultureInfo.InvariantCulture));
		}

		return text;
	}

	/// <inheritdoc />
	public override int[] Read() => new[] { 0 };

	/// <inheritdoc />
	public override bool RowsTakeAccept => true;

	/// <inheritdoc />
	public override bool Commits => false;

	/// <inheritdoc />
	public override int Accepted(int row, int index)
	{
		Engine_Benchmark.ArmForActiveTitle();
		return index;
	}
}
