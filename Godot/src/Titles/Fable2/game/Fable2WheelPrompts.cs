using System.Collections.Generic;
using Godot;
using Refii.Ui;

namespace Refii.Titles.Fable2;

/// <summary>
/// The spell wheel's button prompts, stacked in the game's manner: each line the pad's own button pictures (in the
/// player's style, so a PlayStation or Switch pad is named as it is printed) with its caption in the game's font
/// and HUD colours. Built again only when the words or the pictures change.
/// </summary>
internal sealed partial class Fable2WheelPrompts : Node3D
{
	private const float LineStep = 36f;
	private const float GlyphSize = 34f;

	private object? _lines;
	private int _glyphs = -1;

	/// <summary>
	/// Shows <paramref name="lines"/>: the buttons of each (by glyph name) and its caption. Built again only for
	/// another list, so the caller keeps one while its words stand.
	/// </summary>
	public void State(Engine_UiTheme theme, IReadOnlyList<(string[] Buttons, string Caption)> lines)
	{
		Visible = true;
		if (ReferenceEquals(_lines, lines) && _glyphs == Engine_UiKeyGlyphs.Generation)
		{
			return;
		}

		_lines = lines;
		_glyphs = Engine_UiKeyGlyphs.Generation;
		foreach (Node child in GetChildren())
		{
			RemoveChild(child);
			child.QueueFree();
		}

		for (int i = 0; i < lines.Count; ++i)
		{
			float y = -i * LineStep;
			string[] buttons = lines[i].Buttons;
			for (int b = 0; b < buttons.Length; ++b)
			{
				// On the keyboard the keycap shows the bound key, not the pad button's name.
				string key = Engine_UiKeyGlyphs.LabelFor?.Invoke(buttons[b]) ?? buttons[b];
				if (Engine_UiKeyGlyphs.ActionGlyph(key, buttons[b]) is { } glyph)
				{
					AddChild(new MeshInstance3D
					{
						Mesh = new QuadMesh { Size = new Vector2(GlyphSize, GlyphSize) },
						MaterialOverride = Engine_UiTheme.IconMaterial(glyph, 1f),
						Position = new Vector3((b - buttons.Length) * GlyphSize, y, 0f),
						CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
					});
				}
			}

			if (theme.Label(lines[i].Caption, Engine_UiHudTextStyle.BodySize, Engine_UiHudTextStyle.BodyColour,
					horizontalAlign: 0) is { } label)
			{
				label.Position = new Vector3(4f, y, 0f);
				AddChild(label);
			}
		}
	}
}
