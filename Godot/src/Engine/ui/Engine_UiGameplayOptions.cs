using System.Collections.Generic;

namespace Refii.Ui;

/// <summary>
/// THE GAMEPLAY ROWS IN GAME (9B-6a AAA-36), on <see cref="Engine_UiSettingsPage"/>: pause when the
/// window loses focus (<see cref="Refii.Core.Engine_FocusPause"/>, desktop only), screenshots without
/// the HUD (<see cref="Refii.Core.Engine_Screenshot"/>) and what an achievement unlock shows
/// (<see cref="Engine_AchievementToastMode"/>), Fable II's automatic repair and co-op text chat
/// (<see cref="Refii.Net.Engine_CoopChat"/>). Each applies at once. One page for every title.
/// </summary>
public sealed class Engine_UiGameplayOptions : Engine_UiSettingsPage
{
	public const string OpenCommand = "options:gameplay";

	public const string TitleKey = "REFII_GAMEPLAY";

	public static Engine_UiGameplayOptions Page { get; } = new();

	private Engine_UiGameplayOptions()
		: base("Gameplay", TitleKey, PageRows())
	{
	}

	private static RowSpec Spec(string key) => new(key, "REFII_SET_" + Token(key), "REFII_SET_" + Token(key) + "_DESC");

	/// <summary>The page's rows, in the order they show.</summary>
	public static IReadOnlyList<RowSpec> PageRows() => new[]
	{
		Spec(Refii.Core.Engine_FocusPause.Key),
		Spec(Refii.Core.Engine_Screenshot.HideHudKey),
		Spec(Engine_AchievementToastMode.Key),
		// Fable II only (its definition's OwnerTitle hides it in Fable III).
		Spec(AutoRepairKey),
		// Fable II only: which page the Quests/Maps screen opens on.
		Spec(WorldMapPictureFirstKey),
		// 9B-6b AAA-41: co-op text chat (the Multiplayer page's Send a message row).
		Spec(Refii.Net.Engine_CoopChat.Key),
	};

	/// <summary>auto_repair_properties, Fable II's (Fable2AutoRepairRule.Key reads it: shared code names no title type).</summary>
	public const string AutoRepairKey = "auto_repair_properties";

	/// <summary>world_map_picture_first, Fable II's: the world map opens on the drawn picture rather than the list's readout.</summary>
	public const string WorldMapPictureFirstKey = "world_map_picture_first";
}
