using Refii.Mods;

namespace Refii.Titles.Fable2;

using Refii.Game;

/// <summary>
/// The core's entries of the shared list (<see cref="ModWheel"/>), which Fable 2 shows as the pause list's Extras
/// (<see cref="Fable2Extras"/>): the controller's Back is the spell wheel's, so no mods' wheel opens here.
/// </summary>
public partial class GameUi
{
	/// <summary>Photo mode's picture: our own art (tools/mod_wheel_icons.py), nothing of the game's.</summary>
	public const string PhotoModeWheelIcon = "res://assets/ui/wheel/photo_mode.png";

	/// <summary>
	/// The core's entries. Photo mode stands on the top sector, first among player one's entries. Choosing it asks
	/// photo mode to open on its next frame; it is a controller's only way in
	/// (<see cref="GamePhotoMode.PadComboOpens"/>), and a refusal (co-op, a cutscene, a menu) is photo
	/// mode's own (<see cref="GamePhotoMode.OpenRefusal"/>). Go to Partner stands beside it while a co-op
	/// partner is in the game (<see cref="GamePartnerPort"/>), for each player.
	/// </summary>
	private static void PutPhotoModeOnModWheel()
	{
		ModWheel.SetTop(new ModWheel.Fixed("{REFII_PHOTO_MODE}", PhotoModeWheelIcon, GamePhotoMode.RequestOpen)
		{
			// Player one's alone (an online joiner's seat plays player two): in co-op it answers with the refusal.
			Shown = seat => ModInput.PadPlayer(seat) == 1,
		});
		ModWheel.SetCore(GamePartnerPort.WheelSector, GamePartnerPort.WheelEntry);
	}
}
