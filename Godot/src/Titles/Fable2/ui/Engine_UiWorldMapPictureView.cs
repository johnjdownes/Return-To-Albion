using System;
using System.Collections.Generic;
using Godot;

namespace Refii.Titles.Fable2;

using Refii.Ui;

/// <summary>
/// The picture map's nodes. It stands on the UI's menu layer in CANVAS units (y up, origin at the centre) and
/// draws two things, whichever it is fed: the open map (<see cref="FeedFull"/>: a backdrop over the whole canvas,
/// the map art with a medallion per on-map region, the info panel under the list's column and the prompt line under
/// the map) or the preview of the closed `WorldMap` row's page (<see cref="FeedPreview"/>: the art and a prompt
/// line, nothing else). It draws what it is fed and decides nothing; the drive (`GameUi.WorldMapPicture`) lays
/// out, hit-tests and words. The list of places is NOT drawn here: it is the pause menu's own widget
/// (<see cref="Engine_FrontEndMenuView"/>) that the drive stands over this view. Sprites use the minimap markers'
/// shader (`ui_world_marker.gdshader`, unlit, blended, on the UI's layer); the medallions and badges use
/// `ui_worldmap_medallion.gdshader`, whose rings are analytic bands, crisp at any size; the text is the host
/// theme's own text mesh, so it is the game's font and draws the prompt's inline button icons.
///
/// A medallion eases to <see cref="Engine_UiWorldMapPicture.GrowTo"/> times its size while it is selected, and
/// rises a little in Z so it stands over its neighbours; that animation lives here, and
/// <see cref="DrawnRadius"/> hands the drive the radius it is drawn at so a hit test and the picture agree.
/// </summary>
public sealed partial class Engine_UiWorldMapPictureView : Node3D
{
	/// <summary>What a place is badged with.</summary>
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
	/// One medallion to draw: its centre and radius in canvas units (before it grows), the icon's resource path
	/// (empty for none, which draws the fallback seal), whether its region is visited, where the hero is, which
	/// one is selected, and its badges.
	/// </summary>
	public readonly record struct Pin(
		Vector2 At, float Radius, string Icon, bool Visited, bool Here, bool Selected, Badge Badges);

	/// <summary>What the drive states for the open map: where everything stands, and the seconds the frame took (the medallions' ease).</summary>
	public readonly record struct FullStage(Engine_UiWorldMapPicture.FullLayout Layout, float Delta);

	/// <summary>The flat backdrop's colour, drawn when no backdrop picture is shipped.</summary>
	public static readonly Color BackdropColour = new(0.09f, 0.07f, 0.05f, 1f);

	/// <summary>How much the backdrop picture is darkened (multiplied) so the list and panel text read on it.</summary>
	public const float BackdropDim = 0.85f;

	/// <summary>The prompt line's ink on the backdrop.</summary>
	public static readonly Color PromptInk = new(0.93f, 0.87f, 0.72f, 1f);

	/// <summary>The panel's ink: the list widget's own label colour, so the panel reads as part of the same menu.</summary>
	public static Color PanelInk => Engine_FrontEndMenuView.LabelColour;

	/// <summary>The design sizes of the text (times the layout's scale, as a rounded point size).</summary>
	private const float PanelTitlePoints = 27f;

	private const float PanelBodyPoints = 19f;

	private const float PromptPoints = 20f;

	/// <summary>The padding inside the panel, and the gap between its title and body, in design units.</summary>
	private const float PanelPad = 12f;

	private const float TitleGap = 6f;

	private static readonly StringName Param_tint = "tint";
	private static readonly StringName Param_tex = "tex";

	// A static initialiser that loads a resource crashes a test host that merely touches the type, so the
	// shaders are loaded on first use.
	private static readonly Lazy<Shader> MarkerShader =
		new(() => GD.Load<Shader>("res://src/Engine/ui/ui_world_marker.gdshader"));

	private static readonly Lazy<Shader> MedallionShader =
		new(() => GD.Load<Shader>("res://src/Titles/Fable2/ui/ui_worldmap_medallion.gdshader"));

	/// <summary>The faded medallion's tint: the washed-out icon, a little translucent.</summary>
	private static readonly Color FadedTint = new(1f, 1f, 1f, 0.85f);

	/// <summary>How far an unvisited medallion's colour is drawn out.</summary>
	private const float FadedAmount = 0.85f;

	/// <summary>The quad a medallion is drawn in is this many radii across a half-size: it holds the outermost ring ("here", 1.31 radii).</summary>
	public const float QuadHalfRadii = 1.34f;

	/// <summary>The medallion's rim ring runs from this many radii to <see cref="RimOuterRadii"/>, over the icon's own baked rim.</summary>
	public const float RimInnerRadii = 0.90f;

	/// <summary>See <see cref="RimInnerRadii"/>.</summary>
	public const float RimOuterRadii = 1.03f;

	/// <summary>A badge's disc is this many radii across its radius, and its quad's half-size is <see cref="BadgeQuadRadii"/>.</summary>
	private const float BadgeDiscRadii = 0.34f;

	private const float BadgeQuadRadii = 0.34f * 12f / 9f;

	/// <summary>A medallion's two textures: its own colours and the faded ones.</summary>
	private sealed class IconArt
	{
		public Texture2D? Normal;
		public Texture2D? Faded;
	}

	/// <summary>A text node and what it last showed, so a string is meshed and measured only when it changes.</summary>
	private sealed class TextSlot
	{
		public TextSlot(MeshInstance3D node) => Node = node;

		public MeshInstance3D Node { get; }

		public string Text { get; set; } = string.Empty;

		public int Size { get; set; }

		public Color Ink { get; set; }

		public float Box { get; set; } = -1f;

		public float Width { get; set; }

		public float Height { get; set; }
	}

	/// <summary>
	/// What a medallion quad's shader parameters stand at (so a parameter is written only when the look changes: the
	/// pool is reused in the same order, and nearly every quad repeats itself frame to frame).
	/// </summary>
	private readonly record struct Look(
		Texture2D? Picture, Color Tint, Color Disc, float Inner, float TexExtent, float RimWidth, Color Rim,
		bool Selected, bool Here);

	/// <summary>The map art, or null when it could not be loaded.</summary>
	private Texture2D? _mapArt;

	private bool _mapTried;

	private ImageTexture? _white;

	private readonly Dictionary<Engine_UiWorldMapGlyphs.Glyph, ImageTexture> _glyphs = new();

	private readonly Dictionary<Engine_UiWorldMapGlyphs.Glyph, ImageTexture> _marks = new();

	private MeshInstance3D? _map;

	private ShaderMaterial? _mapMaterial;

	/// <summary>The sprite quads, their materials, and what each last showed (a shader parameter is set only when it changes).</summary>
	private readonly List<MeshInstance3D> _sprites = new();

	private readonly List<ShaderMaterial> _spriteMaterials = new();

	private readonly List<Texture2D?> _spriteTexture = new();

	private readonly List<Color> _spriteTint = new();

	private int _spritesUsed;

	/// <summary>The medallion and badge quads (the medallion shader), their materials, and the look each last had.</summary>
	private readonly List<MeshInstance3D> _medallions = new();

	private readonly List<ShaderMaterial> _medallionMaterials = new();

	private readonly List<Look?> _medallionLooks = new();

	private int _medallionsUsed;

	/// <summary>Each medallion's current grow (1 at rest) and drawn radius, by pin order.</summary>
	private float[] _grow = Array.Empty<float>();

	private float[] _radius = Array.Empty<float>();

	// The open map's own parts.
	private MeshInstance3D? _backdrop;

	private MeshInstance3D? _backdropArt;

	private bool _backdropTried;

	private Texture2D? _backdropTexture;

	private MeshInstance3D? _panelRule;

	private TextSlot? _panelTitle;

	private TextSlot? _panelBody;

	private TextSlot? _prompt;

	/// <summary>Where the prompt line stood in the last frame, for the chooser's frames (which restate only the prompt's words).</summary>
	private Rect2 _promptRect;

	private Color _promptInk = PromptInk;

	private int _promptSize;

	// What the last layout and theme gave: the scale and the panel's width.
	private float _scale = 1f;

	private float _panelWidth;

	private string? _panelHeightTitle;
	private string? _panelHeightBody;
	private float _panelHeightWidth = -1f;
	private float _panelHeightScale = -1f;
	private float _panelHeight;

	// The panel body's fitted size, cached by the text, the size asked for, the room and the box width it was fitted to.
	private string? _bodyFitText;

	private int _bodyFitAsk;

	private float _bodyFitRoom = -1f;

	private float _bodyFitBox = -1f;

	private int _bodyFitSize;

	/// <summary>Whether the map art loaded (known once the view has been fed; without it the medallions still draw, over the backdrop).</summary>
	public bool HasArt => _mapArt is not null;

	/// <summary>Whether the backdrop picture is standing (the file was found and loaded); false means the flat colour.</summary>
	public bool HasBackdropPicture => _backdropTexture is not null;

	/// <summary>The radius medallion <paramref name="index"/> is drawn at now, or its stated radius before it has been drawn.</summary>
	public float DrawnRadius(int index, float stated) =>
		index >= 0 && index < _radius.Length && _radius[index] > 0f ? _radius[index] : stated;

	private static int PointSize(float design, float scale) => Math.Max(1, (int)MathF.Round(design * scale));

	/// <summary>
	/// Takes a layout's measures: its scale and the panel's width. Called by <see cref="FeedFull"/>, and by the
	/// drive before it hit-tests so both use the same numbers.
	/// </summary>
	public void Measure(in Engine_UiWorldMapPicture.FullLayout layout, Engine_UiTheme? theme)
	{
		_scale = layout.Scale;
		_panelWidth = layout.Panel.Size.X;
	}

	/// <summary>
	/// The height the panel wants for this title and body: the text at the panel's width and the padding, cached by
	/// the strings (and the width and scale they were measured at). Zero when there is no theme, so the layout falls
	/// back to the panel's smallest height.
	/// </summary>
	public float PanelHeight(string? title, string? body, Engine_UiTheme? theme)
	{
		if (theme is null)
		{
			return 0f;
		}

		float width = _panelWidth > 0f ? _panelWidth : 320f * _scale;
		if (_panelHeightTitle == title && _panelHeightBody == body && _panelHeightWidth == width &&
			_panelHeightScale == _scale)
		{
			return _panelHeight;
		}

		float pad = PanelPad * _scale;
		float height = 2f * pad;
		if (!string.IsNullOrEmpty(title))
		{
			height += theme.Measure(title, PointSize(PanelTitlePoints, _scale), 0f, 0).Height;
		}

		if (!string.IsNullOrEmpty(body))
		{
			height += TitleGap * _scale;
			height += theme.Measure(body, PointSize(PanelBodyPoints, _scale), Math.Max(1f, width - (2f * pad)), 1).Height;
		}

		_panelHeightTitle = title;
		_panelHeightBody = body;
		_panelHeightWidth = width;
		_panelHeightScale = _scale;
		_panelHeight = height;
		return height;
	}

	/// <summary>
	/// States the open map this frame: the layout, the medallions (the on-map places), the panel's title and body
	/// (null title hides them), and the prompt line. Allocates nothing once the pools have grown.
	/// </summary>
	public void FeedFull(
		in FullStage stage, IReadOnlyList<Pin> pins, string? cardTitle, string? cardBody, string prompt,
		Engine_UiTheme? theme)
	{
		EnsureParts();
		Visible = true;
		Engine_UiWorldMapPicture.FullLayout layout = stage.Layout;
		Measure(layout, theme);

		EnsureBackdropPicture();
		DrawBackdrop(layout.Canvas);
		DrawMap(layout.Map);
		Grow(pins, stage.Delta);
		_spritesUsed = 0;
		_medallionsUsed = 0;
		for (int i = 0; i < pins.Count; ++i)
		{
			DrawPin(pins[i], i);
		}

		DrawPanelText(layout, cardTitle, cardBody, theme);
		_promptRect = layout.Prompt;
		_promptInk = PromptInk;
		_promptSize = PointSize(PromptPoints, _scale);
		DrawPrompt(layout.Prompt, prompt, _promptInk, _promptSize, theme);
		HideSpritesFrom(_spritesUsed);
		HideMedallionsFrom(_medallionsUsed);
	}

	/// <summary>
	/// Rewords the prompt line in the place the last full frame gave it, for the frames the stop drop-down is open
	/// (the drive does not restate the whole map then, only the words: Choose and Back instead of Travel and Close).
	/// Does nothing while the map is not up.
	/// </summary>
	public void SetPrompt(string prompt, Engine_UiTheme? theme)
	{
		if (_prompt is null || !Visible || _promptSize == 0)
		{
			return;
		}

		DrawPrompt(_promptRect, prompt, _promptInk, _promptSize, theme);
	}

	/// <summary>
	/// States the preview the closed `WorldMap` row's page shows: the art at <paramref name="map"/> and
	/// <paramref name="text"/> centred in <paramref name="prompt"/>, and nothing else (no backdrop, pins or panel).
	/// </summary>
	public void FeedPreview(Rect2 map, Rect2 prompt, string text, Engine_UiTheme? theme)
	{
		EnsureParts();
		HideFull();
		Visible = true;
		DrawMap(map);
		HideSpritesFrom(0);
		HideMedallionsFrom(0);
		_promptSize = 0;
		DrawPrompt(prompt, text, new Color(0.22f, 0.14f, 0.08f, 1f), Math.Max(8, (int)MathF.Round(prompt.Size.Y * 0.55f)), theme);
	}

	/// <summary>Takes the whole picture down.</summary>
	public void TakeDown() => Visible = false;

	private void HideSpritesFrom(int first)
	{
		for (int i = first; i < _sprites.Count; ++i)
		{
			_sprites[i].Visible = false;
		}
	}

	private void HideMedallionsFrom(int first)
	{
		for (int i = first; i < _medallions.Count; ++i)
		{
			_medallions[i].Visible = false;
		}
	}

	/// <summary>Hides everything only the open map draws (the preview shows none of it).</summary>
	private void HideFull()
	{
		_backdrop?.Hide();
		_backdropArt?.Hide();
		_panelRule?.Hide();
		_panelTitle?.Node.Hide();
		_panelBody?.Node.Hide();
	}

	/// <summary>A flat quad laid over <paramref name="rect"/> (canvas units, y up) at depth <paramref name="z"/>.</summary>
	private static void Block(MeshInstance3D quad, Rect2 rect, float z)
	{
		Vector2 centre = rect.GetCenter();
		quad.Position = new Vector3(centre.X, centre.Y, z);
		quad.Scale = new Vector3(rect.Size.X, rect.Size.Y, 1f);
		quad.Visible = true;
	}

	/// <summary>
	/// The backdrop: the shipped picture over the whole canvas with the cover fit (it fills the canvas, the overflow
	/// is cropped by the screen's edge, its aspect kept) and darkened by <see cref="BackdropDim"/>, else the flat
	/// colour. The picture is looked for once; it is optional, and the flat colour stands under it either way so an
	/// image with transparent edges never shows the book through.
	/// </summary>
	private void DrawBackdrop(Rect2 canvas)
	{
		Block(_backdrop!, canvas, 0f);
		if (_backdropArt is null || _backdropTexture is null)
		{
			_backdropArt?.Hide();
			return;
		}

		Vector2 size = _backdropTexture.GetSize();
		Block(_backdropArt, Engine_UiWorldMapPicture.CoverRect(canvas, size), 0.05f);
	}

	/// <summary>Meshes a slot's text when the text, size, ink or box width changed (and measures it); shows the node.</summary>
	private static void SetText(
		TextSlot slot, string text, int size, Color ink, float box, bool wrap, Engine_UiTheme? theme)
	{
		if (theme is null || text.Length == 0)
		{
			slot.Node.Visible = false;
			return;
		}

		if (slot.Text != text || slot.Size != size || slot.Ink != ink || slot.Box != box)
		{
			slot.Text = text;
			slot.Size = size;
			slot.Ink = ink;
			slot.Box = box;
			slot.Node.SetMeta("text_size", size);
			slot.Node.SetMeta("text_colour", ink);
			slot.Node.SetMeta("text_wrap", wrap ? 1 : 0);
			slot.Node.SetMeta("text_box", new Vector2(box, 0f));
			theme.SetMeshText(slot.Node, text);
			(_, slot.Width, slot.Height) = theme.Measure(text, size, box, wrap ? 1 : 0);
		}

		slot.Node.Visible = true;
	}

	private void DrawPanelText(
		in Engine_UiWorldMapPicture.FullLayout layout, string? title, string? body, Engine_UiTheme? theme)
	{
		Rect2 panel = layout.Panel;
		float pad = PanelPad * _scale;
		if (string.IsNullOrEmpty(title) || theme is null)
		{
			_panelRule!.Visible = false;
			_panelTitle!.Node.Visible = false;
			_panelBody!.Node.Visible = false;
			return;
		}

		// A thin rule in the list's label colour over the title, as the pause menu's own ink, instead of a box.
		Block(_panelRule!, new Rect2(panel.Position.X, panel.End.Y - (1.5f * _scale), panel.Size.X, 1.5f * _scale), 1f);
		TextSlot titleText = _panelTitle!;
		TextSlot bodyText = _panelBody!;
		SetText(titleText, title, PointSize(PanelTitlePoints, _scale), PanelInk, 0f, false, theme);
		titleText.Node.Position = new Vector3(panel.Position.X + pad, panel.End.Y - pad, 3f);
		float box = Math.Max(1f, panel.Size.X - (2f * pad));
		float room = panel.Size.Y - pad - titleText.Height - (TitleGap * _scale) - pad;
		SetText(
			bodyText, body ?? string.Empty, FittedBodySize(body ?? string.Empty, box, room, theme), PanelInk, box, true, theme);
		bodyText.Node.Position = new Vector3(
			panel.Position.X + pad, panel.End.Y - pad - titleText.Height - (TitleGap * _scale), 3f);
	}

	/// <summary>
	/// The body's point size: the design size, stepped down by one until the wrapped text fits the panel's room, with a
	/// floor of 14 design points. Cached by the text, the size asked, the room and the box, so it is measured only on change.
	/// </summary>
	private int FittedBodySize(string body, float box, float room, Engine_UiTheme? theme)
	{
		int ask = PointSize(PanelBodyPoints, _scale);
		if (theme is null || body.Length == 0)
		{
			return ask;
		}

		if (_bodyFitText != body || _bodyFitAsk != ask || _bodyFitRoom != room || _bodyFitBox != box)
		{
			_bodyFitText = body;
			_bodyFitAsk = ask;
			_bodyFitRoom = room;
			_bodyFitBox = box;
			_bodyFitSize = Engine_UiWorldMapPicture.FitSize(
				ask, PointSize(14f, _scale), room, at => theme.Measure(body, at, box, 1).Height);
		}

		return _bodyFitSize;
	}

	/// <summary>
	/// The prompt line centred in <paramref name="area"/>. Its text may carry inline button icons (`&lt;a_img&gt;`),
	/// which the theme meshes as quads beside the glyphs and <see cref="Engine_UiTheme.Measure"/> counts in the
	/// line's width, so the centred line stays centred.
	/// </summary>
	private void DrawPrompt(Rect2 area, string text, Color ink, int size, Engine_UiTheme? theme)
	{
		SetText(_prompt!, text, size, ink, 0f, false, theme);
		if (_prompt!.Node.Visible)
		{
			Vector2 centre = area.GetCenter();
			_prompt.Node.Position = new Vector3(centre.X - (_prompt.Width * 0.5f), centre.Y + (_prompt.Height * 0.5f), 3f);
		}
	}

	private ShaderMaterial PanelMaterial(Color tint)
	{
		var material = new ShaderMaterial { Shader = MarkerShader.Value };
		material.SetShaderParameter(Param_tex, _white!);
		material.SetShaderParameter(Param_tint, tint);
		return material;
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

		if (_backdrop is null)
		{
			_backdrop = Quad("Backdrop", PanelMaterial(BackdropColour));
			_panelRule = Quad("PanelRule", PanelMaterial(PanelInk));
			_panelTitle = new TextSlot(TextNode("PanelTitle", PointSize(PanelTitlePoints, _scale), PanelInk));
			_panelBody = new TextSlot(TextNode("PanelBody", PointSize(PanelBodyPoints, _scale), PanelInk));
			_prompt = new TextSlot(TextNode("Prompt", PointSize(PromptPoints, _scale), PromptInk));
		}
	}

	/// <summary>
	/// Loads the optional backdrop picture the first time the full map is drawn (never for the preview, which has no
	/// backdrop, so the closed row's page does not hold a large texture in memory).
	/// </summary>
	private void EnsureBackdropPicture()
	{
		if (!_backdropTried)
		{
			_backdropTried = true;
			string path = Engine_UiWorldMapPicture.BackdropAsset;
			if (ResourceLoader.Exists(path) || Godot.FileAccess.FileExists(path))
			{
				_backdropTexture = LoadTexture(path);
			}

			if (_backdropTexture is not null)
			{
				var material = new ShaderMaterial { Shader = MarkerShader.Value };
				material.SetShaderParameter(Param_tex, _backdropTexture);
				material.SetShaderParameter(Param_tint, new Color(BackdropDim, BackdropDim, BackdropDim, 1f));
				_backdropArt = Quad("BackdropArt", material);
			}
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

	/// <summary>
	/// One medallion: its icon inside a drawn rim ring, the selected ring and the "you are here" ring, all in one
	/// shader quad (<see cref="MedallionShader"/>) whose bands stay sharp however far the medallion has grown. A
	/// region whose icon did not load draws the fallback seal (or the faded ring) as a picture, with the same
	/// shader quad carrying only the selected and "here" rings over it.
	/// </summary>
	private void DrawPin(in Pin pin, int order)
	{
		float grow = _grow[order];
		float radius = _radius[order];
		float z = 2f + (order * 0.02f) + Engine_UiWorldMapPicture.Lift(grow);

		IconArt? art = pin.Icon.Length != 0 ? IconFor(pin.Icon) : null;
		Texture2D? medallion = art is null ? null : pin.Visited ? art.Normal : art.Faded;
		Color rimInk = Engine_UiWorldMapGlyphs.InkColour;
		float half = QuadHalfRadii;
		if (medallion is null)
		{
			Glyph(
				pin.Visited ? Engine_UiWorldMapGlyphs.Glyph.Seal : Engine_UiWorldMapGlyphs.Glyph.Faded, pin.At,
				radius / (pin.Visited ? 17f : 14f), z);
			if (!pin.Selected && !pin.Here)
			{
				DrawBadges(pin, radius, z);
				return;
			}
		}

		var look = new Look(
			medallion, pin.Visited ? Colors.White : FadedTint, new Color(0f, 0f, 0f, 0f),
			RimInnerRadii / half, 1f / half, medallion is null ? 0f : (RimOuterRadii - RimInnerRadii) / half,
			pin.Visited ? rimInk : new Color(rimInk.R, rimInk.G, rimInk.B, 0.7f), pin.Selected, pin.Here);
		Medallion(look, pin.At, radius * half, z + 0.01f);
		DrawBadges(pin, radius, z);
	}

	/// <summary>Small round badges at the medallion's top-right, a step apart along the rim.</summary>
	private void DrawBadges(in Pin pin, float radius, float z)
	{
		int slot = 0;
		foreach ((Badge badge, Engine_UiWorldMapGlyphs.Glyph glyph) in BadgeArt)
		{
			if ((pin.Badges & badge) == 0)
			{
				continue;
			}

			Vector2 at = pin.At + (new Vector2(0.72f, 0.72f) * radius) + new Vector2(slot * radius * 0.72f, 0f);
			float half = radius * BadgeQuadRadii;
			if (BadgePicture(badge) is { } picture)
			{
				// The player's own badge art, when shipped: drawn as it is, mipmapped like the other icons.
				Sprite(picture, Colors.White, at, 2f * half, z + 0.02f);
			}
			else
			{
				// A crisp disc, its rim, and the mark (a small picture) over it, in the medallion shader.
				float disc = 9f / 12f;
				var look = new Look(
					MarkTexture(glyph), Colors.White, Engine_UiWorldMapGlyphs.BadgeDiscColour(glyph),
					0.70f, 1f, disc - 0.70f + 0.05f, Engine_UiWorldMapGlyphs.InkColour, false, false);
				Medallion(look, at, half, z + 0.02f);
			}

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

	/// <summary>The file a badge's optional art is shipped in, by its name: `badges/quest.png`.</summary>
	public static string BadgeFile(Badge badge) => Engine_UiWorldMapPicture.BadgeFolder + badge switch
	{
		Badge.Quest => "quest",
		Badge.Repair => "repair",
		Badge.Family => "family",
		_ => "key",
	} + ".png";

	private static readonly Dictionary<Badge, Texture2D?> SharedBadgeArt = new();

	/// <summary>A badge's own art when the player shipped it (looked for once), else null.</summary>
	private static Texture2D? BadgePicture(Badge badge)
	{
		if (!SharedBadgeArt.TryGetValue(badge, out Texture2D? art))
		{
			string path = BadgeFile(badge);
			art = ResourceLoader.Exists(path) || Godot.FileAccess.FileExists(path) ? LoadTexture(path) : null;
			SharedBadgeArt[badge] = art;
		}

		return art;
	}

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

	private static readonly StringName P_use_tex = "use_tex";
	private static readonly StringName P_disc = "disc_colour";
	private static readonly StringName P_inner = "inner";
	private static readonly StringName P_extent = "tex_extent";
	private static readonly StringName P_rim_width = "ring_width";
	private static readonly StringName P_rim = "ring_colour";
	private static readonly StringName P_sel_radius = "outer_ring_radius";
	private static readonly StringName P_sel_width = "outer_ring_width";
	private static readonly StringName P_sel_colour = "outer_ring_colour";
	private static readonly StringName P_core_radius = "core_ring_radius";
	private static readonly StringName P_core_width = "core_ring_width";
	private static readonly StringName P_core_colour = "core_ring_colour";
	private static readonly StringName P_here_radius = "here_ring_radius";
	private static readonly StringName P_here_width = "here_ring_width";
	private static readonly StringName P_here_colour = "here_ring_colour";

	/// <summary>
	/// A square quad of the medallion shader, <paramref name="half"/> page units from its centre to the middle of an
	/// edge. The ring radii and widths are fractions of that half-size, fixed for every size (a growing medallion
	/// only scales the quad), so a slot's parameters are rewritten only when its <paramref name="look"/> changes.
	/// </summary>
	private void Medallion(in Look look, Vector2 at, float half, float z)
	{
		while (_medallions.Count <= _medallionsUsed)
		{
			var material = new ShaderMaterial { Shader = MedallionShader.Value };
			_medallions.Add(Quad($"Medallion{_medallions.Count}", material));
			_medallionMaterials.Add(material);
			_medallionLooks.Add(null);
		}

		MeshInstance3D quad = _medallions[_medallionsUsed];
		quad.Position = new Vector3(at.X, at.Y, z);
		quad.Scale = new Vector3(2f * half, 2f * half, 1f);
		quad.Visible = true;
		if (_medallionLooks[_medallionsUsed] != look)
		{
			_medallionLooks[_medallionsUsed] = look;
			ShaderMaterial material = _medallionMaterials[_medallionsUsed];
			material.SetShaderParameter(Param_tex, look.Picture ?? _white!);
			material.SetShaderParameter(Param_tint, look.Tint);
			material.SetShaderParameter(P_use_tex, look.Picture is not null);
			material.SetShaderParameter(P_disc, look.Disc);
			material.SetShaderParameter(P_inner, look.Inner);
			material.SetShaderParameter(P_extent, look.TexExtent);
			material.SetShaderParameter(P_rim_width, look.RimWidth);
			material.SetShaderParameter(P_rim, look.Rim);

			// The selected ring and its cream core, and the gold "here" ring: where the old glyphs stood, in radii of
			// the medallion (1.10 and 0.975, 1.24) over the quad's half-size.
			float unit = 1f / QuadHalfRadii;
			Color ink = Engine_UiWorldMapGlyphs.InkColour;
			material.SetShaderParameter(P_sel_radius, look.Selected ? 1.10f * unit : 0f);
			material.SetShaderParameter(P_sel_width, look.Selected ? 0.15f * unit : 0f);
			material.SetShaderParameter(P_sel_colour, ink);
			material.SetShaderParameter(P_core_radius, look.Selected ? 0.975f * unit : 0f);
			material.SetShaderParameter(P_core_width, look.Selected ? 0.08f * unit : 0f);
			material.SetShaderParameter(P_core_colour, Engine_UiWorldMapGlyphs.CreamColour);
			material.SetShaderParameter(P_here_radius, look.Here ? 1.24f * unit : 0f);
			material.SetShaderParameter(P_here_width, look.Here ? 0.138f * unit : 0f);
			material.SetShaderParameter(P_here_colour, Engine_UiWorldMapGlyphs.GoldColour);
		}

		++_medallionsUsed;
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

	/// <summary>A badge's mark (cream on clear) as a mipmapped texture, so it stays smooth when the map is large.</summary>
	private ImageTexture MarkTexture(Engine_UiWorldMapGlyphs.Glyph glyph)
	{
		if (!_marks.TryGetValue(glyph, out ImageTexture? texture))
		{
			var image = Image.CreateFromData(
				Engine_UiWorldMapGlyphs.MarkSize, Engine_UiWorldMapGlyphs.MarkSize, false, Image.Format.Rgba8,
				Engine_UiWorldMapGlyphs.RenderMark(glyph));
			image.GenerateMipmaps();
			texture = Refii.Textures.Engine_TextureUpload.CreateFromImageSafe(image);
			_marks[glyph] = texture;
		}

		return texture;
	}
}
