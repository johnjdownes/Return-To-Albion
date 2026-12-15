using System.Collections.Generic;
using Godot;

namespace Refii.Titles.Fable2;

using Refii.Ui;

/// <summary>
/// The picture map's nodes: the map art, a marker per region, the badges beside the markers and the hover
/// card, standing as a child of the live `Page2.Contents` so the book's own slide and fold carry them. It
/// draws what it is fed and decides nothing; the drive (`GameUi.WorldMapPicture`) places, hit-tests and
/// words. Markers use the minimap markers' shader (`ui_world_marker.gdshader`, unlit, blended, on the UI's
/// layer); the card's text is the host theme's own text mesh, so it is the game's font.
/// </summary>
public sealed partial class Engine_UiWorldMapPictureView : Node3D
{
	/// <summary>What a marker is badged with.</summary>
	[System.Flags]
	public enum Badge
	{
		None = 0,
		Quest = 1,
		Repair = 2,
		Family = 4,
		Key = 8,
	}

	/// <summary>One marker to draw: its place in page units, whether its region is visited, where the hero is, which one is picked, its badges.</summary>
	public readonly record struct Pin(Vector2 At, bool Visited, bool Here, bool Selected, Badge Badges);

	/// <summary>The marker seal's radius in page units (the design's 17 across the seal).</summary>
	public const float SealRadius = 10f;

	/// <summary>Page units per design unit of marker art.</summary>
	public const float MarkerScale = SealRadius / 17f;

	/// <summary>How near a pointer must be to a marker's centre to pick it, in page units.</summary>
	public const float HitRadius = 13f;

	/// <summary>The card's padding and its distance from its marker, in page units.</summary>
	public const float CardPad = 6f;

	public const float CardGap = 14f;

	/// <summary>The card's text size (a point size the theme picks its font for) and the card's widest line, in page units.</summary>
	private const int CardPointSize = 18;

	private static readonly StringName Param_tint = "tint";
	private static readonly StringName Param_tex = "tex";

	private static readonly Shader MarkerShader =
		GD.Load<Shader>("res://src/Engine/ui/ui_world_marker.gdshader");

	private static readonly Color CardColour = new(0.93f, 0.87f, 0.72f, 0.97f);

	private static readonly Color CardInk = new(0.22f, 0.14f, 0.08f, 1f);

	/// <summary>The map art, or null when it could not be loaded.</summary>
	private Texture2D? _mapArt;

	private bool _mapTried;

	private ImageTexture? _white;

	private readonly Dictionary<Engine_UiWorldMapGlyphs.Glyph, ImageTexture> _glyphs = new();

	private MeshInstance3D? _map;

	private ShaderMaterial? _mapMaterial;

	private readonly List<MeshInstance3D> _sprites = new();

	private readonly List<ShaderMaterial> _spriteMaterials = new();

	private int _spritesUsed;

	private MeshInstance3D? _cardBack;

	private ShaderMaterial? _cardBackMaterial;

	private MeshInstance3D? _cardLabel;

	private string _cardShown = string.Empty;

	private Vector2 _cardSize;

	/// <summary>Whether the map art stands (it is the page's floor; without it markers still draw on the paper).</summary>
	public bool HasArt => _mapArt is not null;

	/// <summary>
	/// States this frame: the map's rectangle in the contents' units (y up, position its bottom-left), the
	/// markers, and the card — its text and the marker it hangs from; null text hides it.
	/// </summary>
	public void Feed(Rect2 rect, IReadOnlyList<Pin> pins, string? cardText, Vector2 cardMarker, Engine_UiTheme? theme)
	{
		EnsureParts();
		Visible = true;
		DrawMap(rect);
		_spritesUsed = 0;
		for (int i = 0; i < pins.Count; ++i)
		{
			DrawPin(pins[i], i);
		}

		for (int i = _spritesUsed; i < _sprites.Count; ++i)
		{
			_sprites[i].Visible = false;
		}

		DrawCard(rect, cardText, cardMarker, theme);
	}

	/// <summary>Takes the whole picture down.</summary>
	public void TakeDown()
	{
		Visible = false;
	}

	private void EnsureParts()
	{
		if (_white is null)
		{
			var image = Image.CreateEmpty(1, 1, false, Image.Format.Rgba8);
			image.SetPixel(0, 0, Colors.White);
			_white = ImageTexture.CreateFromImage(image);
		}

		if (!_mapTried)
		{
			_mapTried = true;
			_mapArt = LoadArt();
		}

		if (_map is null)
		{
			_mapMaterial = new ShaderMaterial { Shader = MarkerShader };
			_map = Quad("Map", _mapMaterial);
			if (_mapArt is not null)
			{
				_mapMaterial.SetShaderParameter(Param_tex, _mapArt);
			}

			_mapMaterial.SetShaderParameter(Param_tint, Colors.White);
		}

		if (_cardBack is null)
		{
			_cardBackMaterial = new ShaderMaterial { Shader = MarkerShader };
			_cardBackMaterial.SetShaderParameter(Param_tex, _white);
			_cardBackMaterial.SetShaderParameter(Param_tint, CardColour);
			_cardBack = Quad("CardBack", _cardBackMaterial);
			_cardLabel = new MeshInstance3D
			{
				Name = "CardText",
				Visible = false,
				CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			};
			_cardLabel.SetMeta("text_size", CardPointSize);
			_cardLabel.SetMeta("text_halign", 0);
			_cardLabel.SetMeta("text_valign", 0);
			_cardLabel.SetMeta("text_wrap", 0);
			_cardLabel.SetMeta("text_box", Vector2.Zero);
			_cardLabel.SetMeta("text_colour", CardInk);
			AddChild(_cardLabel);
		}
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

	/// <summary>
	/// The art: the imported texture when the project has imported it, else the file's own bytes (a build whose
	/// import has not run). Null with a warning when neither stands — the markers then draw on the paper.
	/// </summary>
	private static Texture2D? LoadArt()
	{
		if (ResourceLoader.Exists(Engine_UiWorldMapPicture.MapAsset) &&
			ResourceLoader.Load<Texture2D>(Engine_UiWorldMapPicture.MapAsset) is { } imported)
		{
			return imported;
		}

		if (Godot.FileAccess.FileExists(Engine_UiWorldMapPicture.MapAsset))
		{
			var image = new Image();
			if (image.LoadJpgFromBuffer(Godot.FileAccess.GetFileAsBytes(Engine_UiWorldMapPicture.MapAsset)) == Error.Ok)
			{
				image.GenerateMipmaps();
				return ImageTexture.CreateFromImage(image);
			}
		}

		GD.PushWarning($"[worldmap-picture] the map art {Engine_UiWorldMapPicture.MapAsset} did not load — markers only");
		return null;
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

	private void DrawPin(in Pin pin, int order)
	{
		float z = 2f + (order * 0.02f);
		if (pin.Selected)
		{
			Sprite(Engine_UiWorldMapGlyphs.Glyph.Selected, pin.At, z + 0.005f);
		}

		if (pin.Here)
		{
			Sprite(Engine_UiWorldMapGlyphs.Glyph.Here, pin.At, z + 0.003f);
		}

		Sprite(pin.Visited ? Engine_UiWorldMapGlyphs.Glyph.Seal : Engine_UiWorldMapGlyphs.Glyph.Faded, pin.At, z);

		// Small round badges up and to the right of the marker, a step apart.
		int slot = 0;
		foreach ((Badge badge, Engine_UiWorldMapGlyphs.Glyph glyph) in BadgeArt)
		{
			if ((pin.Badges & badge) == 0)
			{
				continue;
			}

			Vector2 at = pin.At + (new Vector2(20f + (slot * 20f), 20f) * MarkerScale);
			Sprite(glyph, at, z + 0.01f);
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

	private void Sprite(Engine_UiWorldMapGlyphs.Glyph glyph, Vector2 at, float z)
	{
		while (_sprites.Count <= _spritesUsed)
		{
			var material = new ShaderMaterial { Shader = MarkerShader };
			_sprites.Add(Quad($"Sprite{_sprites.Count}", material));
			_spriteMaterials.Add(material);
		}

		MeshInstance3D quad = _sprites[_spritesUsed];
		float size = 2f * Engine_UiWorldMapGlyphs.ExtentOf(glyph) * MarkerScale;
		quad.Position = new Vector3(at.X, at.Y, z);
		quad.Scale = new Vector3(size, size, 1f);
		quad.Visible = true;
		ShaderMaterial shared = _spriteMaterials[_spritesUsed];
		shared.SetShaderParameter(Param_tint, Colors.White);
		shared.SetShaderParameter(Param_tex, GlyphTexture(glyph));
		++_spritesUsed;
	}

	private ImageTexture GlyphTexture(Engine_UiWorldMapGlyphs.Glyph glyph)
	{
		if (!_glyphs.TryGetValue(glyph, out ImageTexture? texture))
		{
			var image = Image.CreateFromData(
				Engine_UiWorldMapGlyphs.Size, Engine_UiWorldMapGlyphs.Size, false, Image.Format.Rgba8,
				Engine_UiWorldMapGlyphs.Render(glyph));
			texture = ImageTexture.CreateFromImage(image);
			_glyphs[glyph] = texture;
		}

		return texture;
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
