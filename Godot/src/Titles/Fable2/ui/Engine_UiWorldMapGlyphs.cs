using Godot;

namespace Refii.Titles.Fable2;

/// <summary>
/// THE PICTURE MAP'S DRAWN GLYPHS, as pixels so the game ships no second set of images: a red seal for a visited
/// region and a faded dashed ring for one not yet visited (the fallbacks, drawn where a region's own medallion
/// icon is missing), the gold ring for where the hero is, the pick's ring, and small round badges (quest,
/// repair, family, silver key). Each glyph is drawn in design units (the seal is 17 across its radius), onto a
/// square texture whose half-extent <see cref="ExtentOf"/> states; the view scales design units to page
/// units. Pure: bytes in, no Godot object made.
/// </summary>
public static class Engine_UiWorldMapGlyphs
{
	public enum Glyph
	{
		Seal,
		Faded,
		Here,
		Selected,
		BadgeQuest,
		BadgeRepair,
		BadgeFamily,
		BadgeKey,
	}

	/// <summary>The texture's side in pixels.</summary>
	public const int Size = 64;

	private static readonly Color Ink = new(0x4a / 255f, 0x33 / 255f, 0x20 / 255f);
	private static readonly Color InkSoft = new(0x6b / 255f, 0x4a / 255f, 0x2e / 255f);
	private static readonly Color Cream = new(0xfb / 255f, 0xf1 / 255f, 0xdc / 255f);
	private static readonly Color Parchment = new(0xe6 / 255f, 0xd6 / 255f, 0xb2 / 255f);
	private static readonly Color Gold = new(0xc8 / 255f, 0xa0 / 255f, 0x3a / 255f);
	private static readonly Color SealRed = new(0x8e / 255f, 0x2f / 255f, 0x22 / 255f);
	private static readonly Color SealGold = new(0xe9 / 255f, 0xc9 / 255f, 0x9a / 255f);

	/// <summary>Whether a glyph is a badge (a small round disc beside a marker).</summary>
	public static bool IsBadge(Glyph glyph) => glyph >= Glyph.BadgeQuest;

	/// <summary>The design distance from a glyph's centre to its texture's edge.</summary>
	public static float ExtentOf(Glyph glyph) => IsBadge(glyph) ? 12f : 30f;

	/// <summary>The glyph's colour of its badge disc (the preview's `BADGE_ART`).</summary>
	private static Color BadgeColour(Glyph glyph) => glyph switch
	{
		Glyph.BadgeQuest => Gold,
		Glyph.BadgeRepair => new Color(0x9b / 255f, 0x3b / 255f, 0x2a / 255f),
		Glyph.BadgeFamily => new Color(0x7a / 255f, 0x4a / 255f, 0x7a / 255f),
		_ => new Color(0x8a / 255f, 0x8f / 255f, 0x98 / 255f),
	};

	/// <summary>The badge disc's own colour (the shader draws the disc crisply; only the mark is a picture).</summary>
	public static Color BadgeDiscColour(Glyph glyph) => BadgeColour(glyph);

	/// <summary>The dark ink of the rings and the badge rim, shared with the shader-drawn rings.</summary>
	public static Color InkColour => Ink;

	/// <summary>The cream of a badge's mark and of the selected ring's core.</summary>
	public static Color CreamColour => Cream;

	/// <summary>The gold of the "you are here" ring.</summary>
	public static Color GoldColour => Gold;

	/// <summary>The side in pixels of a badge's mark picture: it is drawn small, so a larger mark stays sharp when the map is large.</summary>
	public const int MarkSize = 128;

	/// <summary>
	/// A badge's MARK alone (cream on transparent) as <paramref name="size"/> by <paramref name="size"/> straight-alpha
	/// RGBA bytes over the badge's own extent: the disc and its rim are drawn by the medallion shader, crisp at any
	/// size, so only the small figure inside them is a picture. A glyph that is not a badge gives a clear picture.
	/// </summary>
	public static byte[] RenderMark(Glyph glyph, int size = MarkSize)
	{
		var pixels = new byte[size * size * 4];
		if (!IsBadge(glyph))
		{
			return pixels;
		}

		float extent = ExtentOf(glyph);
		float step = 2f * extent / size;
		for (int py = 0; py < size; ++py)
		{
			for (int px = 0; px < size; ++px)
			{
				var at = new Vector2(
					(((px + 0.5f) / size * 2f) - 1f) * extent, (((py + 0.5f) / size * 2f) - 1f) * extent);
				float coverage = Mark(glyph, at, step);
				int offset = ((py * size) + px) * 4;
				pixels[offset] = ToByte(Cream.R);
				pixels[offset + 1] = ToByte(Cream.G);
				pixels[offset + 2] = ToByte(Cream.B);
				pixels[offset + 3] = ToByte(coverage);
			}
		}

		return pixels;
	}

	/// <summary>The glyph as <paramref name="size"/> by <paramref name="size"/> straight-alpha RGBA bytes.</summary>
	public static byte[] Render(Glyph glyph, int size = Size)
	{
		var pixels = new byte[size * size * 4];
		float extent = ExtentOf(glyph);
		float step = 2f * extent / size;
		for (int py = 0; py < size; ++py)
		{
			for (int px = 0; px < size; ++px)
			{
				var at = new Vector2(
					(((px + 0.5f) / size * 2f) - 1f) * extent, (((py + 0.5f) / size * 2f) - 1f) * extent);
				Color colour = Sample(glyph, at, step);
				int offset = ((py * size) + px) * 4;
				pixels[offset] = ToByte(colour.R);
				pixels[offset + 1] = ToByte(colour.G);
				pixels[offset + 2] = ToByte(colour.B);
				pixels[offset + 3] = ToByte(colour.A);
			}
		}

		return pixels;
	}

	private static byte ToByte(float value) => (byte)Mathf.RoundToInt(Mathf.Clamp(value, 0f, 1f) * 255f);

	/// <summary>
	/// Draws the colour out of straight-alpha RGBA bytes in place, <paramref name="amount"/> of the way to
	/// their grey (0 leaves them, 1 is grey): a region not yet visited shows its medallion in washed-out colour.
	/// Alpha is kept, so the round edge stays round.
	/// </summary>
	public static void Desaturate(byte[] rgba, float amount)
	{
		amount = Mathf.Clamp(amount, 0f, 1f);
		for (int i = 0; i + 3 < rgba.Length; i += 4)
		{
			float grey = (0.299f * rgba[i]) + (0.587f * rgba[i + 1]) + (0.114f * rgba[i + 2]);
			rgba[i] = ToByte((rgba[i] + ((grey - rgba[i]) * amount)) / 255f);
			rgba[i + 1] = ToByte((rgba[i + 1] + ((grey - rgba[i + 1]) * amount)) / 255f);
			rgba[i + 2] = ToByte((rgba[i + 2] + ((grey - rgba[i + 2]) * amount)) / 255f);
		}
	}

	/// <summary>The glyph's colour at a design point (y down), layers laid over each other in the preview's order.</summary>
	private static Color Sample(Glyph glyph, Vector2 at, float step)
	{
		float distance = at.Length();
		Color colour = default;
		switch (glyph)
		{
			case Glyph.Seal:
				colour = Over(colour, SealRed, Disc(distance, 17f, step));
				colour = Over(colour, Ink, Ring(distance, 17f, 2f, step));
				colour = Over(colour, SealGold, Ring(distance, 11f, 1.4f, step));
				colour = Over(colour, SealGold, Disc(distance, 4f, step));
				break;
			case Glyph.Faded:
				colour = Over(colour, Parchment, Disc(distance, 14f, step) * 0.8f);
				colour = Over(colour, InkSoft, Ring(distance, 14f, 1.6f, step) * Dashes(at) * 0.8f);
				break;
			case Glyph.Here:
				colour = Over(colour, Gold, Ring(distance, 27f, 3f, step));
				break;
			case Glyph.Selected:
				colour = Over(colour, Ink, Ring(distance, 22f, 3f, step));
				colour = Over(colour, Cream, Ring(distance, 19.5f, 1.6f, step));
				break;
			default:
				colour = Over(colour, BadgeColour(glyph), Disc(distance, 9f, step));
				colour = Over(colour, Ink, Ring(distance, 9f, 1.2f, step));
				colour = Over(colour, Cream, Mark(glyph, at, step));
				break;
		}

		return colour;
	}

	/// <summary>The cream mark on a badge's disc: `!`, a wrench, a heart, a key.</summary>
	private static float Mark(Glyph glyph, Vector2 at, float step)
	{
		switch (glyph)
		{
			case Glyph.BadgeQuest:
				return Mathf.Max(
					Bar(at, new Vector2(0f, -5f), new Vector2(0f, 1f), 1.1f, step),
					Disc(at.DistanceTo(new Vector2(0f, 4f)), 1.3f, step));
			case Glyph.BadgeRepair:
				return Mathf.Max(
					Bar(at, new Vector2(-3.5f, 3.5f), new Vector2(2.5f, -2.5f), 1.0f, step),
					Disc(at.DistanceTo(new Vector2(3.5f, -3.5f)), 2.2f, step));
			case Glyph.BadgeFamily:
				return Heart(at);
			default:
				return Mathf.Max(
					Ring(at.DistanceTo(new Vector2(-2.5f, -2.5f)), 2.3f, 1.2f, step),
					Bar(at, new Vector2(-1f, -1f), new Vector2(4f, 4f), 0.9f, step));
		}
	}

	/// <summary>A heart: the implicit curve `(x² + y² − 1)³ − x²y³ ≤ 0`, y up, scaled to about 5.5 across.</summary>
	private static float Heart(Vector2 at)
	{
		float x = at.X / 5.2f;
		float y = (-at.Y + 0.4f) / 5.2f;
		float a = (x * x) + (y * y) - 1f;
		float field = (a * a * a) - (x * x * y * y * y);
		return Mathf.Clamp((-field / 0.35f) + 0.5f, 0f, 1f);
	}

	/// <summary>Coverage of a segment drawn as a bar of <paramref name="half"/> half-width.</summary>
	private static float Bar(Vector2 at, Vector2 from, Vector2 to, float half, float step)
	{
		Vector2 along = to - from;
		float t = Mathf.Clamp((at - from).Dot(along) / along.LengthSquared(), 0f, 1f);
		return Mathf.Clamp(((half - at.DistanceTo(from + (along * t))) / step) + 0.5f, 0f, 1f);
	}

	/// <summary>Coverage of a disc of radius <paramref name="radius"/>, softened across one pixel.</summary>
	private static float Disc(float distance, float radius, float step) =>
		Mathf.Clamp(((radius - distance) / step) + 0.5f, 0f, 1f);

	/// <summary>Coverage of a ring of radius <paramref name="radius"/> and <paramref name="width"/>.</summary>
	private static float Ring(float distance, float radius, float width, float step) =>
		Mathf.Clamp((((width * 0.5f) - Mathf.Abs(distance - radius)) / step) + 0.5f, 0f, 1f);

	/// <summary>The faded ring's dashes: thirteen, each four parts on and three off (the preview's `4 3`).</summary>
	private static float Dashes(Vector2 at)
	{
		float turns = (Mathf.Atan2(at.Y, at.X) / Mathf.Tau) + 0.5f;
		float inDash = (turns * 13f) - Mathf.Floor(turns * 13f);
		return inDash < 4f / 7f ? 1f : 0f;
	}

	/// <summary>One colour laid over another by straight alpha.</summary>
	private static Color Over(Color below, Color above, float coverage)
	{
		float alpha = above.A * coverage;
		float outAlpha = alpha + (below.A * (1f - alpha));
		if (outAlpha <= 0f)
		{
			return default;
		}

		float keep = below.A * (1f - alpha);
		return new Color(
			((above.R * alpha) + (below.R * keep)) / outAlpha,
			((above.G * alpha) + (below.G * keep)) / outAlpha,
			((above.B * alpha) + (below.B * keep)) / outAlpha,
			outAlpha);
	}
}
