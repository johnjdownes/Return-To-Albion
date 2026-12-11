using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using Refii.Achievements;
using Refii.Core;
using Refii.Launcher.Core;

namespace Refii.Launcher;

/// <summary>
/// THE LAUNCHER'S ACHIEVEMENTS VIEWER (9B-6a AAA-36): the selected title's achievements with the game
/// closed — each one's picture, name, text and gamerscore, and when this profile unlocked it — with
/// the in-game page's filter, order and secret rules (<see cref="Engine_AchievementFilter"/>) and a
/// search box. It reads the XDBF copy the game keeps beside the unlock file, so a title the game has
/// not yet run with this build shows a note instead. Launcher-only, so English.
/// </summary>
public partial class SavesPanel
{
	private AcceptDialog? _achievements;
	private OptionButton _achievementShow = null!;
	private OptionButton _achievementOrder = null!;
	private LineEdit _achievementSearch = null!;
	private CheckBox _achievementSpoilers = null!;
	private Label _achievementTally = null!;
	private VBoxContainer _achievementRows = null!;
	private List<Engine_AchievementFilter.Entry> _achievementEntries = new();
	private Engine_XdbfDatabase? _achievementDatabase;
	private readonly Dictionary<uint, Texture2D?> _achievementIcons = new();

	private static readonly string[] ShowLabels = { "All", "Unlocked", "Locked" };
	private static readonly string[] OrderLabels = { "Game order", "Name", "Gamerscore", "Recently unlocked" };

	/// <summary>The button that opens the viewer, for the header row.</summary>
	private Button AchievementsButton()
	{
		var button = Styled(new Button { Text = "Achievements" });
		button.Pressed += OpenAchievements;
		return button;
	}

	private void OpenAchievements()
	{
		if (_achievements is null)
		{
			BuildAchievements();
		}

		(_achievementEntries, _achievementDatabase) =
			Engine_AchievementFilter.Read(System.IO.Path.Combine(_selectedTitle.SaveDirectory, Engine_Achievements.FileName));
		_achievementIcons.Clear();
		_achievements!.Title = $"{_selectedTitle.Name} achievements";
		ShowAchievements();
		_achievements.PopupCentered(new Vector2I(LauncherScale.Px(760), LauncherScale.Px(620)));
	}

	private void BuildAchievements()
	{
		_achievements = new AcceptDialog { OkButtonText = "Close", Exclusive = false };
		var body = new VBoxContainer();
		body.AddThemeConstantOverride("separation", 8);

		var controls = new HBoxContainer();
		controls.AddThemeConstantOverride("separation", 8);
		_achievementShow = Styled(new OptionButton());
		foreach (string label in ShowLabels)
		{
			_achievementShow.AddItem(label);
		}

		_achievementOrder = Styled(new OptionButton());
		foreach (string label in OrderLabels)
		{
			_achievementOrder.AddItem(label);
		}

		_achievementSearch = Styled(new LineEdit { PlaceholderText = "Search", SizeFlagsHorizontal = SizeFlags.ExpandFill, ClearButtonEnabled = true });
		_achievementSpoilers = Styled(new CheckBox { Text = "Show secret ones" });
		_achievementShow.ItemSelected += _ => ShowAchievements();
		_achievementOrder.ItemSelected += _ => ShowAchievements();
		_achievementSearch.TextChanged += _ => ShowAchievements();
		_achievementSpoilers.Toggled += _ => ShowAchievements();
		controls.AddChild(_achievementShow);
		controls.AddChild(_achievementOrder);
		controls.AddChild(_achievementSearch);
		controls.AddChild(_achievementSpoilers);
		body.AddChild(controls);

		_achievementTally = Styled(new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart });
		body.AddChild(_achievementTally);

		var scroll = new ScrollContainer
		{
			SizeFlagsVertical = SizeFlags.ExpandFill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
			CustomMinimumSize = new Vector2(0, LauncherScale.Px(440)),
		};
		_achievementRows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_achievementRows.AddThemeConstantOverride("separation", 6);
		scroll.AddChild(_achievementRows);
		body.AddChild(scroll);
		_achievements.AddChild(body);
		AddChild(_achievements);
	}

	private void ShowAchievements()
	{
		foreach (Node child in _achievementRows.GetChildren())
		{
			child.QueueFree();
		}

		if (_achievementDatabase is null)
		{
			_achievementTally.Text = "Start the game once with this version to list its achievements here; they show in game meanwhile.";
			return;
		}

		bool spoilers = _achievementSpoilers.ButtonPressed;
		List<Engine_AchievementFilter.Entry> shown = Engine_AchievementFilter.Apply(_achievementEntries,
			Engine_AchievementFilter.Shows[Math.Max(0, _achievementShow.Selected)],
			Engine_AchievementFilter.Orders[Math.Max(0, _achievementOrder.Selected)],
			_achievementSearch.Text, spoilers);

		int unlocked = 0;
		uint score = 0, total = 0;
		foreach (Engine_AchievementFilter.Entry entry in _achievementEntries)
		{
			total += entry.Definition.Gamerscore;
			if (entry.Unlocked)
			{
				unlocked++;
				score += entry.Definition.Gamerscore;
			}
		}

		_achievementTally.Text = $"{unlocked} of {_achievementEntries.Count} unlocked on this profile, {score} of {total} G. " +
			$"Showing {shown.Count}.";

		foreach (Engine_AchievementFilter.Entry entry in shown)
		{
			_achievementRows.AddChild(AchievementRow(entry, Engine_AchievementFilter.Hidden(entry, spoilers)));
		}
	}

	private Control AchievementRow(Engine_AchievementFilter.Entry entry, bool hidden)
	{
		var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		row.AddThemeConstantOverride("separation", 10);
		int side = LauncherScale.Px(48);
		var picture = new TextureRect
		{
			CustomMinimumSize = new Vector2(side, side),
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
			Texture = hidden ? null : Icon(entry.Definition),
			Modulate = entry.Unlocked ? Colors.White : new Color(1, 1, 1, 0.45f),
		};
		row.AddChild(picture);

		var words = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		string name = hidden ? "Secret achievement" : entry.Definition.Name.Length == 0 ? $"#{entry.Definition.Id}" : entry.Definition.Name;
		words.AddChild(Styled(new Label { Text = name }));
		var text = Styled(new Label
		{
			Text = hidden ? "Keep playing to unlock it." : Engine_AchievementFilter.TextOf(entry),
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
			Modulate = new Color(1, 1, 1, 0.75f),
		});
		words.AddChild(text);
		row.AddChild(words);

		string status = !entry.Unlocked ? "Locked"
			: entry.When is { } when ? when.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
			: "Unlocked";
		row.AddChild(Styled(new Label
		{
			Text = $"{entry.Definition.Gamerscore} G\n{status}",
			HorizontalAlignment = HorizontalAlignment.Right,
			CustomMinimumSize = new Vector2(LauncherScale.Px(110), 0),
		}));
		return row;
	}

	private Texture2D? Icon(AchievementDefinition definition)
	{
		if (_achievementIcons.TryGetValue(definition.Id, out Texture2D? cached))
		{
			return cached;
		}

		Texture2D? texture = null;
		if (_achievementDatabase?.Image(definition.ImageId) is { Length: > 0 } png)
		{
			var image = new Image();
			if (image.LoadPngFromBuffer(png) == Error.Ok)
			{
				texture = ImageTexture.CreateFromImage(image);
			}
		}

		_achievementIcons[definition.Id] = texture;
		return texture;
	}
}
