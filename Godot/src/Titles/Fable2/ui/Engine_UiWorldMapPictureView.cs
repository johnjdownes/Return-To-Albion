using System;
using System.Collections.Generic;
using Godot;

namespace Refii.Titles.Fable2;

using Refii.Ui;

/// <summary>
/// The picture map's nodes: the map art, a medallion per region (the art's own round icons, or the drawn seal
/// where an icon is missing), the rings, badges and dock names beside them and the hover card, standing as a
/// child of the live `Page2.Contents` so the book's own slide and fold carry them. It draws what it is fed and
/// decides nothing; the drive (`GameUi.WorldMapPicture`) places, hit-tests and words. Sprites use the minimap
/// markers' shader (`ui_world_marker.gdshader`, unlit, blended, on the UI's layer); the card's and the dock's
/// text is the host theme's own text mesh, so it is the game's font.
///
/// A medallion eases to <see cref="Engine_UiWorldMapPicture.GrowTo"/> times its size while it is hovered or
/// picked, and rises a little in Z so it stands over its neighbours; that animation lives here, and
/// <see cref="DrawnRadius"/> hands the drive the radius it is drawn at so a hit test and the picture agree.
/// </summary>
public sealed partial class Engine_UiWorldMapPictureView : Node3D
{
	/// <summary>What a medallion is badged with.</summary>
	[Flags]
	public enum Badge
	{
		None = 0,
		Quest = 1,
		Repair = 2,
		Family = 4,
		Key = 8,
	}

	/// <summary>
	/// One medallion to draw: its centre and radius in page units (before it grows), the icon's resource path
	/// (empty for none, which draws the fallback seal), whether its region is visited, where the hero is, which
	/// one is picked, its badges, and — for a dock medallion — the name to stand beneath it (null on the map).
	/// </summary>
	public readonly record struct Pin(
		Vector2 At, float Radius, string Icon, bool Visited, bool Here, bool Selected, Badge Badges,
		string? Label = null);

	/// <summary>
	/// What the page states this frame: its own bounds (the card stays inside them), the map art's rectangle,
	/// the seconds the frame took (the medallions' ease), the width a dock name may take, and whether the names are
	/// one line (the dock stands in the art's own band): then a name is cut to the width, not wrapped, and hangs just
	/// under the grown medallion and its ring.
	/// </summary>
	public readonly record struct Stage(Rect2 Page, Rect2 Map, float Delta, float LabelWidth, bool SingleLine = false);

	/// <summary>The card's padding and its distance from its medallion, in page units.</summary>
	public const float CardPad = 6f;

	public const float CardGap = 14f;

	/// <summary>The card's and the dock names' text sizes (a point size the theme picks its font for).</summary>
	private const int CardPointSize = 18;

	private const int LabelPointSize = 14;

	private static readonly StringName Param_tint = "tint";
	private static readonly StringName Param_tex = "tex";

	// A static initialiser that loads a resource crashes a test host that merely touches the type, so the
	// shader is loaded on first use.
	private static readonly Lazy<Shader> MarkerShader =
		new(() => GD.Load<Shader>("res://src/Engine/ui/ui_world_marker.gdshader"));

	private static readonly Color CardColour = new(0.93f, 0.87f, 0.72f, 0.97f);

	private static readonly Color CardInk = new(0.22f, 0.14f, 0.08f, 1f);

	private static readonly Color FadedInk = new(0.22f, 0.14f, 0.08f, 0.55f);

	/// <summary>The faded medallion's tint: the washed-out icon, a little translucent.</summary>
	private static readonly Color FadedTint = new(1f, 1f, 1f, 0.85f);

	/// <summary>How far an unvisited medallion's colour is drawn out.</summary>
	private const float FadedAmount = 0.85f;

	/// <summary>A medallion's two textures: its own colours and the faded ones.</summary>
	private sealed class IconArt
	{
		public Texture2D? Normal;
		public Texture2D? Faded;
	}

	/// <summary>The map art, or null when it could not be loaded.</summary>
	private Texture2D? _mapArt;

	private bool _mapTried;

	private ImageTexture? _white;

	private readonly Dictionary<Engine_UiWorldMapGlyphs.Glyph, ImageTexture> _glyphs = new();

	private MeshInstance3D? _map;

	private ShaderMaterial? _mapMaterial;

	/// <summary>The sprite quads, their materials, and what each last showed (a shader parameter is set only when it changes).</summary>
	private readonly List<MeshInstance3D> _sprites = new();

	private readonly List<ShaderMaterial> _spriteMaterials = new();

	private readonly List<Texture2D?> _spriteTexture = new();

	private readonly List<Color> _spriteTint = new();

	private int _spritesUsed;

	/// <summary>Each medallion's current grow (1 at rest) and drawn radius, by pin order.</summary>
	private float[] _grow = Array.Empty<float>();

	private float[] _radius = Array.Empty<float>();

	private MeshInstance3D? _cardBack;

	private ShaderMaterial? _cardBackMaterial;

	private MeshInstance3D? _cardLabel;

	private string _cardShown = string.Empty;

	private Vector2 _cardSize;

	/// <summary>The dock names' text nodes and what each shows.</summary>
	private readonly List<MeshInstance3D> _labels = new();

	private readonly List<(string Text, float Width, bool Visited, bool Single)> _labelShown = new();

	private float _labelHeight;

	/// <summary>Whether the map art stands (it is the page's floor; without it medallions still draw on the paper).</summary>
	public bool HasArt => _mapArt is not null;

	/// <summary>The radius medallion <paramref name="index"/> is drawn at now, or its stated radius before it has been drawn.</summary>
	public float DrawnRadius(int index, float stated) =>
		index >= 0 && index < _radius.Length && _radius[index] > 0f ? _radius[index] : stated;

	/// <summary>
	/// The height two dock-name lines take in the theme's font, for the page's layout to keep a strip for; a
	/// fixed height when there is no theme or font.
	/// </summary>
	public float LabelHeight(Engine_UiTheme? theme)
	{
		if (_labelHeight <= 0f && theme is not null)
		{
			(_, _, float line) = theme.Measure("Mg", LabelPointSize, 0f, 0);
			_labelHeight = line > 0f ? 2f * line : 0f;
		}

		return _labelHeight > 0f ? _labelHeight : 30f;
	}

	/// <summary>
	/// States this frame: the stage, the medallions, and the card — its text and the point it hangs from; null
	/// text hides it. Allocates nothing once the pools have grown to the page's size.
	/// </summary>
	public void Feed(
		in Stage stage, IReadOnlyList<Pin> pins, string? cardText, Vector2 cardMarker, Engine_UiTheme? theme)
	{
		EnsureParts();
		HideChooser();
		Visible = true;
		DrawMap(stage.Map);
		Grow(pins, stage.Delta);
		_spritesUsed = 0;
		int labels = 0;
		for (int i = 0; i < pins.Count; ++i)
		{
			DrawPin(pins[i], i);
			if (pins[i].Label is { } name)
			{
				DrawLabel(labels++, pins[i], i, name, stage.LabelWidth, theme, stage.SingleLine);
			}
		}

		for (int i = _spritesUsed; i < _sprites.Count; ++i)
		{
			_sprites[i].Visible = false;
		}

		for (int i = labels; i < _labels.Count; ++i)
		{
			_labels[i].Visible = false;
		}

		DrawCard(stage.Page, cardText, cardMarker, theme);
	}

	/// <summary>Takes the whole picture down.</summary>
	public void TakeDown()
	{
		HideChooser();
		Visible = false;
	}

	// ---------------------------------------------------------------------------------------
	// THE STOP POP-UP
	// ---------------------------------------------------------------------------------------

	private const float ChooserPad = 8f;

	private const float ChooserRowPad = 5f;

	private const float ChooserMinWidth = 110f;

	private static readonly Color HighlightTint = new(0.80f, 0.62f, 0.35f, 0.60f);

	private MeshInstance3D? _chooserBack;

	private MeshInstance3D? _chooserLight;

	private MeshInstance3D? _chooserTitle;

	private readonly List<MeshInstance3D> _chooserTexts = new();

	/// <summary>The rows' rectangles in the view's units (y up), valid for the first <see cref="_chooserRows"/>.</summary>
	private readonly Rect2[] _chooserRects = new Rect2[Engine_UiMenuBox.MaxOptions + 1];

	private int _chooserRows;

	private bool _chooserShown;

	private int _chooserVersion = -1;

	private string _chooserBackWord = string.Empty;

	private Vector2 _chooserSize;

	private float _chooserTitleHeight;

	private float _chooserRowHeight;

	/// <summary>The row of the pop-up (0..options, the last being Back) at a point in the view's units, or -1 when no pop-up stands.</summary>
	public int ChooserRowAt(Vector2 local) =>
		_chooserShown ? Engine_UiWorldMapPicture.ChooserRowAt(_chooserRects, _chooserRows, local) : -1;

	/// <summary>
	/// Draws the stop pop-up the guest's chooser box states (<see cref="Engine_UiMenuChooser"/>): a panel beside the
	/// picked medallion at <paramref name="marker"/>, the title, a row per stop and a last row of Back
	/// (<paramref name="back"/>), the row under the cursor lit. The card gives way to it. Words are measured only when
	/// the statement's version changes.
	/// </summary>
	public void FeedChooser(
		Engine_UiMenuChooser.Snapshot chooser, string back, Rect2 page, Vector2 marker, Engine_UiTheme? theme)
	{
		EnsureParts();

		// The pop-up stands on the picture, never in its place: a picture that is taken down (the page is the
		// readout or the minimap, or has not settled) is not put back up to carry it.
		if (theme is null || !Visible)
		{
			HideChooser();
			return;
		}

		_cardBack?.Hide();
		_cardLabel?.Hide();
		if (_chooserBack is null)
		{
			_chooserBack = Quad("ChooserBack", PanelMaterial(CardColour));
			_chooserLight = Quad("ChooserLight", PanelMaterial(HighlightTint));
			_chooserTitle = TextNode("ChooserTitle", CardPointSize, CardInk);
		}

		int rows = chooser.Rows;
		if (chooser.Version != _chooserVersion || back != _chooserBackWord)
		{
			MeasureChooser(chooser, back, rows, theme);
		}

		Rect2 panel = Engine_UiWorldMapPicture.ChooserPanel(page, marker, _chooserSize, CardGap);
		Engine_UiWorldMapPicture.ChooserRows(panel, ChooserPad, _chooserTitleHeight, _chooserRowHeight, rows, _chooserRects);
		_chooserRows = rows;
		_chooserShown = true;
		Vector2 centre = panel.GetCenter();
		_chooserBack.Position = new Vector3(centre.X, centre.Y, 5f);
		_chooserBack.Scale = new Vector3(panel.Size.X, panel.Size.Y, 1f);
		_chooserBack.Visible = true;
		Rect2 lit = _chooserRects[Math.Clamp(chooser.Selected, 0, rows - 1)];
		Vector2 litCentre = lit.GetCenter();
		_chooserLight!.Position = new Vector3(litCentre.X, litCentre.Y, 5.02f);
		_chooserLight.Scale = new Vector3(lit.Size.X, lit.Size.Y, 1f);
		_chooserLight.Visible = true;
		_chooserTitle!.Visible = _chooserTitleHeight > 0f;
		_chooserTitle.Position = new Vector3(panel.Position.X + ChooserPad + ChooserRowPad, panel.End.Y - ChooserPad, 5.05f);
		for (int i = 0; i < _chooserTexts.Count; ++i)
		{
			bool used = i < rows;
			_chooserTexts[i].Visible = used;
			if (used)
			{
				_chooserTexts[i].Position = new Vector3(
					_chooserRects[i].Position.X + ChooserRowPad, _chooserRects[i].End.Y - ChooserRowPad, 5.05f);
			}
		}
	}

	private ShaderMaterial PanelMaterial(Color tint)
	{
		var material = new ShaderMaterial { Shader = MarkerShader.Value };
		material.SetShaderParameter(Param_tex, _white!);
		material.SetShaderParameter(Param_tint, tint);
		return material;
	}

	/// <summary>Words every row and the title and sizes the panel to them.</summary>
	private void MeasureChooser(Engine_UiMenuChooser.Snapshot chooser, string back, int rows, Engine_UiTheme theme)
	{
		_chooserVersion = chooser.Version;
		_chooserBackWord = back;
		float width = 0f;
		float height = 0f;
		while (_chooserTexts.Count < rows)
		{
			_chooserTexts.Add(TextNode($"ChooserRow{_chooserTexts.Count}", CardPointSize, CardInk));
		}

		for (int i = 0; i < rows; ++i)
		{
			string text = i < chooser.Count ? chooser.Labels[i] ?? string.Empty : back;
			(_, float w, float h) = theme.Measure(text, CardPointSize, 0f, 0);
			width = Mathf.Max(width, w);
			height = Mathf.Max(height, h);
			MeshInstance3D label = _chooserTexts[i];
			label.SetMeta("text_colour", chooser.IsEnabled(i) ? CardInk : FadedInk);
			theme.SetMeshText(label, text);
		}

		_chooserTitleHeight = 0f;
		if (!string.IsNullOrEmpty(chooser.Title))
		{
			(_, float w, float h) = theme.Measure(chooser.Title, CardPointSize, 0f, 0);
			width = Mathf.Max(width, w);
			_chooserTitleHeight = h + ChooserRowPad;
			theme.SetMeshText(_chooserTitle!, chooser.Title);
		}

		_chooserRowHeight = height + (2f * ChooserRowPad);
		_chooserSize = new Vector2(
			Mathf.Max(ChooserMinWidth, width + (2f * ChooserRowPad)) + (2f * ChooserPad),
			(2f * ChooserPad) + _chooserTitleHeight + (rows * _chooserRowHeight));
	}

	/// <summary>Takes the pop-up down (its nodes stay, hidden).</summary>
	private void HideChooser()
	{
		if (!_chooserShown)
		{
			return;
		}

		_chooserShown = false;
		_chooserRows = 0;
		_chooserBack?.Hide();
		_chooserLight?.Hide();
		_chooserTitle?.Hide();
		foreach (MeshInstance3D text in _chooserTexts)
		{
			text.Hide();
		}
	}

	private void EnsureParts()
	{
		if (_white is null)
		{
			var image = Image.CreateEmpty(1, 1, false, Image.Format.Rgba8);
			image.SetPixel(0, 0, Colors.White);
			_white = Refii.Textures.Engine_TextureUpload.CreateFromImageSafe(image);
		}

		if (!_mapTried)
		{
			_mapTried = true;
			_mapArt = LoadArt();
		}

		if (_map is null)
		{
			_mapMaterial = new ShaderMaterial { Shader = MarkerShader.Value };
			_map = Quad("Map", _mapMaterial);
			if (_mapArt is not null)
			{
				_mapMaterial.SetShaderParameter(Param_tex, _mapArt);
			}

			_mapMaterial.SetShaderParameter(Param_tint, Colors.White);
		}

		if (_cardBack is null)
		{
			_cardBackMaterial = new ShaderMaterial { Shader = MarkerShader.Value };
			_cardBackMaterial.SetShaderParameter(Param_tex, _white);
			_cardBackMaterial.SetShaderParameter(Param_tint, CardColour);
			_cardBack = Quad("CardBack", _cardBackMaterial);
			_cardLabel = TextNode("CardText", CardPointSize, CardInk);
		}
	}

	private MeshInstance3D TextNode(string name, int pointSize, Color ink)
	{
		var label = new MeshInstance3D
		{
			Name = name,
			Visible = false,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
		};
		label.SetMeta("text_size", pointSize);
		label.SetMeta("text_halign", 0);
		label.SetMeta("text_valign", 0);
		label.SetMeta("text_wrap", 0);
		label.SetMeta("text_box", Vector2.Zero);
		label.SetMeta("text_colour", ink);
		AddChild(label);
		return label;
	}

	private MeshInstance3D Quad(string name, ShaderMaterial material)
	{
		var quad = new MeshInstance3D
		{
			Name = name,
			Mesh = new QuadMesh { Size = Vector2.One },
			MaterialOverride = material,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			Visible = false,
		};
		AddChild(quad);
		return quad;
	}

	// ---------------------------------------------------------------------------------------
	// THE ART
	// ---------------------------------------------------------------------------------------

	/// <summary>
	/// A picture's decoded bytes, for a build whose import has not run: the file's own bytes through the decoder its
	/// extension names; null when the file is missing or does not decode.
	/// </summary>
	internal static Image? LoadRawImage(string path)
	{
		if (!Godot.FileAccess.FileExists(path))
		{
			return null;
		}

		byte[] bytes = Godot.FileAccess.GetFileAsBytes(path);
		var image = new Image();
		Error result = Engine_UiWorldMapPicture.FormatOf(path) switch
		{
			Engine_UiWorldMapPicture.ArtFormat.Jpg => image.LoadJpgFromBuffer(bytes),
			Engine_UiWorldMapPicture.ArtFormat.Png => image.LoadPngFromBuffer(bytes),
			Engine_UiWorldMapPicture.ArtFormat.Webp => image.LoadWebpFromBuffer(bytes),
			_ => Error.FileUnrecognized,
		};
		return result == Error.Ok ? image : null;
	}

	/// <summary>
	/// A picture's texture: the imported one (its mipmaps are the import's) as it is, with no pixel read back; else,
	/// for a build whose import has not run, one made from the file's bytes with mipmaps. Null when neither stands.
	/// </summary>
	private static Texture2D? LoadTexture(string path)
	{
		if (Engine_UiWorldMapPicture.ModIconOf(path) is var (mod, inside))
		{
			// A mod's icon is a file in the package of the mod that named it, read once (the caller caches the
			// result), decoded at no more than ModIconLimit pixels and skipped when empty.
			if (Refii.Mods.ModEntries.ReadEnabledBytes(mod, Engine_UiWorldMapPicture.ModIconFolder + inside) is not { } bytes)
			{
				return null;
			}

			var picture = new Image();
			Error result = Engine_UiWorldMapPicture.FormatOf(inside) switch
			{
				Engine_UiWorldMapPicture.ArtFormat.Jpg => picture.LoadJpgFromBuffer(bytes),
				Engine_UiWorldMapPicture.ArtFormat.Png => picture.LoadPngFromBuffer(bytes),
				Engine_UiWorldMapPicture.ArtFormat.Webp => picture.LoadWebpFromBuffer(bytes),
				_ => Error.FileUnrecognized,
			};
			if (result != Error.Ok || picture.IsEmpty())
			{
				return null;
			}

			int longest = Math.Max(picture.GetWidth(), picture.GetHeight());
			if (longest > Engine_UiWorldMapPicture.ModIconLimit)
			{
				float scale = (float)Engine_UiWorldMapPicture.ModIconLimit / longest;
				picture.Resize(
					Math.Max(1, (int)(picture.GetWidth() * scale)), Math.Max(1, (int)(picture.GetHeight() * scale)),
					Image.Interpolation.Lanczos);
			}

			picture.GenerateMipmaps();
			return Refii.Textures.Engine_TextureUpload.CreateFromImageSafe(picture);
		}

		if (ResourceLoader.Exists(path) && ResourceLoader.Load<Texture2D>(path) is { } imported)
		{
			return imported;
		}

		if (LoadRawImage(path) is { } image)
		{
			image.GenerateMipmaps();
			return Refii.Textures.Engine_TextureUpload.CreateFromImageSafe(image);
		}

		return null;
	}

	/// <summary>The textures are shared by every pause session: reloading 36 icons on each opening is work for nothing.</summary>
	private static Texture2D? _sharedMap;

	private static bool _sharedMapTried;

	private static readonly Dictionary<string, IconArt> SharedIcons = new(StringComparer.Ordinal);

	/// <summary>The map's texture; null with a warning when it did not load — the medallions then draw on the paper.</summary>
	private static Texture2D? LoadArt()
	{
		if (!_sharedMapTried)
		{
			_sharedMapTried = true;
			_sharedMap = LoadTexture(Engine_UiWorldMapPicture.MapAsset);
			if (_sharedMap is null)
			{
				GD.PushWarning($"[worldmap-picture] the map art {Engine_UiWorldMapPicture.MapAsset} did not load — medallions only");
			}
		}

		return _sharedMap;
	}

	/// <summary>
	/// A medallion's two textures, loaded once: its own, and the faded copy beside it (`&lt;id&gt;_faded.png`, made by
	/// `tools/worldmap/cut_medallions.py`). A build with an icon but no faded copy washes the colour out of the
	/// icon's own pixels once, as a fallback; with no icon the seal is drawn instead.
	/// </summary>
	private static IconArt IconFor(string path)
	{
		if (SharedIcons.TryGetValue(path, out IconArt? known))
		{
			return known;
		}

		var art = new IconArt { Normal = LoadTexture(path) };
		SharedIcons[path] = art;
		if (art.Normal is null)
		{
			GD.PushWarning($"[worldmap-picture] the icon {path} did not load — the seal is drawn instead");
			return art;
		}

		art.Faded = LoadTexture(Engine_UiWorldMapPicture.FadedPath(path));
		if (art.Faded is null && art.Normal.GetImage() is { } image)
		{
			if (image.IsCompressed())
			{
				image.Decompress();
			}

			image.Convert(Image.Format.Rgba8);
			byte[] washed = image.GetData();
			Engine_UiWorldMapGlyphs.Desaturate(washed, FadedAmount);
			var grey = Image.CreateFromData(image.GetWidth(), image.GetHeight(), false, Image.Format.Rgba8, washed);
			grey.GenerateMipmaps();
			art.Faded = Refii.Textures.Engine_TextureUpload.CreateFromImageSafe(grey);
		}

		return art;
	}

	private void DrawMap(Rect2 rect)
	{
		if (_map is null || _mapArt is null)
		{
			_map?.Hide();
			return;
		}

		_map.Position = new Vector3(rect.Position.X + (rect.Size.X * 0.5f), rect.Position.Y + (rect.Size.Y * 0.5f), 1f);
		_map.Scale = new Vector3(rect.Size.X, rect.Size.Y, 1f);
		_map.Visible = true;
	}

	// ---------------------------------------------------------------------------------------
	// THE MEDALLIONS
	// ---------------------------------------------------------------------------------------

	/// <summary>Eases every medallion's size towards its target: grown while it is picked, 1 otherwise.</summary>
	private void Grow(IReadOnlyList<Pin> pins, float delta)
	{
		if (_grow.Length != pins.Count)
		{
			int was = _grow.Length;
			Array.Resize(ref _grow, pins.Count);
			Array.Resize(ref _radius, pins.Count);
			for (int i = was; i < pins.Count; ++i)
			{
				_grow[i] = 1f;
			}
		}

		for (int i = 0; i < pins.Count; ++i)
		{
			_grow[i] = Engine_UiWorldMapPicture.Ease(
				_grow[i], pins[i].Selected ? Engine_UiWorldMapPicture.GrowTo : 1f, delta);
			_radius[i] = pins[i].Radius * _grow[i];
		}
	}

	private void DrawPin(in Pin pin, int order)
	{
		float grow = _grow[order];
		float radius = _radius[order];
		float z = 2f + (order * 0.02f) + Engine_UiWorldMapPicture.Lift(grow);

		// The rings stand outside the medallion's own rim: the pick's inside the here ring.
		if (pin.Selected)
		{
			Glyph(Engine_UiWorldMapGlyphs.Glyph.Selected, pin.At, radius * 1.10f / 22f, z + 0.005f);
		}

		if (pin.Here)
		{
			Glyph(Engine_UiWorldMapGlyphs.Glyph.Here, pin.At, radius * 1.24f / 27f, z + 0.003f);
		}

		IconArt? art = pin.Icon.Length != 0 ? IconFor(pin.Icon) : null;
		Texture2D? medallion = art is null ? null : pin.Visited ? art.Normal : art.Faded;
		if (medallion is not null)
		{
			Sprite(medallion, pin.Visited ? Colors.White : FadedTint, pin.At, 2f * radius, z);
		}
		else if (pin.Visited)
		{
			Glyph(Engine_UiWorldMapGlyphs.Glyph.Seal, pin.At, radius / 17f, z);
		}
		else
		{
			Glyph(Engine_UiWorldMapGlyphs.Glyph.Faded, pin.At, radius / 14f, z);
		}

		// Small round badges at the medallion's top-right, a step apart along the rim.
		int slot = 0;
		float badgeScale = radius * 0.34f / 9f;
		foreach ((Badge badge, Engine_UiWorldMapGlyphs.Glyph glyph) in BadgeArt)
		{
			if ((pin.Badges & badge) == 0)
			{
				continue;
			}

			Vector2 at = pin.At + (new Vector2(0.72f, 0.72f) * radius) + new Vector2(slot * radius * 0.72f, 0f);
			Glyph(glyph, at, badgeScale, z + 0.01f);
			++slot;
		}
	}

	private static readonly (Badge Badge, Engine_UiWorldMapGlyphs.Glyph Glyph)[] BadgeArt =
	{
		(Badge.Quest, Engine_UiWorldMapGlyphs.Glyph.BadgeQuest),
		(Badge.Repair, Engine_UiWorldMapGlyphs.Glyph.BadgeRepair),
		(Badge.Family, Engine_UiWorldMapGlyphs.Glyph.BadgeFamily),
		(Badge.Key, Engine_UiWorldMapGlyphs.Glyph.BadgeKey),
	};

	/// <summary>A drawn glyph at <paramref name="scale"/> page units per design unit of its own art.</summary>
	private void Glyph(Engine_UiWorldMapGlyphs.Glyph glyph, Vector2 at, float scale, float z) =>
		Sprite(GlyphTexture(glyph), Colors.White, at, 2f * Engine_UiWorldMapGlyphs.ExtentOf(glyph) * scale, z);

	/// <summary>
	/// A square sprite of <paramref name="size"/> page units. A slot's shader parameters are set only when they
	/// differ from what the slot showed last frame: the pool is reused in the same order, so nearly every slot
	/// repeats itself, and a parameter write is a call into the engine.
	/// </summary>
	private void Sprite(Texture2D texture, Color tint, Vector2 at, float size, float z)
	{
		while (_sprites.Count <= _spritesUsed)
		{
			var material = new ShaderMaterial { Shader = MarkerShader.Value };
			_sprites.Add(Quad($"Sprite{_sprites.Count}", material));
			_spriteMaterials.Add(material);
			_spriteTexture.Add(null);
			_spriteTint.Add(default);
		}

		MeshInstance3D quad = _sprites[_spritesUsed];
		quad.Position = new Vector3(at.X, at.Y, z);
		quad.Scale = new Vector3(size, size, 1f);
		quad.Visible = true;
		ShaderMaterial material2 = _spriteMaterials[_spritesUsed];
		if (_spriteTint[_spritesUsed] != tint)
		{
			_spriteTint[_spritesUsed] = tint;
			material2.SetShaderParameter(Param_tint, tint);
		}

		if (!ReferenceEquals(_spriteTexture[_spritesUsed], texture))
		{
			_spriteTexture[_spritesUsed] = texture;
			material2.SetShaderParameter(Param_tex, texture);
		}

		++_spritesUsed;
	}

	private ImageTexture GlyphTexture(Engine_UiWorldMapGlyphs.Glyph glyph)
	{
		if (!_glyphs.TryGetValue(glyph, out ImageTexture? texture))
		{
			var image = Image.CreateFromData(
				Engine_UiWorldMapGlyphs.Size, Engine_UiWorldMapGlyphs.Size, false, Image.Format.Rgba8,
				Engine_UiWorldMapGlyphs.Render(glyph));
			texture = Refii.Textures.Engine_TextureUpload.CreateFromImageSafe(image);
			_glyphs[glyph] = texture;
		}

		return texture;
	}

	// ---------------------------------------------------------------------------------------
	// THE DOCK'S NAMES AND THE CARD
	// ---------------------------------------------------------------------------------------

	/// <summary>A dock medallion's name, centred under it: wrapped to the width its slot allows, or on one line cut to it (<paramref name="single"/>).</summary>
	private void DrawLabel(
		int slot, in Pin pin, int order, string text, float width, Engine_UiTheme? theme, bool single)
	{
		while (_labels.Count <= slot)
		{
			_labels.Add(TextNode($"DockName{_labels.Count}", LabelPointSize, CardInk));
			_labelShown.Add((string.Empty, 0f, true, false));
		}

		MeshInstance3D label = _labels[slot];
		if (theme is null || text.Length == 0)
		{
			label.Visible = false;
			return;
		}

		(string Text, float Width, bool Visited, bool Single) shown = _labelShown[slot];
		if (shown.Text != text || shown.Width != width || shown.Visited != pin.Visited || shown.Single != single)
		{
			_labelShown[slot] = (text, width, pin.Visited, single);
			label.SetMeta("text_halign", 1);
			label.SetMeta("text_wrap", single ? 0 : 1);
			label.SetMeta("text_box", new Vector2(width, 0f));
			label.SetMeta("text_colour", pin.Visited ? CardInk : FadedInk);

			// One line: cut to the slot with the markup-safe ellipsis, once per change of text (never per frame).
			string drawn = text;
			if (single)
			{
				(_, float glyphs, float line) = theme.Measure("Mg", LabelPointSize, 0f, 0);
				drawn = Engine_UiTextTruncate.Apply(
					text, (int)width, t => (int)theme.Measure(t, LabelPointSize, 0f, 0).Item2,
					Mathf.Max(1, (int)(glyphs * 0.5f)), (int)line, null);
			}

			theme.SetMeshText(label, drawn);
		}

		// Under the grown medallion (and its "here" ring), so a hovered one does not cover its own name.
		float below = single ? Engine_UiWorldMapPicture.LabelDrop(pin.Radius) : (pin.Radius * Engine_UiWorldMapPicture.GrowTo) + 2f;
		label.Position = new Vector3(pin.At.X, pin.At.Y - below, 2f + (order * 0.02f));
		label.Visible = true;
	}

	private void DrawCard(Rect2 page, string? text, Vector2 marker, Engine_UiTheme? theme)
	{
		if (_cardBack is null || _cardLabel is null)
		{
			return;
		}

		if (string.IsNullOrEmpty(text) || theme is null)
		{
			_cardBack.Visible = false;
			_cardLabel.Visible = false;
			return;
		}

		if (text != _cardShown)
		{
			_cardShown = text;
			(_, float width, float height) = theme.Measure(text, CardPointSize, 0f, 0);
			_cardSize = new Vector2(width, height) + new Vector2(2f * CardPad, 2f * CardPad);
			theme.SetMeshText(_cardLabel, text);
		}

		Vector2 origin = Engine_UiWorldMapPicture.CardOrigin(page, marker, _cardSize, CardGap);
		_cardBack.Position = new Vector3(origin.X + (_cardSize.X * 0.5f), origin.Y - (_cardSize.Y * 0.5f), 4f);
		_cardBack.Scale = new Vector3(_cardSize.X, _cardSize.Y, 1f);
		_cardBack.Visible = true;
		_cardLabel.Position = new Vector3(origin.X + CardPad, origin.Y - CardPad, 4.05f);
		_cardLabel.Visible = true;
	}
}
