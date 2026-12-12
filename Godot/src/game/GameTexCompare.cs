using Godot;
using Refii.Text;
using Refii.Textures;
using Refii.Ui;

namespace Refii.Game;

/// <summary>
/// THE COMPARE ENHANCED TEXTURES KEY (<c>key_compare_enhanced_textures</c>, unbound by default): each
/// press flips between the AI-enhanced textures and the originals (<see cref="Engine_TexCompare"/>) and
/// says which is showing in a Refii notice. Idle unless the key is bound and pressed, so it costs
/// nothing per frame beyond the event test.
/// </summary>
public sealed partial class GameTexCompare : Node
{
	/// <summary>The id every comparison notice uses, so a new press replaces the one standing.</summary>
	private const uint NoticeId = Engine_UiNotices.HostIdBase | 1u;

	public override void _Input(InputEvent @event)
	{
		if (@event.IsEcho() || !@event.IsPressed())
		{
			return;
		}

		// A key typed into the dev menu, a rebind row or a text entry is not this key.
		if (GameDevMenu.KeyboardCaptured || Engine_UiInputCapture.Blocking || Engine_UiTextEntry.AnyOpen)
		{
			return;
		}

		if (!GameInput.Pressed(GameInput.TexCompareAction, @event))
		{
			return;
		}

		GetViewport().SetInputAsHandled();
		string word = Engine_TexCompare.Toggle() switch
		{
			Engine_TexCompare.Outcome.ShowOriginals => "REFII_TEXCOMPARE_ORIGINAL",
			Engine_TexCompare.Outcome.ShowEnhanced => "REFII_TEXCOMPARE_ENHANCED",
			Engine_TexCompare.Outcome.NeedsVulkan => "REFII_TEXCOMPARE_NEEDS_VULKAN",
			_ => "REFII_TEXCOMPARE_UNAVAILABLE",
		};
		Engine_UiNotices.Replace(NoticeId, 0, Engine_OwnWords.Say("REFII_TEXCOMPARE"), Engine_OwnWords.Say(word), 4f);
	}
}
