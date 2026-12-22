using System.Collections.Generic;
using Godot;

namespace Refii.Ui;

/// <summary>
/// THE OPTIONS TEMPLATE'S PAGE: heading, rows (label over a pickbox or a slider), the scroll window
/// and the A/B prompts, for every options category — the game's own pages and every host page.
/// </summary>
/// <remarks>
/// <para>Every piece is a clone of the title's authored art (<see cref="Engine_UiOptionsPageLayout"/>),
/// taken from the screen's pattern book as an asset and stood where the layout says, on the page leaf
/// the shown page names. The book's own copies of those elements are suppressed by the screen
/// template, so nothing of the authored placement draws.</para>
/// <para>The highlight is <see cref="Engine_UiOptionsPageModel.Strength"/>, restated on every
/// <see cref="Show"/>: the value art (caption, arrows, slider) of each row at its strength.</para>
/// </remarks>
public sealed partial class Engine_UiOptionsPageView : Node3D
{
	private sealed class Slot
	{
		public required Node3D Root { get; init; }
		public MeshInstance3D? Label { get; init; }
		public Node3D? Pick { get; init; }
		public MeshInstance3D? PickText { get; init; }

		/// <summary>The caption's own place in the cloned pickbox.</summary>
		public Vector3 PickTextAt { get; init; }
		public Node3D? Slider { get; init; }
		public Node3D? SliderGroup { get; init; }
		public Node3D? Pip { get; init; }
		public string ShownLabel = "\u0001";
		public string ShownCaption = "\u0001";
	}

	private Engine_UiTheme _art = null!;
	private Engine_UiOptionsPageLayout _layout = null!;
	private readonly List<Slot> _slots = new();
	private MeshInstance3D? _heading;
	private string _shownHeading = "\u0001";
	private MeshInstance3D? _description;
	private string _shownDescription = "\u0001";
	private int _descriptionLargest;
	private int _descriptionSmallest;
	private float _descriptionWidth;
	private int _descriptionShownSize;
	private Node3D? _accept;
	private Node3D? _cancel;
	private int _first;
	private int _count;

	/// <summary>The view on an options book: built once per book, moved to the leaf <paramref name="page"/> stands on.</summary>
	public static Engine_UiOptionsPageView? Stand(
		ref Engine_UiOptionsPageView? view, Engine_UiOwnedBook book, Engine_UiOptionsPageLayout layout, string page)
	{
		if (book.Book is not { } art || book.NodeFor(layout.LeafFor(page)) is not { } leaf)
		{
			return null;
		}

		if (view is null || !IsInstanceValid(view) || view.IsQueuedForDeletion())
		{
			view = new Engine_UiOptionsPageView { Name = "OptionsPage" };
			view.Build(art, layout);
		}

		if (view.GetParent() != leaf)
		{
			view.GetParent()?.RemoveChild(view);
			leaf.AddChild(view);
			view.Transform = Transform3D.Identity;
		}

		return view;
	}

	/// <summary>Clones the template's pieces out of <paramref name="art"/>.</summary>
	public void Build(Engine_UiTheme art, Engine_UiOptionsPageLayout layout)
	{
		_art = art;
		_layout = layout;
		_heading = Place(art.Art(layout.HeadingArt, keepAuthoredBasis: true), layout.HeadingX, layout.HeadingY) as MeshInstance3D;
		for (int i = 0; i < layout.Slots; ++i)
		{
			var root = new Node3D { Name = $"Row{i}" };
			AddChild(root);
			Node3D? pick = Prepare(art.Art(layout.PickArt, keepAuthoredBasis: true));
			Node3D? slider = Prepare(art.Art(layout.SliderArt, keepAuthoredBasis: true));
			Node3D? label = Prepare(art.Art(layout.LabelArt, keepAuthoredBasis: true));
			foreach (Node3D? part in new[] { label, pick, slider })
			{
				if (part is not null)
				{
					root.AddChild(part);
				}
			}

			Node3D? group = slider is null ? null : Find(slider, layout.SliderGroup);
			_slots.Add(new Slot
			{
				Root = root,
				Label = label as MeshInstance3D,
				Pick = pick,
				PickText = pick is null ? null : Find(pick, layout.PickText) as MeshInstance3D,
				PickTextAt = pick is not null && Find(pick, layout.PickText) is { } caption ? caption.Position : Vector3.Zero,
				Slider = slider,
				SliderGroup = group,
				Pip = group is null ? null : Find(group, layout.SliderPip),
			});
		}

		if (layout.Describes && Prepare(art.Art(layout.LabelArt, keepAuthoredBasis: true)) is MeshInstance3D description)
		{
			description.Name = "Description";
			AddChild(description);
			int labelSize = description.HasMeta("text_size") ? (int)description.GetMeta("text_size") : 18;
			_descriptionLargest = Mathf.Max(10, Mathf.RoundToInt(labelSize * layout.DescriptionScale));
			_descriptionSmallest = Mathf.Clamp(Mathf.RoundToInt(labelSize * layout.DescriptionMinScale), 8, _descriptionLargest);
			_descriptionWidth = DescriptionText(description, layout, _descriptionLargest);
			_descriptionShownSize = _descriptionLargest;
			description.Visible = false;
			_description = description;
		}

		_accept = Place(art.Art(layout.AcceptArt, keepAuthoredBasis: true), layout.AcceptX, layout.AcceptY);
		_cancel = Place(art.Art(layout.CancelArt, keepAuthoredBasis: true), layout.CancelX, layout.CancelY);
		if (_accept is not null && Find(_accept, layout.AcceptText) is MeshInstance3D accept)
		{
			art.SetMeshText(accept, art.Resolve(layout.AcceptTag));
		}

		if (_cancel is not null && Find(_cancel, layout.CancelText) is MeshInstance3D cancel)
		{
			art.SetMeshText(cancel, art.Resolve(layout.CancelTag));
		}

		if (_heading is null || _slots.Exists(slot => slot.Label is null || slot.PickText is null || slot.Pip is null))
		{
			GD.PushWarning($"[options-page] the pattern book '{art.ArtSource}' lacks some of the template's art " +
				$"('{layout.HeadingArt}', '{layout.LabelArt}', '{layout.PickArt}', '{layout.SliderArt}')");
		}
	}

	/// <summary>Draws <paramref name="model"/>; hides the view for none.</summary>
	public void Show(Engine_UiOptionsPageModel? model)
	{
		Visible = model is not null;
		if (model is null)
		{
			_count = 0;
			return;
		}

		int slots = model.RowSlots(_slots.Count, _description is not null);
		_count = model.Count;
		_first = model.First(slots);
		if (_heading is not null)
		{
			Text(_heading, model.HeadingFor(slots), ref _shownHeading);
			Engine_UiSceneBuilder.RestateOpacity(_heading, 1f);
		}

		float lowestValue = float.MaxValue;
		for (int i = 0; i < _slots.Count; ++i)
		{
			Slot slot = _slots[i];
			int row = _first + i;
			slot.Root.Visible = i < slots && row < model.Count;
			if (!slot.Root.Visible)
			{
				continue;
			}

			Engine_UiOptionsRow shown = model.Row(row);
			// A header is its label alone: neither value widget shows.
			bool pick = shown.Kind == Engine_UiOptionsRowKind.Pick;
			bool slider = shown.Kind == Engine_UiOptionsRowKind.Slider;
			if (pick || slider)
			{
				lowestValue = Mathf.Min(lowestValue, _layout.ValueY(model.Page, i, shown.Kind));
			}

			float x = _layout.X(model.Page, i);
			float labelY = _layout.LabelY(model.Page, i);
			if (slot.Label is not null)
			{
				slot.Label.Position = new Vector3(x, labelY, 0f);
				Text(slot.Label, shown.Label, ref slot.ShownLabel);
				Engine_UiSceneBuilder.RestateOpacity(slot.Label, 1f);
			}

			if (slot.Pick is not null)
			{
				slot.Pick.Visible = pick;
				slot.Pick.Position = new Vector3(x, _layout.ValueY(model.Page, i, Engine_UiOptionsRowKind.Pick), 0f);
				if (pick && slot.PickText is not null)
				{
					slot.PickText.Position = slot.PickTextAt - new Vector3(0f, _layout.CaptionDrop(model.Page, i), 0f);
					Text(slot.PickText, shown.Caption, ref slot.ShownCaption);
					Engine_UiSceneBuilder.RestateOpacity(slot.PickText, 1f);
				}
			}

			if (slot.Slider is not null)
			{
				slot.Slider.Visible = slider;
				slot.Slider.Position = new Vector3(x, _layout.ValueY(model.Page, i, Engine_UiOptionsRowKind.Slider), 0f);
				if (slider && slot.Pip is { } pip && !float.IsNaN(shown.Level))
				{
					float level = Mathf.Clamp(shown.Level, 0f, 1f);
					pip.Position = new Vector3((level * _layout.PipSpan) - _layout.PipOrigin, pip.Position.Y, pip.Position.Z);
				}
			}

			if ((pick ? slot.Pick : slider ? slot.Slider : null) is { } value)
			{
				Engine_UiSceneBuilder.RestateOpacity(value, model.StrengthOf(row));
			}
		}

		if (_description is not null)
		{
			bool described = slots < _slots.Count;
			_description.Visible = described;
			if (described)
			{
				// The last slot's label height, the text hanging down from it (top-aligned) — or lower, under
				// the lowest value shown, on a page whose own placements reach into that slot (Audio's).
				float y = Mathf.Min(_layout.LabelY(model.Page, slots), lowestValue - _layout.PickDrop);
				_description.Position = new Vector3(_layout.X(model.Page, slots), y, 0f);
				FitToClip();
				float room = y - _layout.DescriptionBottom;
				int size = DescriptionSize(model.Description, room);
				if (size != _descriptionShownSize)
				{
					_description.SetMeta("text_size", size);
					_descriptionShownSize = size;
					_shownDescription = "\u0001";
				}

				// Past the smallest size the text is cut at a word, never drawn over the prompts below.
				string text = FitsAt(model.Description, size, room)
					? model.Description
					: Engine_UiOptionsDescriptionFit.Cut(model.Description, candidate => FitsAt(candidate, size, room));
				Text(_description, text, ref _shownDescription);
				Engine_UiSceneBuilder.RestateOpacity(_description, 1f);
			}
		}

		if (_accept is not null)
		{
			_accept.Visible = model.Open;
		}

		if (_cancel is not null)
		{
			_cancel.Visible = model.Open;
		}
	}

	/// <summary>The page's row under a canvas point — within the row's value height, anywhere across the page — or -1.</summary>
	public int RowAt(Vector2 at)
	{
		for (int i = 0; i < _slots.Count && _first + i < _count; ++i)
		{
			if (ValueBounds(_first + i) is { } bounds &&
				at.Y >= bounds.Position.Y - 6f && at.Y <= bounds.End.Y + 6f &&
				at.X >= bounds.Position.X - 460f && at.X <= bounds.End.X + 40f)
			{
				return _first + i;
			}
		}

		return -1;
	}

	/// <summary>The canvas bounds of a shown row's value (its pickbox or slider), or null.</summary>
	public Rect2? ValueBounds(int row)
	{
		if (SlotOf(row) is not { } slot)
		{
			return null;
		}

		Node3D? value = slot.Pick is { Visible: true } ? slot.Pick : slot.Slider;
		return value is not null && value.IsVisibleInTree() ? Engine_UiPointer.CanvasBounds(value) : null;
	}

	/// <summary>A shown slider row's group, whose local x the pip travels in, or null.</summary>
	public Node3D? SliderGroupOf(int row) =>
		SlotOf(row) is { Slider.Visible: true } slot ? slot.SliderGroup : null;

	/// <summary>The level a canvas point stands for on a slider row's bar, in steps of the layout's, or null.</summary>
	public float? SliderLevelAt(int row, Vector2 at)
	{
		if (SliderGroupOf(row) is not { } group)
		{
			return null;
		}

		Vector3 local = group.GlobalTransform.AffineInverse() * new Vector3(at.X, at.Y, group.GlobalPosition.Z);
		float level = Mathf.Clamp((local.X + _layout.PipOrigin) / _layout.PipSpan, 0f, 1f);
		return Mathf.Round(level * _layout.SliderSteps) / _layout.SliderSteps;
	}

	/// <summary>True on the drawn commit prompt, false on the cancel prompt, null elsewhere.</summary>
	public bool? PromptAt(Vector2 at)
	{
		foreach ((Node3D? prompt, bool accept) in new[] { (_accept, true), (_cancel, false) })
		{
			if (prompt is not null && prompt.IsVisibleInTree() &&
				Engine_UiPointer.CanvasBounds(prompt) is { } bounds && bounds.Grow(4f).HasPoint(at))
			{
				return accept;
			}
		}

		return null;
	}

	private Slot? SlotOf(int row)
	{
		int slot = row - _first;
		return Visible && row < _count && slot >= 0 && slot < _slots.Count && _slots[slot].Root.Visible
			? _slots[slot]
			: null;
	}

	private void Text(MeshInstance3D node, string display, ref string shown)
	{
		if (display != shown)
		{
			_art.SetMeshText(node, display);
			shown = display;
		}
	}

	/// <summary>
	/// Restates a cloned label's text layout for the explanation: smaller, wrapped to the explanation's
	/// width, hanging from its place (top-aligned) so a second line goes down the page, not up into a row.
	/// </summary>
	internal static float DescriptionText(MeshInstance3D node, Engine_UiOptionsPageLayout layout, int size)
	{
		Vector2 box = node.HasMeta("text_box") ? (Vector2)node.GetMeta("text_box") : Vector2.Zero;
		// The layout's width is the leaf's; the box is the mesh's, under the clone's authored basis.
		float unit = Mathf.Abs(node.Transform.Basis.Scale.X);
		float width = layout.DescriptionWidth > 0f ? layout.DescriptionWidth / (unit > 0f ? unit : 1f)
			: box.X > 0f ? box.X : 400f;
		node.SetMeta("text_size", size);
		node.SetMeta("text_box", new Vector2(width, box.Y));
		node.SetMeta("text_wrap", 1);
		node.SetMeta("text_valign", 0);
		node.SetMeta("text_truncate", 0);
		return width;
	}

	/// <summary>
	/// Keeps the explanation's wrap width inside the window it is clipped to. The clone carries the
	/// `clip_rect` of the label art it was cloned from (the book's page mask), and a clip band
	/// narrower than <see cref="Engine_UiOptionsPageLayout.DescriptionWidth"/> shaves the first and last
	/// glyphs of every wrapped line at both edges (a short row label never reaches the band's edges, a
	/// full-width explanation does). The band's WIDTH is used, not where the text stands in it, so the
	/// wrap does not change while a page slides past the mask.
	/// </summary>
	private void FitToClip()
	{
		if (_description is not { } node || !node.IsInsideTree() || _layout.DescriptionWidth <= 0f ||
			node.MaterialOverride is not ShaderMaterial material)
		{
			return;
		}

		Variant clip = material.GetShaderParameter("clip_rect");
		if (clip.VariantType != Variant.Type.Vector4)
		{
			return;
		}

		float width = ClippedWidth(clip.AsVector4(), Engine_UiSeats.LayoutTransform(node).Basis.X.Length(), _layout.DescriptionWidth / ScaleOf(node));
		if (Mathf.Abs(width - _descriptionWidth) > 0.5f)
		{
			Vector2 box = node.HasMeta("text_box") ? (Vector2)node.GetMeta("text_box") : Vector2.Zero;
			node.SetMeta("text_box", new Vector2(width, box.Y));
			_descriptionWidth = width;
			_shownDescription = "\u0001";
		}
	}

	/// <summary>
	/// The wrap width, in the text node's own units, that stands inside a clip band: the width wanted,
	/// cut to the band's width less a margin for the outline's pad. The wanted width when the band is
	/// unset (the shaders' open default), degenerate, or already wider.
	/// </summary>
	internal static float ClippedWidth(Vector4 clip, float layoutScale, float wanted)
	{
		const float Margin = 6f;
		float band = clip.Z - clip.X;
		if (!float.IsFinite(band) || band <= Margin * 2f || band >= 1e8f || layoutScale <= 0f)
		{
			return wanted;
		}

		return Mathf.Min(wanted, (band - Margin) / layoutScale);
	}

	/// <summary>
	/// The largest size, between the explanation's largest and smallest, at which <paramref name="text"/>
	/// wrapped to the explanation's width stands within <paramref name="room"/> (from its top to
	/// <see cref="Engine_UiOptionsPageLayout.DescriptionBottom"/>); the smallest when none does.
	/// </summary>
	private int DescriptionSize(string text, float room)
	{
		if (float.IsInfinity(room) || float.IsNaN(room) || text.Length == 0)
		{
			return _descriptionLargest;
		}

		// The mesh's units to the leaf's: the clone keeps its authored basis.
		float unit = _description is { } node ? Mathf.Abs(node.Transform.Basis.Scale.Y) : 1f;
		unit = unit > 0f ? unit : 1f;
		for (int size = _descriptionLargest; size > _descriptionSmallest; --size)
		{
			if (_art.Measure(text, size, _descriptionWidth, 1).Height * unit <= room)
			{
				return size;
			}
		}

		return _descriptionSmallest;
	}

	private static float ScaleOf(Node3D node)
	{
		float unit = Mathf.Abs(node.Transform.Basis.Scale.X);
		return unit > 0f ? unit : 1f;
	}

	/// <summary>Whether <paramref name="text"/> at <paramref name="size"/> stands within <paramref name="room"/>.</summary>
	private bool FitsAt(string text, int size, float room)
	{
		if (float.IsInfinity(room) || float.IsNaN(room) || text.Length == 0)
		{
			return true;
		}

		float unit = _description is { } node ? Mathf.Abs(node.Transform.Basis.Scale.Y) : 1f;
		unit = unit > 0f ? unit : 1f;
		return _art.Measure(text, size, _descriptionWidth, 1).Height * unit <= room;
	}

	/// <summary>Adds a clone to the view at a template position.</summary>
	private Node3D? Place(Node3D? clone, float x, float y)
	{
		if (Prepare(clone) is not { } part)
		{
			return null;
		}

		AddChild(part);
		part.Position = new Vector3(x, y, 0f);
		return part;
	}

	/// <summary>
	/// Shows the parts the template draws at full strength and hides the ones it never draws: a
	/// clone carries the pattern book's resting pose, not the slide the page would stand on.
	/// </summary>
	private Node3D? Prepare(Node3D? clone)
	{
		if (clone is null)
		{
			return null;
		}

		foreach (string name in _layout.HiddenParts)
		{
			if (Find(clone, name) is { } hidden)
			{
				hidden.Visible = false;
			}
		}

		foreach (string name in _layout.ShownParts)
		{
			if (Find(clone, name) is { } shown)
			{
				shown.Visible = true;
				Engine_UiSceneBuilder.RestateOpacity(shown, 1f);
			}
		}

		clone.Visible = true;
		Engine_UiSceneBuilder.RestateOpacity(clone, 1f);
		return clone;
	}

	private static Node3D? Find(Node root, string name) => Engine_UiTheme.FindByName(root, name) as Node3D;
}

/// <summary>An options explanation cut to the room it has.</summary>
public static class Engine_UiOptionsDescriptionFit
{
	/// <summary>The ellipsis a cut explanation ends with.</summary>
	public const string Ellipsis = "\u2026";

	/// <summary>
	/// The longest whole-word start of <paramref name="text"/>, ended with <see cref="Ellipsis"/>,
	/// that <paramref name="fits"/>; empty when not even its first word does.
	/// </summary>
	public static string Cut(string text, System.Func<string, bool> fits)
	{
		if (fits(text))
		{
			return text;
		}

		string[] words = text.Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
		for (int count = words.Length - 1; count > 0; --count)
		{
			string candidate = string.Join(' ', words, 0, count).TrimEnd(',', ';', ':', '.', '-') + Ellipsis;
			if (fits(candidate))
			{
				return candidate;
			}
		}

		return string.Empty;
	}
}
