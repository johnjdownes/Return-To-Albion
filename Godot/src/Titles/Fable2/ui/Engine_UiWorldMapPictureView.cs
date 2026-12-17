using System;
using System.Collections.Generic;
using Godot;

namespace Refii.Titles.Fable2;

using Refii.Ui;

/// <summary>
/// The picture map's nodes. It stands on the UI's menu layer in CANVAS units (y up, origin at the centre) and
/// draws two things, whichever it is fed: the open map (<see cref="FeedFull"/>: an opaque backdrop over the whole
/// canvas, the map art with a medallion per on-map region, the list of places down the left with the info panel
/// under it, and the prompt line under the map) or the preview of the closed `WorldMap` row's page
/// (<see cref="FeedPreview"/>: the art and a prompt line, nothing else). It draws what it is fed and decides
/// nothing; the drive (`GameUi.WorldMapPicture`) lays out, hit-tests and words. Sprites use the minimap markers'
/// shader (`ui_world_marker.gdshader`, unlit, blended, on the UI's layer); the text is the host theme's own text
/// mesh, so it is the game's font.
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

	/// <summary>
	/// One row of the list: the place's name, whether its region is visited (a place not yet visited is dimmed),
	/// whether the hero is there, its badges, and whether a thin rule is drawn above it (the first of the places
	/// that are listed only, which the map does not show).
	/// </summary>
	public readonly record struct Row(string Name, bool Visited, bool Here, Badge Badges, bool RuleAbove);

	/// <summary>The backdrop that hides the book and its list while the map is open.</summary>
	public static readonly Color BackdropColour = new(0.09f, 0.07f, 0.05f, 1f);

	/// <summary>The prompt line's ink on the backdrop.</summary>
	public static readonly Color PromptInk = new(0.93f, 0.87f, 0.72f, 1f);

	/// <summary>The design sizes of the text (times the layout's scale, as a rounded point size).</summary>
	private const float RowPoints = 22f;

	private const float PanelTitlePoints = 24f;

	private const float PanelBodyPoints = 19f;

	private const float PromptPoints = 20f;

	/// <summary>The padding inside the list's rows and the panel, and the row's own up-and-down padding, in design units.</summary>
	private const float PanelPad = 12f;

	private const float RowSidePad = 8f;

	private const float RowVerticalPad = 6f;

	private static readonly StringName Param_tint = "tint";
	private static readonly StringName Param_tex = "tex";

	// A static initialiser that loads a resource crashes a test host that merely touches the type, so the
	// shader is loaded on first use.
	private static readonly Lazy<Shader> MarkerShader =
		new(() => GD.Load<Shader>("res://src/Engine/ui/ui_world_marker.gdshader"));

	private static readonly Color CardColour = new(0.93f, 0.87f, 0.72f, 0.97f);

	private static readonly Color CardInk = new(0.22f, 0.14f, 0.08f, 1f);

	private static readonly Color FadedInk = new(0.22f, 0.14f, 0.08f, 0.55f);

	private static readonly Color TrackInk = new(0.22f, 0.14f, 0.08f, 0.22f);

	/// <summary>The faded medallion's tint: the washed-out icon, a little translucent.</summary>
	private static readonly Color FadedTint = new(1f, 1f, 1f, 0.85f);

	private static readonly Color HighlightTint = new(0.80f, 0.62f, 0.35f, 0.60f);

	/// <summary>How far an unvisited medallion's colour is drawn out.</summary>
	private const float FadedAmount = 0.85f;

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

		/// <summary>The unfitted text, size and width a one-line slot last cut <see cref="Text"/> from.</summary>
		public string Source { get; set; } = string.Empty;

		/// <summary>What <see cref="Source"/> was cut to at <see cref="FitWidth"/>.</summary>
		public string Fitted { get; set; } = string.Empty;

		public int FitSize { get; set; }

		public float FitWidth { get; set; } = -1f;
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

	// The open map's own parts.
	private MeshInstance3D? _backdrop;

	private MeshInstance3D? _listBack;

	private MeshInstance3D? _panelBack;

	private MeshInstance3D? _bar;

	private MeshInstance3D? _rule;

	private MeshInstance3D? _track;

	private MeshInstance3D? _thumb;

	private TextSlot? _panelTitle;

	private TextSlot? _panelBody;

	private TextSlot? _prompt;

	/// <summary>Where the prompt line stood in the last open-map frame, for the chooser's frames (which restate only the prompt's words).</summary>
	private Rect2 _promptRect;

	private readonly List<TextSlot> _rowTexts = new();

	// What the last layout and theme gave: the scale, the list's row height and how many rows it holds, the panel's width.
	private float _scale = 1f;

	private float _panelWidth;

	private float _rowLine;

	private int _rowLineSize = -1;

	private float _rowHeight;

	private int _visibleRows = 1;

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

	/// <summary>The radius medallion <paramref name="index"/> is drawn at now, or its stated radius before it has been drawn.</summary>
	public float DrawnRadius(int index, float stated) =>
		index >= 0 && index < _radius.Length && _radius[index] > 0f ? _radius[index] : stated;

	/// <summary>The list's row height as of the last layout given to <see cref="Measure"/> (canvas units).</summary>
	public float RowHeight => _rowHeight;

	/// <summary>How many whole rows the list holds as of the last layout given to <see cref="Measure"/>.</summary>
	public int VisibleRows => _visibleRows;

	private static int PointSize(float design, float scale) => Math.Max(1, (int)MathF.Round(design * scale));

	/// <summary>
	/// Takes a layout's measures: its scale, the list's row height (the theme's line for the row text plus the
	/// padding above and below) and how many whole rows that makes of the list's height, and the panel's width.
	/// Called by <see cref="FeedFull"/>, and by the drive before it hit-tests so both use the same numbers.
	/// </summary>
	public void Measure(in Engine_UiWorldMapPicture.FullLayout layout, Engine_UiTheme? theme)
	{
		_scale = layout.Scale;
		_panelWidth = layout.Panel.Size.X;
		int size = PointSize(RowPoints, _scale);
		if (_rowLineSize != size || _rowLine <= 0f)
		{
			float line = theme is null ? 0f : theme.Measure("Mg", size, 0f, 0).Height;
			_rowLine = line > 0f ? line : size * 1.25f;
			_rowLineSize = theme is null ? -1 : size;
		}

		_rowHeight = _rowLine + (2f * RowVerticalPad * _scale);
		_visibleRows = Math.Max(1, (int)MathF.Floor(layout.List.Size.Y / _rowHeight));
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
			height += RowVerticalPad * _scale;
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
	/// States the open map this frame: the layout, the medallions (the on-map places), the list's rows from
	/// <paramref name="top"/> with the row at <paramref name="selected"/> lit, the panel's title and body (null
	/// title hides them), and the prompt line. Allocates nothing once the pools have grown.
	/// </summary>
	public void FeedFull(
		in FullStage stage, IReadOnlyList<Pin> pins, IReadOnlyList<Row> rows, int selected, int top,
		string? cardTitle, string? cardBody, string prompt, Engine_UiTheme? theme)
	{
		EnsureParts();
		HideChooser();
		Visible = true;
		Engine_UiWorldMapPicture.FullLayout layout = stage.Layout;
		Measure(layout, theme);

		Block(_backdrop!, layout.Canvas, 0f);
		DrawMap(layout.Map);
		Grow(pins, stage.Delta);
		_spritesUsed = 0;
		for (int i = 0; i < pins.Count; ++i)
		{
			DrawPin(pins[i], i);
		}

		Block(_listBack!, layout.List, 1f);
		Block(_panelBack!, layout.Panel, 1f);
		DrawRows(layout, rows, selected, top, theme);
		DrawPanelText(layout, cardTitle, cardBody, theme);
		_promptRect = layout.Prompt;
		DrawPrompt(layout.Prompt, prompt, PromptInk, PointSize(PromptPoints, _scale), theme);
		HideSpritesFrom(_spritesUsed);
	}

	/// <summary>
	/// States the preview the closed `WorldMap` row's page shows: the art at <paramref name="map"/> and
	/// <paramref name="text"/> centred in <paramref name="prompt"/>, and nothing else (no backdrop, pins or list).
	/// </summary>
	public void FeedPreview(Rect2 map, Rect2 prompt, string text, Engine_UiTheme? theme)
	{
		EnsureParts();
		HideChooser();
		HideFull();
		Visible = true;
		DrawMap(map);
		HideSpritesFrom(0);
		DrawPrompt(prompt, text, CardInk, Math.Max(8, (int)MathF.Round(prompt.Size.Y * 0.55f)), theme);
	}

	/// <summary>Takes the whole picture down.</summary>
	public void TakeDown()
	{
		HideChooser();
		Visible = false;
	}

	private void HideSpritesFrom(int first)
	{
		for (int i = first; i < _sprites.Count; ++i)
		{
			_sprites[i].Visible = false;
		}
	}

	/// <summary>Hides everything only the open map draws (the preview shows none of it).</summary>
	private void HideFull()
	{
		_backdrop?.Hide();
		_listBack?.Hide();
		_panelBack?.Hide();
		_bar?.Hide();
		_rule?.Hide();
		_track?.Hide();
		_thumb?.Hide();
		_panelTitle?.Node.Hide();
		_panelBody?.Node.Hide();
		foreach (TextSlot text in _rowTexts)
		{
			text.Node.Hide();
		}
	}

	/// <summary>A flat quad laid over <paramref name="rect"/> (canvas units, y up) at depth <paramref name="z"/>.</summary>
	private static void Block(MeshInstance3D quad, Rect2 rect, float z)
	{
		Vector2 centre = rect.GetCenter();
		quad.Position = new Vector3(centre.X, centre.Y, z);
		quad.Scale = new Vector3(rect.Size.X, rect.Size.Y, 1f);
		quad.Visible = true;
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

	private void DrawRows(
		in Engine_UiWorldMapPicture.FullLayout layout, IReadOnlyList<Row> rows, int selected, int top,
		Engine_UiTheme? theme)
	{
		Rect2 list = layout.List;
		float scale = _scale;
		int size = PointSize(RowPoints, scale);
		float side = RowSidePad * scale;
		float mark = _rowLine * 0.85f;
		int shown = 0;
		bool lit = false;
		bool ruled = false;
		for (int r = 0; r < _visibleRows && top + r < rows.Count; ++r)
		{
			int index = top + r;
			Row row = rows[index];
			float rowTop = list.End.Y - (r * _rowHeight);
			float centre = rowTop - (_rowHeight * 0.5f);
			if (index == selected)
			{
				lit = true;
				Block(_bar!, new Rect2(list.Position.X, rowTop - _rowHeight, list.Size.X, _rowHeight), 1.5f);
			}

			if (row.RuleAbove && r > 0 && !ruled)
			{
				ruled = true;
				Block(_rule!, new Rect2(list.Position.X + side, rowTop - (0.75f * scale), list.Size.X - (2f * side), 1.5f * scale), 1.6f);
			}

			while (_rowTexts.Count <= shown)
			{
				_rowTexts.Add(new TextSlot(TextNode($"Row{_rowTexts.Count}", size, CardInk)));
			}

			int badges = 0;
			foreach ((Badge badge, _) in BadgeArt)
			{
				if ((row.Badges & badge) != 0)
				{
					++badges;
				}
			}

			float nameX = list.Position.X + side + mark + side;
			float nameRight = list.End.X - side - (8f * scale) - (badges * mark * 1.15f) - (6f * scale);
			TextSlot text = _rowTexts[shown++];
			SetText(text, CutToWidth(text, row.Name, size, Mathf.Max(1f, nameRight - nameX), theme), size, row.Visited ? CardInk : FadedInk, 0f, false, theme);
			text.Node.Position = new Vector3(nameX, rowTop - ((_rowHeight - _rowLine) * 0.5f), 3f);

			if (row.Here)
			{
				Glyph(
					Engine_UiWorldMapGlyphs.Glyph.Here, new Vector2(list.Position.X + side + (mark * 0.5f), centre),
					mark / (2f * Engine_UiWorldMapGlyphs.ExtentOf(Engine_UiWorldMapGlyphs.Glyph.Here)), 3f);
			}

			float x = list.End.X - side - (8f * scale) - (mark * 0.5f);
			foreach ((Badge badge, Engine_UiWorldMapGlyphs.Glyph glyph) in BadgeArt)
			{
				if ((row.Badges & badge) == 0)
				{
					continue;
				}

				Glyph(glyph, new Vector2(x, centre), mark / (2f * Engine_UiWorldMapGlyphs.ExtentOf(glyph)), 3f);
				x -= mark * 1.15f;
			}
		}

		for (int i = shown; i < _rowTexts.Count; ++i)
		{
			_rowTexts[i].Node.Visible = false;
		}

		_bar!.Visible = lit;
		_rule!.Visible = ruled;
		DrawScrollBar(list, rows.Count, top, scale);
	}

	/// <summary>
	/// <paramref name="name"/> cut to <paramref name="width"/> with the project's width truncation (an ellipsis, never
	/// inside a colour tag), remembered per slot so it is measured only when the name, size or width changes.
	/// </summary>
	private static string CutToWidth(TextSlot slot, string name, int size, float width, Engine_UiTheme? theme)
	{
		if (theme is null || name.Length == 0)
		{
			return name;
		}

		if (slot.Source != name || slot.FitSize != size || slot.FitWidth != width)
		{
			slot.Source = name;
			slot.FitSize = size;
			slot.FitWidth = width;
			(_, float glyphs, float line) = theme.Measure("Mg", size, 0f, 0);
			slot.Fitted = Engine_UiTextTruncate.Apply(
				name, (int)width, t => (int)theme.Measure(t, size, 0f, 0).Width, Mathf.Max(1, (int)(glyphs * 0.5f)),
				(int)line, null);
		}

		return slot.Fitted;
	}

	private void DrawScrollBar(Rect2 list, int count, int top, float scale)
	{
		if (count <= _visibleRows)
		{
			_track!.Visible = false;
			_thumb!.Visible = false;
			return;
		}

		float height = _visibleRows * _rowHeight;
		float width = 2f * scale;
		var track = new Rect2(list.End.X - (4f * scale), list.End.Y - height, width, height);
		float thumbHeight = Mathf.Max(12f * scale, height * _visibleRows / count);
		float travel = height - thumbHeight;
		float along = travel * top / Math.Max(1, count - _visibleRows);
		Block(_track!, track, 1.7f);
		Block(_thumb!, new Rect2(track.Position.X, track.End.Y - along - thumbHeight, width, thumbHeight), 1.75f);
	}

	private void DrawPanelText(
		in Engine_UiWorldMapPicture.FullLayout layout, string? title, string? body, Engine_UiTheme? theme)
	{
		Rect2 panel = layout.Panel;
		float pad = PanelPad * _scale;
		if (string.IsNullOrEmpty(title) || theme is null)
		{
			_panelTitle!.Node.Visible = false;
			_panelBody!.Node.Visible = false;
			return;
		}

		TextSlot titleText = _panelTitle!;
		TextSlot bodyText = _panelBody!;
		SetText(titleText, title, PointSize(PanelTitlePoints, _scale), CardInk, 0f, false, theme);
		titleText.Node.Position = new Vector3(panel.Position.X + pad, panel.End.Y - pad, 3f);
		float box = Math.Max(1f, panel.Size.X - (2f * pad));
		float room = panel.Size.Y - pad - titleText.Height - (RowVerticalPad * _scale) - pad;
		SetText(
			bodyText, body ?? string.Empty, FittedBodySize(body ?? string.Empty, box, room, theme), CardInk, box, true, theme);
		bodyText.Node.Position = new Vector3(
			panel.Position.X + pad, panel.End.Y - pad - titleText.Height - (RowVerticalPad * _scale), 3f);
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

	private void DrawPrompt(Rect2 area, string text, Color ink, int size, Engine_UiTheme? theme)
	{
		SetText(_prompt!, text, size, ink, 0f, false, theme);
		if (_prompt!.Node.Visible)
		{
			Vector2 centre = area.GetCenter();
			_prompt.Node.Position = new Vector3(centre.X - (_prompt.Width * 0.5f), centre.Y + (_prompt.Height * 0.5f), 3f);
		}
	}

	// ---------------------------------------------------------------------------------------
	// THE STOP CHOOSER, in the info panel
	// ---------------------------------------------------------------------------------------

	private const float ChooserRowPad = 5f;

	private MeshInstance3D? _chooserLight;

	private MeshInstance3D? _chooserTitle;

	private readonly List<MeshInstance3D> _chooserTexts = new();

	/// <summary>The rows' rectangles in the view's units (y up), valid for the first <see cref="_chooserRows"/>.</summary>
	private readonly Rect2[] _chooserRects = new Rect2[Engine_UiMenuBox.MaxOptions + 1];

	private int _chooserRows;

	private bool _chooserShown;

	private int _chooserVersion = -1;

	private string _chooserBackWord = string.Empty;

	private int _chooserSize = -1;

	private float _chooserTitleHeight;

	private float _chooserRowHeight;

	/// <summary>The row of the stop chooser (0..options, the last being Back) at a point in the view's units, or -1 when none stands.</summary>
	public int ChooserRowAt(Vector2 local) =>
		_chooserShown ? Engine_UiWorldMapPicture.ChooserRowAt(_chooserRects, _chooserRows, local) : -1;

	/// <summary>
	/// Draws the stop chooser the guest's box states (<see cref="Engine_UiMenuChooser"/>) in the info panel
	/// <paramref name="panel"/>: the title at its top, a row per stop and a last row of Back
	/// (<paramref name="back"/>), the row under the cursor lit. The panel's own card text gives way to it. Words
	/// are measured only when the statement's version (or the text size) changes. When <paramref name="prompt"/> is
	/// given it replaces the prompt line's words (Choose, Back) while the stops are up.
	/// </summary>
	public void FeedChooser(
		Engine_UiMenuChooser.Snapshot chooser, string back, Rect2 panel, Engine_UiTheme? theme, string? prompt = null)
	{
		EnsureParts();

		// The chooser stands on the map, never in its place: a picture that is taken down is not put back up to carry it.
		if (theme is null || !Visible)
		{
			HideChooser();
			return;
		}

		_panelTitle?.Node.Hide();
		_panelBody?.Node.Hide();
		if (prompt is not null && _prompt is not null)
		{
			DrawPrompt(_promptRect, prompt, PromptInk, PointSize(PromptPoints, _scale), theme);
		}

		if (_chooserLight is null)
		{
			_chooserLight = Quad("ChooserLight", PanelMaterial(HighlightTint));
			_chooserTitle = TextNode("ChooserTitle", PointSize(PanelBodyPoints, _scale), CardInk);
		}

		int rows = chooser.Rows;
		int size = PointSize(PanelBodyPoints, _scale);
		if (chooser.Version != _chooserVersion || back != _chooserBackWord || size != _chooserSize)
		{
			MeasureChooser(chooser, back, rows, size, theme);
		}

		float pad = PanelPad * _scale;
		float rowHeight = _chooserRowHeight;
		float room = panel.Size.Y - (2f * pad) - _chooserTitleHeight;
		if (rows * rowHeight > room && rows > 0)
		{
			rowHeight = Mathf.Max(1f, room / rows);
		}

		Engine_UiWorldMapPicture.ChooserRows(panel, pad, _chooserTitleHeight, rowHeight, rows, _chooserRects);
		_chooserRows = rows;
		_chooserShown = true;
		Rect2 lit = _chooserRects[Math.Clamp(chooser.Selected, 0, rows - 1)];
		Vector2 litCentre = lit.GetCenter();
		_chooserLight!.Position = new Vector3(litCentre.X, litCentre.Y, 1.5f);
		_chooserLight.Scale = new Vector3(lit.Size.X, lit.Size.Y, 1f);
		_chooserLight.Visible = true;
		float rowPad = ChooserRowPad * _scale;
		_chooserTitle!.Visible = _chooserTitleHeight > 0f;
		_chooserTitle.Position = new Vector3(panel.Position.X + pad + rowPad, panel.End.Y - pad, 3f);
		for (int i = 0; i < _chooserTexts.Count; ++i)
		{
			bool used = i < rows;
			_chooserTexts[i].Visible = used;
			if (used)
			{
				_chooserTexts[i].Position = new Vector3(
					_chooserRects[i].Position.X + rowPad, _chooserRects[i].End.Y - rowPad, 3f);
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

	/// <summary>Words every row and the title and sizes the rows to them.</summary>
	private void MeasureChooser(Engine_UiMenuChooser.Snapshot chooser, string back, int rows, int size, Engine_UiTheme theme)
	{
		_chooserVersion = chooser.Version;
		_chooserBackWord = back;
		_chooserSize = size;
		float height = 0f;
		float rowPad = ChooserRowPad * _scale;
		while (_chooserTexts.Count < rows)
		{
			_chooserTexts.Add(TextNode($"ChooserRow{_chooserTexts.Count}", size, CardInk));
		}

		for (int i = 0; i < rows; ++i)
		{
			string text = i < chooser.Count ? chooser.Labels[i] ?? string.Empty : back;
			(_, _, float h) = theme.Measure(text, size, 0f, 0);
			height = Mathf.Max(height, h);
			MeshInstance3D label = _chooserTexts[i];
			label.SetMeta("text_size", size);
			label.SetMeta("text_colour", chooser.IsEnabled(i) ? CardInk : FadedInk);
			theme.SetMeshText(label, text);
		}

		_chooserTitleHeight = 0f;
		if (!string.IsNullOrEmpty(chooser.Title))
		{
			(_, _, float h) = theme.Measure(chooser.Title, size, 0f, 0);
			_chooserTitleHeight = h + rowPad;
			_chooserTitle!.SetMeta("text_size", size);
			theme.SetMeshText(_chooserTitle, chooser.Title);
		}

		_chooserRowHeight = height + (2f * rowPad);
	}

	/// <summary>Takes the chooser down (its nodes stay, hidden).</summary>
	private void HideChooser()
	{
		if (!_chooserShown)
		{
			return;
		}

		_chooserShown = false;
		_chooserRows = 0;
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

		if (_backdrop is null)
		{
			_backdrop = Quad("Backdrop", PanelMaterial(BackdropColour));
			_listBack = Quad("ListBack", PanelMaterial(CardColour));
			_panelBack = Quad("PanelBack", PanelMaterial(CardColour));
			_bar = Quad("RowBar", PanelMaterial(HighlightTint));
			_rule = Quad("GroupRule", PanelMaterial(FadedInk));
			_track = Quad("ScrollTrack", PanelMaterial(TrackInk));
			_thumb = Quad("ScrollThumb", PanelMaterial(FadedInk));
			_panelTitle = new TextSlot(TextNode("PanelTitle", PointSize(PanelTitlePoints, _scale), CardInk));
			_panelBody = new TextSlot(TextNode("PanelBody", PointSize(PanelBodyPoints, _scale), CardInk));
			_prompt = new TextSlot(TextNode("Prompt", PointSize(PromptPoints, _scale), PromptInk));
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
}
