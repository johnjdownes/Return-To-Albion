using System.Collections.Generic;
using Godot;
using Refii.Mods;
using Refii.Ui;

namespace Refii.Titles.Fable2;

/// <summary>
/// THE SPELL WHEEL IN THE GAME'S OWN ART: the expression wheel (<c>Layer/wheelmenu</c> of <c>hud.bgf</c>) built a
/// second time as a view of its own, with the HUD's art, fonts and colours, and stated by the host alone: the
/// wheel on its open slide, a wedge per spell (1 'empty', 2 'normal', 3 'extended' for the highlighted one), the
/// spells' names on the wedge titles and their will icons on the wedge pictures. The guest's own wheel is never
/// opened, so nothing it refuses (a target lock) stands in the way. Used by the wheel in play and, smaller, by the
/// abilities book's chooser.
/// </summary>
internal sealed class Fable2SpellWheelView
{
	/// <summary>The wheel's slide 'open', and the wedges' own.</summary>
	private const int WheelOpenSlide = 2;
	private const int WedgeEmptySlide = 1;
	private const int WedgeShownSlide = 2;
	private const int WedgeHighlightSlide = 3;

	private Engine_HudView? _view;
	private Engine_UiScreen? _screen;
	private Engine_UiSlidePlayback? _playback;
	private Engine_UiElementResolve? _resolve;
	private readonly Engine_UiWheelItems _items = new(line => GD.Print(line));
	private int _root = -1;
	private Engine_HudView? _hud;
	private readonly List<int> _prompts = new();
	private (int Title, int[] Icons)[] _wedges = System.Array.Empty<(int, int[])>();

	private int[] _stated = System.Array.Empty<int>();
	private bool[] _active = System.Array.Empty<bool>();
	private float?[] _opacity = System.Array.Empty<float?>();
	private uint[] _textures = System.Array.Empty<uint>();
	private string?[] _texts = System.Array.Empty<string?>();
	private bool[] _shown = System.Array.Empty<bool>();

	private readonly (string Name, uint Icon)?[] _spells = new (string, uint)?[Fable2SpellWheel.Types];
	private readonly Dictionary<string, uint> _iconKeys = new(System.StringComparer.Ordinal);
	private string _culture = string.Empty;
	private uint _blank;

	/// <summary>Whether the view stands.</summary>
	public bool Shown { get; private set; }

	/// <summary>
	/// States one frame of the wheel. <paramref name="hud"/> is the HUD's own view and
	/// <paramref name="document"/> its screen; <paramref name="slides"/>, <paramref name="active"/>,
	/// <paramref name="textures"/> and <paramref name="texts"/> are the HUD's stand, under which the wheel is
	/// stated. False when the HUD has no wheel to build.
	/// </summary>
	public bool Show(Node parent, Engine_HudView hud, Engine_UiScreen document, int[] slides, bool[] active,
		uint[] textures, string?[] texts, IReadOnlyList<int> layout, int highlight, int player,
		Engine_UiSeats.Seat seat, Transform3D transform)
	{
		if (!Ensure(parent, hud, document) || _view is not { } view || _screen?.Document is not { } file)
		{
			return false;
		}

		int count = _screen.Nodes.Length;
		if (slides.Length < count || active.Length < count || textures.Length < count || texts.Length < count)
		{
			return false;
		}

		if (!Shown)
		{
			// Opened afresh: the open slide's animation plays from its start.
			_playback!.Reset(Engine_UiSlideStatements.Sequence);
			Shown = true;
		}

		System.Array.Copy(slides, _stated, count);
		System.Array.Copy(active, _active, count);
		System.Array.Clear(_opacity);
		System.Array.Copy(textures, _textures, count);
		System.Array.Copy(texts, _texts, count);
		ForgetOnCulture();

		Release(file, _root, WheelOpenSlide);
		for (int sector = 0; sector < Fable2SpellWheel.Sectors; ++sector)
		{
			int type = sector < layout.Count ? layout[sector] : Fable2SpellWheel.Empty;
			(string name, uint icon) = type == Fable2SpellWheel.Empty ? (string.Empty, _blank) : Spell(type);
			Release(file, _items.ItemOrdinal(file, Engine_UiWheelItems.RingPath, sector),
				sector == highlight && sector != 0 ? WedgeHighlightSlide
				: type == Fable2SpellWheel.Empty ? WedgeEmptySlide : WedgeShownSlide);

			if (sector >= _wedges.Length)
			{
				continue;
			}

			(int title, int[] icons) = _wedges[sector];
			_texts[title] = name;
			foreach (int ordinal in icons)
			{
				if (ordinal < count && _textures[ordinal] != 0u)
				{
					_textures[ordinal] = icon;
				}
			}

			int own = _items.OrdinalsOf(file,
				new Engine_UiWheelItems.Item(Engine_UiWheelItems.RingPath, sector, string.Empty, 0u, string.Empty)).Icon;
			if (own >= 0 && own < count)
			{
				_textures[own] = icon;
			}
		}

		int[] played = _playback!.Step(_stated, _resolve!.Drawn, (long)Time.GetTicksMsec(),
			sequence: Engine_UiSlideStatements.Sequence);
		_resolve.Animate(_playback.Values, _playback.Closed);
		_resolve.Apply(played, _active, _opacity);
		// The game's own Select and Close prompts name buttons that do something else here.
		foreach (int i in _prompts)
		{
			_resolve.Drawn[i] = false;
			_resolve.Opacity[i] = 0f;
			_active[i] = false;
			_opacity[i] = 0f;
			_texts[i] = string.Empty;
			if (_textures[i] != 0u)
			{
				_textures[i] = _blank;
			}
		}

		for (int i = 0; i < count; ++i)
		{
			_shown[i] = _resolve.Drawn[i] && _resolve.Opacity[i] > 0.01f;
		}

		view.Seat = seat;
		view.WheelPlayer = player;
		view.Transform = transform;
		view.Resolve = _resolve;
		view.LiveSlides = played;
		view.ActiveInputs = _active;
		view.StatedOpacity = _opacity;
		view.LiveTextures = _textures;
		view.LiveTexts = _texts;
		view.ElementActive = _shown;
		view.Suppressed = false;
		view.ProcessMode = Node.ProcessModeEnum.Inherit;
		view.Restate();
		return true;
	}

	/// <summary>Takes the wheel down.</summary>
	public void Hide()
	{
		if (!Shown)
		{
			return;
		}

		Shown = false;
		if (_view is not null && GodotObject.IsInstanceValid(_view))
		{
			_view.Suppressed = true;
			_view.Visible = false;
			_view.ProcessMode = Node.ProcessModeEnum.Disabled;
		}
	}

	/// <summary>Frees the built view (the HUD going away).</summary>
	public void Drop()
	{
		Shown = false;
		if (_view is not null && GodotObject.IsInstanceValid(_view))
		{
			_view.QueueFree();
		}

		_view = null;
		_screen = null;
	}

	private void Release(Engine_BgfDocument file, int owner, int number)
	{
		if (owner < 0 || owner >= _stated.Length)
		{
			return;
		}

		_stated[owner] = number;
		if (Engine_UiElementResolve.SlideOf(file, owner, number) is { } slide)
		{
			Engine_UiElementResolve.ReleaseSlideEntries(file, slide, _active, _opacity);
		}
	}

	/// <summary>
	/// Where the built wheel stands, in the view's own canvas units; false before it is built. Read from the layout:
	/// the view's walk moves the built node there only a frame or more after the build.
	/// </summary>
	public bool TryCentre(out Vector2 centre)
	{
		centre = Vector2.Zero;
		if (_view is null || !GodotObject.IsInstanceValid(_view))
		{
			return false;
		}

		foreach (Engine_HudLayout.Piece piece in _view.Layout.Pieces)
		{
			if (piece.Art == Fable2HudLayout.ExpressionWheelName)
			{
				centre = Engine_HudLayout.Place(piece, Engine_UiSeats.Of(_view.Window, Engine_UiSeats.Seat.Whole).Extent);
				return true;
			}
		}

		return false;
	}

	/// <summary>Builds the view beside the HUD, once per HUD: at the HUD's own build, so no press pays for it.</summary>
	public bool Ensure(Node parent, Engine_HudView hud, Engine_UiScreen document)
	{
		if (_view is not null && GodotObject.IsInstanceValid(_view) && ReferenceEquals(_screen, document) &&
			ReferenceEquals(_hud, hud))
		{
			return true;
		}

		Drop();
		var layout = new Engine_HudLayout();
		foreach (Engine_HudLayout.Piece piece in hud.Layout.Pieces)
		{
			if (Engine_HudLayout.IsExpressionWheel(piece))
			{
				layout.Add(piece);
			}
		}

		if (layout.Pieces.Count == 0 || !ReadWedges(document))
		{
			return false;
		}

		_screen = document;
		_hud = hud;
		_playback = new Engine_UiSlidePlayback(document);
		_resolve = new Engine_UiElementResolve(document);
		int count = document.Nodes.Length;
		_stated = new int[count];
		_active = new bool[count];
		_opacity = new float?[count];
		_textures = new uint[count];
		_texts = new string?[count];
		_shown = new bool[count];
		_view = new Engine_HudView
		{
			Name = "SpellWheel",
			Theme = hud.Theme,
			Screen = document,
			Art = hud.Art,
			ResolveTexture = hud.ResolveTexture,
			Layout = layout,
			Values = new Engine_HudValues { Under = hud.Values },
			ReadsValues = false,
			HostsMods = false,
			// No mod's hud.json is this view's: nothing is read or said twice.
			ModFiles = System.Array.Empty<(string Mod, string Text)>(),
			Secondary = true,
			Suppressed = true,
			Visible = false,
			ProcessMode = Node.ProcessModeEnum.Disabled,
		};
		parent.AddChild(_view);
		_view.Build();
		return true;
	}

	/// <summary>
	/// The wheel's wedges in sector order: the first eight text elements under <c>wheelmenu</c> are their titles,
	/// and each wedge's quads are the elements its title stands among.
	/// </summary>
	private bool ReadWedges(Engine_UiScreen document)
	{
		UiNode? wheel = null;
		foreach (UiNode node in document.Nodes)
		{
			if (node.Name == Fable2HudLayout.ExpressionWheelName)
			{
				wheel = node;
				break;
			}
		}

		var titles = new List<UiNode>();
		if (wheel is not null)
		{
			CollectTitles(wheel, titles);
		}

		if (wheel is null || titles.Count < Fable2SpellWheel.Sectors)
		{
			GD.PushWarning("[spell-wheel] hud's wheelmenu has no eight wedges; the spell wheel is not drawn");
			return false;
		}

		titles.RemoveRange(Fable2SpellWheel.Sectors, titles.Count - Fable2SpellWheel.Sectors);
		var wedges = new (int, int[])[titles.Count];
		for (int i = 0; i < titles.Count; ++i)
		{
			UiNode wedge = titles[i];
			while (wedge.Parent is { } parent && !ReferenceEquals(parent, wheel) && TitlesUnder(parent, titles) == 1)
			{
				wedge = parent;
			}

			var quads = new List<int>();
			CollectQuads(wedge, quads);
			wedges[i] = (titles[i].Ordinal, quads.ToArray());
		}

		_prompts.Clear();
		Fable2SpellWheel.Prompts(wheel, titles, _prompts);
		GD.Print($"[spell-wheel] the game's prompts left off the wheel: {string.Join(", ", _prompts.ConvertAll(i => document.Nodes[i].Name))}");
		_root = wheel.Ordinal;
		_wedges = wedges;
		return true;
	}

	private static void CollectTitles(UiNode node, List<UiNode> into)
	{
		foreach (UiNode child in node.Children)
		{
			if (child.Text is not null)
			{
				into.Add(child);
			}

			CollectTitles(child, into);
		}
	}

	private static int TitlesUnder(UiNode node, List<UiNode> titles)
	{
		int count = titles.Contains(node) ? 1 : 0;
		foreach (UiNode child in node.Children)
		{
			count += TitlesUnder(child, titles);
		}

		return count;
	}

	private static void CollectQuads(UiNode node, List<int> into)
	{
		if (node.Quad is not null)
		{
			into.Add(node.Ordinal);
		}

		foreach (UiNode child in node.Children)
		{
			CollectQuads(child, into);
		}
	}

	/// <summary>A spell's name and will icon, read once per culture.</summary>
	private (string Name, uint Icon) Spell(int type)
	{
		if (_spells[type] is not { } spell)
		{
			spell = ModSpells.Info(type) is { } info
				? (ModText.Game("{" + info.NameTag + "}"), Icon(info.Icon))
				: (string.Empty, _blank);
			_spells[type] = spell;
		}

		return spell;
	}

	private void ForgetOnCulture()
	{
		if (_blank == 0u)
		{
			var clear = Image.CreateEmpty(1, 1, false, Image.Format.Rgba8);
			_blank = Engine_UiHostTextures.Register(Refii.Textures.Engine_TextureUpload.CreateFromImageSafe(clear));
		}

		string culture = Refii.Text.Engine_GameCulture.Current;
		if (culture != _culture)
		{
			_culture = culture;
			System.Array.Clear(_spells);
		}
	}

	private uint Icon(string path)
	{
		if (path.Length == 0)
		{
			return _blank;
		}

		if (!_iconKeys.TryGetValue(path, out uint key))
		{
			key = Engine_HudModPieces.LoadAnyTexture(path) is { } texture ? Engine_UiHostTextures.Register(texture) : _blank;
			_iconKeys[path] = key;
		}

		return key;
	}
}
