using System.Collections.Generic;

namespace Refii.Ui;

/// <summary>
/// THE SAVE ROWS IN GAME (9B-5a AAA-35): how many rolling backups each save keeps
/// (<see cref="Refii.Save.Engine_SaveBackups"/>), on <see cref="Engine_UiSettingsPage"/>. It applies
/// at the next save. One page for every title.
/// </summary>
public sealed class Engine_UiSaveOptions : Engine_UiSettingsPage
{
	public const string OpenCommand = "options:saves";

	public const string TitleKey = "REFII_SAVES";

	public static Engine_UiSaveOptions Page { get; } = new();

	private Engine_UiSaveOptions()
		: base("Saves", TitleKey, PageRows())
	{
	}

	private static RowSpec Spec(string key) => new(key, "REFII_SET_" + Token(key), "REFII_SET_" + Token(key) + "_DESC");

	/// <summary>The page's rows, in the order they show.</summary>
	public static IReadOnlyList<RowSpec> PageRows() => new[]
	{
		Spec(Refii.Save.Engine_SaveBackups.Key),
	};
}
