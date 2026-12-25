using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Refii.Launcher.Core;

namespace Refii.Launcher;

/// <summary>
/// Modernized tabbed launcher settings panel with progressive disclosure, a pinned Look &amp;
/// Performance Preset hero card, instant cross-tab search, contextual sub-rows, and interactive
/// click-to-bind keybindings.
/// </summary>
[Tool]
public partial class SettingsPanel : VBoxContainer
{
	private readonly RuntimeSettingsModel _model = new();
	private Font? _font;
	private int _fontSize = 18;
	private SmartStyle _style = SmartStyle.FromTheme(
		new Color(0.02f, 0.1f, 0.2f, 1f), new Color(0.2f, 0.8f, 0.4f, 1f));

	// Uniform right-hand control column width so dropdowns, sliders, inputs, toggles, and keycap slots align cleanly.
	internal static int ControlColumnWidth => LauncherScale.Px(196);
	private static int SliderReadoutWidth => LauncherScale.Px(62);

	private readonly HashSet<SettingsTab> _expandedAdvancedTabs = new();

	private Label _statusLabel = null!;
	private LineEdit _filterEdit = null!;
	private MenuButton _actionsMenu = null!;
	private HFlowContainer _tabBar = null!;

	/// <summary>The bar of tab buttons (for tests).</summary>
	internal HFlowContainer TabBar => _tabBar;
	private PanelContainer _searchBanner = null!;
	private Label _searchBannerLabel = null!;
	private static bool ShowsConfigPath => !SettingMetadata.IsTouchLayout;

	private OptionButton? _lookOption;
	private Control? _lookExperimentalBadge;
	private OptionButton? _presetOption;
	private Label? _presetSummary;
	private ProgressBar? _vramBar;
	private Label? _vramLabel;
	private VBoxContainer _list = null!;
	private ScrollContainer _scroll = null!;
	private bool _built;
	private bool _syncingHero;

	internal SettingConflictDialog? ActiveConflictDialog { get; private set; }

	private const int ActionReload = 1;
	private const int ActionResetTab = 2;
	private const int ActionResetAll = 3;
	private const int ActionToggleDev = 4;
	private const int ActionCopyPath = 5;
	private const int ActionUndo = 6;
	private const int ActionOnlyChanged = 7;
	private const int ActionSaveFile = 8;
	private const int ActionLoadFile = 9;
	private bool _onlyChanged;

	/// <summary>Configures fonts and theme colors and (re)builds the settings panel UI.</summary>
	public void Configure(Font? font, int fontSize, SmartStyle style)
	{
		_font = font;
		_fontSize = fontSize;
		_style = style;

		CancelKeyCapture();
		int scrolled = 0;
		string? focusedSlider = null;
		if (_built)
		{
			if (IsInsideTree() && GetViewport()?.GuiGetFocusOwner() is HSlider focused && focused.HasMeta(SliderKeyMeta))
			{
				focusedSlider = focused.GetMeta(SliderKeyMeta).AsString();
			}

			// The panel is rebuilt whole when the launcher's scale changes: the tab, the search and the
			// open Advanced sections live in the model, the scroll position is kept here.
			// Row heights follow the launcher's scale, so the offset does too.
			// While a restore is still pending the new list has not been laid out and would read back a clamped
			// value, so the pending target (at its own scale) is what carries over.
			scrolled = _pendingScroll is { } pending
				? (int)Math.Round(pending * (double)LauncherScale.Unit / Math.Max(0.01f, _pendingUnit))
				: _scroll is not null && IsInstanceValid(_scroll)
					? (int)Math.Round(_scroll.ScrollVertical * (double)LauncherScale.Unit / Math.Max(0.01f, _builtUnit))
					: 0;
			foreach (Node child in GetChildren())
			{
				child.QueueFree();
			}

			_built = false;
		}

		Build();
		if (scrolled > 0 || focusedSlider is not null)
		{
			RestoreScroll(scrolled, focusedSlider);
		}

		if (focusedSlider is not null)
		{
			CallDeferred(MethodName.RestoreSliderFocus, focusedSlider);
		}
	}

	/// <summary>The launcher's scale when the panel was last built: what a saved scroll offset is relative to.</summary>
	private float _builtUnit = 1.0f;

	/// <summary>The scroll offset a rebuild has asked for and the new list has not taken yet, with the scale it is relative to.</summary>
	private int? _pendingScroll;
	private float _pendingUnit = 1.0f;
	private int _restoreGeneration;

	internal const string SliderKeyMeta = "setting_key";

	/// <summary>
	/// A slider stepped by key or pad is rebuilt with the panel (the Launcher Size changes every size in it): focus
	/// goes back to its new slider so the next step lands.
	/// </summary>
	private void RestoreSliderFocus(string key)
	{
		if (FindSlider(this, key) is { } slider && IsInstanceValid(slider) && slider.IsVisibleInTree())
		{
			slider.GrabFocus();
		}
	}

	private static HSlider? FindSlider(Node root, string key)
	{
		foreach (Node child in root.GetChildren())
		{
			if (child.IsQueuedForDeletion())
			{
				continue;
			}

			if (child is HSlider slider && slider.HasMeta(SliderKeyMeta) && slider.GetMeta(SliderKeyMeta).AsString() == key)
			{
				return slider;
			}

			if (FindSlider(child, key) is { } found)
			{
				return found;
			}
		}

		return null;
	}

	/// <summary>
	/// Puts the list back where the player was after a rebuild. The new rows have no size until they are
	/// laid out, so it is set again once a frame has passed.
	/// </summary>
	private void RestoreScroll(int scrolled, string? focusedSlider)
	{
		_scroll.ScrollVertical = scrolled;
		_pendingScroll = scrolled;
		_pendingUnit = LauncherScale.Unit;
		int generation = ++_restoreGeneration;
		if (!IsInsideTree())
		{
			return;
		}

		ScrollContainer scroll = _scroll;
		AfterFrames(1, () =>
		{
			if (generation != _restoreGeneration)
			{
				return;
			}

			if (IsInstanceValid(scroll))
			{
				scroll.ScrollVertical = scrolled;
			}

			_pendingScroll = null;
		});

		// The offset was scaled, not measured: once the rows have their sizes the row the player just used is
		// brought into view.
		if (focusedSlider is not null)
		{
			AfterFrames(2, () =>
			{
				if (generation == _restoreGeneration && IsInstanceValid(scroll) && FindSlider(this, focusedSlider) is { } slider)
				{
					scroll.EnsureControlVisible(slider);
				}
			});
		}
	}

	private void AfterFrames(int frames, Action action)
	{
		if (!IsInsideTree())
		{
			return;
		}

		GetTree().Connect(
			SceneTree.SignalName.ProcessFrame,
			Callable.From(() =>
			{
				if (!IsInstanceValid(this))
				{
					return;
				}

				if (frames <= 1)
				{
					action();
				}
				else
				{
					AfterFrames(frames - 1, action);
				}
			}),
			(uint)GodotObject.ConnectFlags.OneShot);
	}

	/// <summary>
	/// A setting's value was committed and saved: a toggle or a choice made, a slider let go (or stepped by key
	/// or pad), a row reset. The launcher listens for the ones that change itself (the Launcher Size).
	/// </summary>
	public event Action<string, string>? LauncherSettingCommitted;

	private void NotifyCommitted(string key, string value) => LauncherSettingCommitted?.Invoke(key, value);

	/// <summary>After a bulk change (reload, reset): announces the Launcher Size only when it is not what it was.</summary>
	private void NotifyLauncherScale(string before)
	{
		string now = _model.GetValueOrDefault(LauncherScale.UserScaleKey, string.Empty);
		if (now != before)
		{
			NotifyCommitted(LauncherScale.UserScaleKey, now);
		}
	}

	/// <summary>Writes any pending edits to <c>refii.toml</c>.</summary>
	public void SaveIfDirty() => _model.Save();

	/// <summary>The value of <paramref name="key"/> in the settings the panel holds (its default while the panel is not built).</summary>
	public string ValueOf(string key) =>
		_built ? _model.GetValueOrDefault(key, RuntimeCVarSet.DefaultOf(key)) : RuntimeCVarSet.DefaultOf(key);

	/// <summary>Reloads the active title's configuration file when the selected title changes.</summary>
	public void ReloadForTitle()
	{
		if (!_built)
		{
			return;
		}

		CancelKeyCapture();
		_model.Reload();
	}

	private void Build()
	{
		if (_built)
		{
			return;
		}

		_built = true;
		_builtUnit = LauncherScale.Unit;
		SetProcessInput(true);
		AddThemeConstantOverride("separation", LauncherTokens.Sp2);
		_model.Initialize();

		if (_model.ActiveTab == SettingsTab.Developer && !_model.ShowDeveloperSettings)
		{
			_model.ActiveTab = SettingsTab.Display;
		}

		BuildTopChrome();
		Rebuild();
	}

	private void Apply(Control control)
	{
		if (_font is not null)
		{
			control.AddThemeFontOverride("font", _font);
		}

		control.AddThemeFontSizeOverride("font_size", _fontSize);
		if (control is Button or CheckBox or CheckButton or LineEdit or SpinBox or OptionButton or HSlider)
		{
			control.MouseDefaultCursorShape = CursorShape.PointingHand;
		}
		if (control is Slider slider)
		{
			slider.Scrollable = false;
		}
	}

	private Label MakeLabel(string text)
	{
		var label = new Label { Text = text };
		Apply(label);
		label.AddThemeColorOverride("font_color", _style.Text);
		return label;
	}

	private void BuildTopChrome()
	{
		// 1. Search + Actions Toolbar
		var searchRow = new HBoxContainer();
		searchRow.AddThemeConstantOverride("separation", LauncherTokens.Sp2);
		AddChild(searchRow);

		_filterEdit = new LineEdit
		{
			PlaceholderText = LauncherText.Get("settings.search_placeholder"),
			ClearButtonEnabled = true,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};
		Apply(_filterEdit);
		StyleSearchBox(_filterEdit);
		_filterEdit.Text = _model.Filter;
		_filterEdit.TextChanged += text =>
		{
			CancelKeyCapture();
			_model.Filter = text;
			Rebuild();
		};
		searchRow.AddChild(_filterEdit);

		_actionsMenu = new MenuButton
		{
			Text = LauncherText.Get("settings.actions") + " \u25BE",
			Flat = false,
		};
		StyleSecondaryButton(_actionsMenu);
		_actionsMenu.AboutToPopup += RefreshActionsMenu; // Undo names the last change.
		PopupMenu popup = _actionsMenu.GetPopup();
		StylePopupMenu(popup);
		popup.IdPressed += OnActionMenuPressed;
		searchRow.AddChild(_actionsMenu);
		RefreshActionsMenu();

		// 2. Sub-Tab Bar (Display | Graphics | Gameplay | Controls | Keys [+ Dev])
		// A flow container, so a narrow window wraps the tabs onto a second line instead of clipping their names.
		_tabBar = new HFlowContainer();
		_tabBar.AddThemeConstantOverride("h_separation", 4);
		_tabBar.AddThemeConstantOverride("v_separation", 4);
		AddChild(_tabBar);

		// 3. Active Search Banner (replaces tab bar while searching)
		_searchBanner = new PanelContainer { Visible = false };
		var bannerStyle = new StyleBoxFlat
		{
			BgColor = new Color(LauncherTokens.Gold, 0.14f),
			BorderColor = new Color(LauncherTokens.Gold, 0.45f),
			CornerRadiusBottomLeft = LauncherTokens.RadiusSm,
			CornerRadiusBottomRight = LauncherTokens.RadiusSm,
			CornerRadiusTopLeft = LauncherTokens.RadiusSm,
			CornerRadiusTopRight = LauncherTokens.RadiusSm,
			ContentMarginLeft = LauncherTokens.Sp2,
			ContentMarginRight = LauncherTokens.Sp2,
			ContentMarginTop = 4,
			ContentMarginBottom = 4,
		};
		bannerStyle.SetBorderWidthAll(1);
		_searchBanner.AddThemeStyleboxOverride("panel", bannerStyle);

		var bannerRow = new HBoxContainer();
		bannerRow.AddThemeConstantOverride("separation", LauncherTokens.Sp2);
		_searchBanner.AddChild(bannerRow);

		_searchBannerLabel = MakeLabel(string.Empty);
		_searchBannerLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		_searchBannerLabel.AddThemeFontSizeOverride("font_size", Math.Max(12, _fontSize - 2));
		_searchBannerLabel.AddThemeColorOverride("font_color", LauncherTokens.Walnut);
		_searchBannerLabel.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		bannerRow.AddChild(_searchBannerLabel);

		var clearSearchBtn = new Button { Text = LauncherText.Get("settings.search.clear") };
		StyleCompactButton(clearSearchBtn);
		clearSearchBtn.Pressed += () =>
		{
			_filterEdit.Text = string.Empty;
			_model.Filter = string.Empty;
			_onlyChanged = false;
			Rebuild();
		};
		bannerRow.AddChild(clearSearchBtn);
		AddChild(_searchBanner);

		// 4. Scrollable Settings Body
		var listBackground = new PanelContainer
		{
			SizeFlagsVertical = SizeFlags.ExpandFill,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};
		var listBox = new StyleBoxFlat
		{
			BgColor = _style.ChildBg,
			BorderColor = _style.Border,
			CornerRadiusBottomLeft = LauncherTokens.RadiusSm,
			CornerRadiusBottomRight = LauncherTokens.RadiusSm,
			CornerRadiusTopLeft = LauncherTokens.RadiusSm,
			CornerRadiusTopRight = LauncherTokens.RadiusSm,
			ContentMarginLeft = 10,
			ContentMarginRight = 10,
			ContentMarginTop = 8,
			ContentMarginBottom = 8,
		};
		listBox.SetBorderWidthAll(1);
		listBackground.AddThemeStyleboxOverride("panel", listBox);
		AddChild(listBackground);

		_scroll = new ScrollContainer
		{
			SizeFlagsVertical = SizeFlags.ExpandFill,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
		};
		listBackground.AddChild(_scroll);

		var scrollMargin = new MarginContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill,
		};
		scrollMargin.AddThemeConstantOverride("margin_left", LauncherScale.Px(2));
		scrollMargin.AddThemeConstantOverride("margin_top", LauncherScale.Px(2));
		scrollMargin.AddThemeConstantOverride("margin_right", LauncherScale.Px(14));
		scrollMargin.AddThemeConstantOverride("margin_bottom", LauncherScale.Px(4));
		_scroll.AddChild(scrollMargin);

		_list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_list.AddThemeConstantOverride("separation", LauncherTokens.Sp2);
		scrollMargin.AddChild(_list);

		// 5. What the highlighted setting does (SettingsPanel.Details.cs)
		BuildDetails();

		// 6. Compact Footer Status Line
		_statusLabel = MakeLabel(LauncherText.Get("settings.status.default"));
		_statusLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		_statusLabel.AddThemeFontSizeOverride("font_size", Math.Max(11, _fontSize - 3));
		_statusLabel.AddThemeColorOverride("font_color", LauncherTokens.SepiaInk);
		AddChild(_statusLabel);
	}

	private void RefreshActionsMenu()
	{
		PopupMenu popup = _actionsMenu.GetPopup();
		popup.Clear();
		IReadOnlyCollection<string> undo = _model.UndoKeys;
		popup.AddItem(undo.Count switch
		{
			0 => LauncherText.Get("settings.action.undo"),
			1 => LauncherText.Format("settings.action.undo_one", SettingConflictRules.LabelOf(undo.First())),
			_ => LauncherText.Format("settings.action.undo_many", undo.Count),
		}, ActionUndo);
		popup.SetItemDisabled(popup.GetItemIndex(ActionUndo), undo.Count == 0);
		popup.AddCheckItem(LauncherText.Get("settings.action.only_changed"), ActionOnlyChanged);
		popup.SetItemChecked(popup.GetItemIndex(ActionOnlyChanged), _onlyChanged);
		if (!SettingMetadata.IsTouchLayout)
		{
			popup.AddSeparator();
			popup.AddItem(LauncherText.Get("settings.action.save_file"), ActionSaveFile);
			popup.AddItem(LauncherText.Get("settings.action.load_file"), ActionLoadFile);
		}

		popup.AddSeparator();
		popup.AddItem(LauncherText.Get("settings.action.reload"), ActionReload);
		popup.AddItem(LauncherText.Format("settings.action.reset_tab", SettingMetadata.TabFullName(_model.ActiveTab)), ActionResetTab);
		popup.AddItem(LauncherText.Get("settings.action.reset_all"), ActionResetAll);
		if (!SettingMetadata.HidesTab(SettingsTab.Developer))
		{
			popup.AddSeparator();
			popup.AddCheckItem(LauncherText.Get("settings.action.show_debug_tab"), ActionToggleDev);
			int devIdx = popup.GetItemIndex(ActionToggleDev);
			if (devIdx >= 0)
			{
				popup.SetItemChecked(devIdx, _model.ShowDeveloperSettings);
			}
		}
		if (ShowsConfigPath)
		{
			popup.AddSeparator();
			popup.AddItem(LauncherText.Get("settings.action.copy_paths"), ActionCopyPath);
		}
	}

	private void OnActionMenuPressed(long id)
	{
		CancelKeyCapture();
		string scaleBefore = _model.GetValueOrDefault(LauncherScale.UserScaleKey, string.Empty);
		switch ((int)id)
		{
			case ActionReload:
				_model.Reload();
				_filterEdit.Text = _model.Filter;
				UpdateStatusText(_model.StatusMessage.Length != 0 ? _model.StatusMessage : LauncherText.Get("settings.status.reloaded"));
				Rebuild();
				NotifyLauncherScale(scaleBefore);
				break;

			case ActionResetTab:
				_model.ResetTabToDefaults(_model.ActiveTab);
				UpdateStatusText(LauncherText.Format("settings.status.reset_tab", SettingMetadata.TabFullName(_model.ActiveTab)));
				Rebuild();
				NotifyLauncherScale(scaleBefore);
				break;

			case ActionResetAll:
				_model.ResetAllToDefaults();
				UpdateStatusText(LauncherText.Get("settings.status.reset_all"));
				Rebuild();
				NotifyLauncherScale(scaleBefore);
				break;

			case ActionToggleDev:
				_model.ShowDeveloperSettings = !_model.ShowDeveloperSettings;
				if (!_model.ShowDeveloperSettings && _model.ActiveTab == SettingsTab.Developer)
				{
					_model.ActiveTab = SettingsTab.Display;
				}
				Rebuild();
				break;

			case ActionUndo:
				UndoLastChange();
				break;

			case ActionOnlyChanged:
				_onlyChanged = !_onlyChanged;
				_scroll.ScrollVertical = 0;
				Rebuild();
				break;

			case ActionSaveFile:
				SaveToFile();
				break;

			case ActionLoadFile:
				LoadFromFile();
				break;

			case ActionCopyPath:
			{
				string paths = string.IsNullOrEmpty(_model.SecondaryConfigPath)
					? _model.ConfigPath
					: _model.ConfigPath + "\n" + _model.SecondaryConfigPath;
				DisplayServer.ClipboardSet(paths);
				UpdateStatusText(LauncherText.Format("settings.status.copied_paths", _model.ConfigPath, _model.SecondaryConfigPath));
				break;
			}
		}
	}

	private Control? MakeOwnerTitleBadge(string? ownerTitle)
	{
		if (string.IsNullOrEmpty(ownerTitle))
		{
			return null;
		}

		string displayName = ownerTitle!;
		foreach (Refii.Core.Engine_Title title in Refii.Core.Engine_Title.All)
		{
			if (string.Equals(title.Folder, ownerTitle, StringComparison.Ordinal))
			{
				displayName = title.Name;
				break;
			}
		}

		var pill = new PanelContainer
		{
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
			TooltipText = LauncherText.Format("settings.owner_tooltip", displayName, ownerTitle == "Fable3" ? "refiii.toml" : "refii.toml"),
		};
		var style = new StyleBoxFlat
		{
			BgColor = new Color(LauncherTokens.Gold, 0.14f),
			BorderColor = new Color(LauncherTokens.Gold, 0.45f),
			CornerRadiusBottomLeft = LauncherTokens.RadiusSm,
			CornerRadiusBottomRight = LauncherTokens.RadiusSm,
			CornerRadiusTopLeft = LauncherTokens.RadiusSm,
			CornerRadiusTopRight = LauncherTokens.RadiusSm,
			ContentMarginLeft = 6,
			ContentMarginRight = 6,
			ContentMarginTop = 1,
			ContentMarginBottom = 1,
		};
		style.SetBorderWidthAll(1);
		pill.AddThemeStyleboxOverride("panel", style);

		var label = MakeLabel(displayName);
		label.AddThemeFontSizeOverride("font_size", Math.Max(10, _fontSize - 4));
		label.AddThemeColorOverride("font_color", LauncherTokens.SepiaInk);
		pill.AddChild(label);
		return pill;
	}

	internal const string ClassicLookOptionText = "Classic (Original) (Experimental)";
	internal const string ClassicLookExperimentalTooltip =
		"Classic shaders are currently broken; Modern is recommended.";

	internal static bool IsExperimentalLook(string? look) =>
		string.Equals(look, "classic", StringComparison.OrdinalIgnoreCase);

	private Control MakeExperimentalBadge(string tooltip)
	{
		var pill = new PanelContainer
		{
			Visible = false,
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
			MouseFilter = MouseFilterEnum.Stop,
			TooltipText = tooltip,
		};
		var style = new StyleBoxFlat
		{
			BgColor = new Color(LauncherTokens.Sunset, 0.18f),
			BorderColor = new Color(LauncherTokens.Sunset, 0.65f),
			ContentMarginLeft = 6,
			ContentMarginRight = 6,
			ContentMarginTop = 1,
			ContentMarginBottom = 1,
		};
		style.SetCornerRadiusAll(LauncherTokens.RadiusPill);
		style.SetBorderWidthAll(1);
		pill.AddThemeStyleboxOverride("panel", style);

		var label = MakeLabel(LauncherText.Get("settings.badge.experimental"));
		label.MouseFilter = MouseFilterEnum.Ignore;
		label.AddThemeFontSizeOverride("font_size", Math.Max(10, _fontSize - 4));
		label.AddThemeColorOverride("font_color", new Color("#8a3f00"));
		pill.AddChild(label);
		return pill;
	}

	private void UpdateStatusText(string? message)
	{
		if (_statusLabel is null || !IsInstanceValid(_statusLabel))
		{
			return;
		}

		_statusLabel.Text = !string.IsNullOrEmpty(message)
			? message!
			: LauncherText.Get("settings.status.default");
	}

	/// <summary>The tabs the bar shows now, in order.</summary>
	public IReadOnlyList<SettingsTab> ShownTabs() => Enum.GetValues<SettingsTab>()
		.Where(tab => !(tab == SettingsTab.Developer && !_model.ShowDeveloperSettings) && !SettingMetadata.HidesTab(tab))
		.ToList();

	/// <summary>The tab now showing.</summary>
	public SettingsTab ActiveTab => _model.ActiveTab;

	/// <summary>
	/// Moves <paramref name="step"/> tabs along the bar, wrapping (9B-2b AAA-37: a controller's bumpers), unless
	/// a search is showing. Focus goes to the new tab's button.
	/// </summary>
	public void CycleTab(int step)
	{
		if (!_tabBar.Visible)
		{
			return;
		}

		IReadOnlyList<SettingsTab> tabs = ShownTabs();
		SettingsTab next = Refii.Launcher.Core.LauncherPadNavigation.Step(tabs, _model.ActiveTab, step);
		if (next == _model.ActiveTab)
		{
			return;
		}

		CancelKeyCapture();
		_model.ActiveTab = next;
		_scroll.ScrollVertical = 0;
		Rebuild();
		int index = tabs.ToList().IndexOf(next);
		if (index >= 0 && index < _tabBar.GetChildCount())
		{
			// The old buttons are freed at the frame's end; the new ones follow them.
			int fresh = _tabBar.GetChildCount() - tabs.Count + index;
			if (fresh >= 0 && _tabBar.GetChild(fresh) is Control button)
			{
				button.CallDeferred(Control.MethodName.GrabFocus);
			}
		}
	}

	private void RebuildTabButtons()
	{
		foreach (Node child in _tabBar.GetChildren())
		{
			child.QueueFree();
		}

		if (SettingMetadata.HidesTab(_model.ActiveTab)) _model.ActiveTab = SettingsTab.Display;
		SettingsTab active = _model.ActiveTab;
		foreach (SettingsTab tab in Enum.GetValues<SettingsTab>())
		{
			if (tab == SettingsTab.Developer && !_model.ShowDeveloperSettings)
			{
				continue;
			}

			if (SettingMetadata.HidesTab(tab)) continue;

			bool isSelected = tab == active;
			var btn = new Button
			{
				Text = SettingMetadata.TabTitle(tab),
				TooltipText = SettingMetadata.TabFullName(tab),
				SizeFlagsHorizontal = SizeFlags.ExpandFill,
			};
			Apply(btn);
			btn.AddThemeFontSizeOverride("font_size", Math.Max(12, _fontSize - 2));
			StyleTabButton(btn, isSelected);
			SettingsTab captured = tab;
			btn.Pressed += () =>
			{
				if (_model.ActiveTab == captured)
				{
					return;
				}

				CancelKeyCapture();
				_model.ActiveTab = captured;
				_scroll.ScrollVertical = 0;
				Rebuild();
			};
			_tabBar.AddChild(btn);
		}
	}

	private void Rebuild()
	{
		string? focused = ForgetRows();
		RebuildList();
		RememberRows(focused);
	}

	private void RebuildList()
	{
		CancelKeyCapture();
		RefreshActionsMenu();
		if (!string.IsNullOrEmpty(_model.StatusMessage))
		{
			UpdateStatusText(_model.StatusMessage);
		}

		foreach (Node child in _list.GetChildren())
		{
			child.QueueFree();
		}

		_lookOption = null;
		_presetOption = null;
		_presetSummary = null;
		_vramBar = null;
		_vramLabel = null;

		string query = (_model.Filter ?? string.Empty).Trim();
		bool searching = query.Length != 0;
		_tabBar.Visible = !searching && !_onlyChanged;
		_searchBanner.Visible = searching || _onlyChanged;

		if (searching)
		{
			BuildSearchResults(query);
			return;
		}

		if (_onlyChanged)
		{
			BuildChangedByPlayer();
			return;
		}

		RebuildTabButtons();
		SettingsTab activeTab = _model.ActiveTab;

		// The preset stands above the settings it sets; a touch layout keeps it on its first tab too.
		if (activeTab == SettingsTab.Graphics || (activeTab == SettingsTab.Display && SettingMetadata.IsTouchLayout))
		{
			BuildHeroPresetCard();
		}

		if (activeTab == SettingsTab.Keybindings)
		{
			BuildKeybindingsTab();
			return;
		}

		(var essential, var advanced) = _model.BuildTabSections(activeTab);

		// Inject composite Window Mode into Display -> Window & Monitor
		bool injectedWindowMode = false;
		foreach ((string section, List<RuntimeCVarDefinition> rows) in essential)
		{
			VBoxContainer card = BuildSectionCard(LauncherText.Section(section));
			if (activeTab == SettingsTab.Display &&
			    section == "Window & Monitor" &&
			    !SettingMetadata.IsTouchLayout &&
			    !injectedWindowMode)
			{
				AddWindowModeRow(card);
				injectedWindowMode = true;
			}

			foreach (RuntimeCVarDefinition def in rows)
			{
				AddModernSettingRow(card, def);
			}

			_list.AddChild(card);
		}

		if (advanced.Count != 0)
		{
			BuildAdvancedAccordion(activeTab, advanced);
		}
	}

	private void BuildSearchResults(string query)
	{
		List<(SettingsTab Tab, string Section, List<RuntimeCVarDefinition> Rows)> results =
			_model.SearchAll(query, _model.ShowDeveloperSettings);
		int matchCount = results.Sum(g => g.Rows.Count);
		_searchBannerLabel.Text = matchCount == 0
			? LauncherText.Format("settings.search.none", query)
			: LauncherText.Format(matchCount == 1 ? "settings.search.one" : "settings.search.many", matchCount, query);

		if (matchCount == 0)
		{
			Label empty = MakeLabel(LauncherText.Get("settings.search.hint"));
			empty.AutowrapMode = TextServer.AutowrapMode.WordSmart;
			empty.AddThemeColorOverride("font_color", _style.TextDisabled);
			_list.AddChild(empty);
			return;
		}

		BuildResultCards(results);
	}

	/// <summary>One card for each section of <paramref name="results"/>, named with its tab.</summary>
	private void BuildResultCards(List<(SettingsTab Tab, string Section, List<RuntimeCVarDefinition> Rows)> results)
	{
		foreach ((SettingsTab tab, string section, List<RuntimeCVarDefinition> rows) in results)
		{
			VBoxContainer card = BuildSectionCard($"{SettingMetadata.TabFullName(tab)} \u203A {LauncherText.Section(section)}");
			foreach (RuntimeCVarDefinition def in rows)
			{
				if (tab == SettingsTab.Keybindings && def.Name.StartsWith("key_", StringComparison.Ordinal))
				{
					AddKeybindingRowForDefinition(card, def);
				}
				else
				{
					AddModernSettingRow(card, def);
				}
			}

			_list.AddChild(card);
		}
	}

	private void BuildHeroPresetCard()
	{
		bool showLook = SettingMetadata.ShowsLook;

		var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		var cardStyle = new StyleBoxFlat
		{
			BgColor = LauncherTokens.ParchmentLit,
			BorderColor = LauncherTokens.Gold,
			CornerRadiusBottomLeft = LauncherTokens.RadiusSm,
			CornerRadiusBottomRight = LauncherTokens.RadiusSm,
			CornerRadiusTopLeft = LauncherTokens.RadiusSm,
			CornerRadiusTopRight = LauncherTokens.RadiusSm,
			ContentMarginLeft = 10,
			ContentMarginRight = 10,
			ContentMarginTop = 8,
			ContentMarginBottom = 8,
		};
		cardStyle.SetBorderWidthAll(1);
		card.AddThemeStyleboxOverride("panel", cardStyle);

		var col = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		col.AddThemeConstantOverride("separation", 6);
		card.AddChild(col);

		int heroDropdownWidth = Math.Max(LauncherScale.Px(140), ControlColumnWidth - 10);

		if (showLook)
		{
			var lookRow = new HBoxContainer();
			lookRow.AddThemeConstantOverride("separation", 8);
			col.AddChild(lookRow);

			string lookTooltip = SettingHelpText.ForLook();
			Label lookLabel = MakeLabel(LauncherText.Get("settings.hero.visual_look"));
			lookLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
			lookLabel.VerticalAlignment = VerticalAlignment.Center;
			lookLabel.TooltipText = lookTooltip;
			lookLabel.MouseFilter = MouseFilterEnum.Stop;
			lookRow.AddChild(lookLabel);
			lookRow.AddChild(MakeInfoIcon("visual_look", lookTooltip));

			_lookExperimentalBadge = MakeExperimentalBadge(LauncherText.Get("settings.look.classic_tip"));
			lookRow.AddChild(_lookExperimentalBadge);

			_lookOption = new OptionButton
			{
				FitToLongestItem = false,
				TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
				CustomMinimumSize = new Vector2(heroDropdownWidth, 0),
			};
			StyleDropdown(_lookOption);
			_lookOption.AddItem("Modern (Fable)", 0);
			_lookOption.AddItem("Modern (Filmic)", 1);
			_lookOption.AddItem(ClassicLookOptionText, 2);
			_lookOption.AddItem("Custom", 3);
			_lookOption.GetPopup().SetItemTooltip(2, LauncherText.Format("settings.look.classic_item_tip", LauncherText.Get("settings.look.classic_tip")));
			_lookOption.ItemSelected += index =>
			{
				if (_syncingHero)
				{
					return;
				}

				string? chosen = index switch
				{
					0 => "modern_fable",
					1 => "modern_filmic",
					2 => "classic",
					_ => null,
				};
				if (chosen is null)
				{
					return;
				}

				ApplyLookChoice(chosen);
			};
			lookRow.AddChild(_lookOption);
			RefreshLook();
			Explain("visual_look", lookRow, () => SettingHelpText.BriefLook(LauncherText.Get("settings.hero.visual_look"), _model.CurrentLook()));
		}

		var presetRow = new HBoxContainer();
		presetRow.AddThemeConstantOverride("separation", 8);
		col.AddChild(presetRow);

		string presetTooltip = SettingHelpText.ForGraphicsPreset();
		Label presetLabel = MakeLabel(LauncherText.Get("settings.hero.graphics_preset"));
		presetLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		presetLabel.VerticalAlignment = VerticalAlignment.Center;
		presetLabel.TooltipText = presetTooltip;
		presetLabel.MouseFilter = MouseFilterEnum.Stop;
		presetRow.AddChild(presetLabel);
		presetRow.AddChild(MakeInfoIcon(GraphicsPresets.Key, presetTooltip));

		_presetOption = new OptionButton
		{
			FitToLongestItem = false,
			TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
			CustomMinimumSize = new Vector2(heroDropdownWidth, 0),
		};
		StyleDropdown(_presetOption);
		_presetOption.AddItem("Ultra Low", 0);
		_presetOption.AddItem("Low", 1);
		_presetOption.AddItem("Balanced", 2);
		_presetOption.AddItem("High", 3);
		_presetOption.AddItem("Ultra", 4);
		_presetOption.AddItem("Custom", 5);
		_presetOption.ItemSelected += index =>
		{
			if (_syncingHero)
			{
				return;
			}

			string? chosen = index switch
			{
				0 => GraphicsPresets.UltraLow,
				1 => GraphicsPresets.Low,
				2 => GraphicsPresets.Balanced,
				3 => GraphicsPresets.High,
				4 => GraphicsPresets.Ultra,
				_ => null,
			};
			if (chosen is null)
			{
				return;
			}

			if (GraphicsPresets.PickWarning(chosen) is { } warning && chosen != _model.CurrentGraphicsPreset())
			{
				ConfirmGraphicsPreset(chosen, warning);
				return;
			}

			ApplyGraphicsPresetChoice(chosen);
		};
		presetRow.AddChild(_presetOption);

		// 9B-1b AAA-28: the preset this GPU and screen suit, as the first run chose it.
		if (!SettingMetadata.IsTouchLayout)
		{
			var detect = new Button
			{
				Text = LauncherText.Get("settings.hero.auto_detect"),
				TooltipText = LauncherText.Get("settings.hero.auto_detect_tip"),
				SizeFlagsVertical = SizeFlags.ShrinkCenter,
			};
			StyleCompactButton(detect);
			detect.Pressed += AutoDetectPreset;
			presetRow.AddChild(detect);

			// 9B-4 AAA-15: start the game with --benchmark (the run begins once the world is loaded).
			var benchmark = new Button
			{
				Text = LauncherText.Get("settings.hero.benchmark"),
				TooltipText = LauncherText.Get("settings.hero.benchmark_tip"),
				SizeFlagsVertical = SizeFlags.ShrinkCenter,
				Disabled = Refii.Core.Engine_TitleGame.Active.BenchmarkRoute is null,
			};
			StyleCompactButton(benchmark);
			benchmark.Pressed += () =>
			{
				SaveIfDirty();
				BenchmarkRequested?.Invoke(Refii.Core.Engine_Benchmark.CommandLineFlag);
			};
			presetRow.AddChild(benchmark);
		}

		Explain(GraphicsPresets.Key, presetRow, () => SettingHelpText.BriefGraphicsPreset(
			LauncherText.Get("settings.hero.graphics_preset"), _model.CurrentGraphicsPreset()));

		_presetSummary = MakeLabel(string.Empty);
		_presetSummary.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		_presetSummary.AddThemeFontSizeOverride("font_size", Math.Max(11, _fontSize - 3));
		_presetSummary.AddThemeColorOverride("font_color", LauncherTokens.SepiaInk);
		col.AddChild(_presetSummary);
		BuildVramBar(col);
		RefreshPresetHero();

		_list.AddChild(card);
	}

	/// <summary>A benchmark button was pressed (9B-4 AAA-15): the launcher starts the game with this command-line flag.</summary>
	public event Action<string>? BenchmarkRequested;

	private void AutoDetectPreset()
	{
		Refii.Core.Engine_GpuMemory.Refresh(force: true);
		if (RuntimeConfig.HardwarePreset(out _) is { } preset)
		{
			_model.ApplyGraphicsPreset(preset);
			UpdateStatusText(RuntimeConfig.LastHardwarePick);
			Rebuild();
			return;
		}

		UpdateStatusText(RuntimeConfig.LastHardwarePick);
	}

	private void ApplyLookChoice(string chosen)
	{
		string lookLabel = chosen switch
		{
			"modern_filmic" => "Modern (Filmic)",
			"classic" => "Classic (Original)",
			_ => "Modern (Fable)",
		};

		var proposed = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			["lighting_model"] = chosen == "classic" ? "classic" : "modern",
		};
		if (chosen != "classic")
		{
			proposed["modern_tone_curve"] = chosen == "modern_filmic" ? "all" : "fable";
		}

		IReadOnlyList<SettingConflict> conflicts = SettingConflictRules.DetectBatchConflicts(
			_model.Values,
			proposed,
			OperatingSystem.IsWindows(),
			SettingMetadata.IsMobileRenderer);

		if (conflicts.Count == 0)
		{
			_model.ApplyLook(chosen);
			UpdateStatusText(_model.StatusMessage);
			Rebuild();
			return;
		}

		OpenConflictDialog(
			lookLabel,
			conflicts,
			isBatchChange: true,
			resolutions =>
			{
				foreach ((string key, string val) in resolutions)
				{
					_model.Values[key] = val;
					_model.RefreshGraphicsPreset(key);
				}

				_model.ApplyLook(chosen);
				UpdateStatusText(LauncherText.Format("settings.conflict.status_resolved", lookLabel, resolutions.Count));
				Rebuild();
			},
			() =>
			{
				_model.ApplyLook(chosen);
				UpdateStatusText(LauncherText.Format("settings.conflict.status_overridden", lookLabel));
				Rebuild();
			},
			() =>
			{
				RefreshLook();
				UpdateStatusText(LauncherText.Format("settings.conflict.status_cancelled", lookLabel));
			});
	}

	private void ApplyGraphicsPresetChoice(string preset)
	{
		string presetLabel = GraphicsPresets.Label(preset);
		IReadOnlyDictionary<string, string>? presetValues = GraphicsPresets.Values(preset);
		IReadOnlyList<SettingConflict> conflicts = presetValues is null
			? Array.Empty<SettingConflict>()
			: SettingConflictRules.DetectBatchConflicts(
				_model.Values,
				presetValues,
				OperatingSystem.IsWindows(),
				SettingMetadata.IsMobileRenderer);

		if (conflicts.Count == 0)
		{
			_model.ApplyGraphicsPreset(preset);
			UpdateStatusText(LauncherText.Format("settings.status.applied_preset", presetLabel));
			Rebuild();
			return;
		}

		OpenConflictDialog(
			presetLabel,
			conflicts,
			isBatchChange: true,
			resolutions =>
			{
				foreach ((string key, string val) in resolutions)
				{
					_model.Values[key] = val;
				}

				_model.ApplyGraphicsPreset(preset);
				UpdateStatusText(LauncherText.Format("settings.conflict.status_resolved", presetLabel, resolutions.Count));
				Rebuild();
			},
			() =>
			{
				_model.ApplyGraphicsPreset(preset);
				UpdateStatusText(LauncherText.Format("settings.conflict.status_overridden", presetLabel));
				Rebuild();
			},
			() =>
			{
				RefreshPresetHero();
				UpdateStatusText(LauncherText.Format("settings.conflict.status_cancelled", presetLabel));
			});
	}

	private void ConfirmGraphicsPreset(string preset, string warning)
	{
		var dialog = new ConfirmationDialog
		{
			Title = LauncherText.Get("settings.preset_warning.title"),
			DialogText = warning,
			OkButtonText = LauncherText.Get("settings.preset_warning.ok"),
			CancelButtonText = LauncherText.Get("settings.preset_warning.cancel"),
			DialogAutowrap = true,
			MinSize = new Vector2I(LauncherScale.Px(560), 0),
		};
		dialog.GetLabel().AddThemeFontSizeOverride("font_size", LauncherScale.Px(22));
		dialog.GetLabel().AddThemeColorOverride("font_color", new Color(1f, 0.55f, 0.5f));
		dialog.Confirmed += () => ApplyGraphicsPresetChoice(preset);
		dialog.Canceled += RefreshPresetHero;
		dialog.VisibilityChanged += () =>
		{
			if (!dialog.Visible)
			{
				dialog.QueueFree();
			}
		};
		Node top = (Node?)GetTree()?.Root.GetNodeOrNull("Launcher") ?? (Node?)GetWindow() ?? this;
		top.AddChild(dialog);
		dialog.PopupCentered();
	}

	/// <summary>The Look dropdown follows the switches; "Custom" shows only while they disagree.</summary>
	private void RefreshLook()
	{
		if (_lookOption is null || !IsInstanceValid(_lookOption))
		{
			return;
		}

		_syncingHero = true;
		string look = _model.CurrentLook();
		int index = look switch
		{
			"modern_fable" or "modern" => 0,
			"modern_filmic" => 1,
			"classic" => 2,
			_ => 3,
		};
		_lookOption.SetItemDisabled(3, look != "custom");
		_lookOption.Selected = index;
		if (_lookExperimentalBadge is not null && IsInstanceValid(_lookExperimentalBadge))
		{
			_lookExperimentalBadge.Visible = IsExperimentalLook(look);
		}
		_syncingHero = false;
	}

	/// <summary>The VRAM budget bar under the preset (9B-1b AAA-26): the settings' estimate against the GPU's memory.</summary>
	private void BuildVramBar(VBoxContainer col)
	{
		Refii.Core.Engine_GpuMemory.Prefetch();
		_vramBar = new ProgressBar
		{
			MinValue = 0,
			MaxValue = 1,
			Step = 0.001,
			ShowPercentage = false,
			CustomMinimumSize = new Vector2(0, LauncherScale.Px(8)),
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			TooltipText = LauncherText.Get("settings.vram.tooltip"),
		};
		col.AddChild(_vramBar);
		_vramLabel = MakeLabel(string.Empty);
		_vramLabel.AddThemeFontSizeOverride("font_size", Math.Max(11, _fontSize - 3));
		_vramLabel.AddThemeColorOverride("font_color", LauncherTokens.SepiaInk);
		col.AddChild(_vramLabel);
	}

	private void RefreshVramBar()
	{
		if (_vramBar is null || !IsInstanceValid(_vramBar) || _vramLabel is null || !IsInstanceValid(_vramLabel))
		{
			return;
		}

		Vector2I screen = DisplayServer.ScreenGetSize();
		VramBreakdown estimate = VramEstimate.EstimateAtChosenSize(_model.Values, Math.Max(1, screen.X), Math.Max(1, screen.Y));
		Refii.Core.GpuMemoryInfo gpu = Refii.Core.Engine_GpuMemory.Current;
		VramReading reading = VramEstimate.Read(estimate, gpu);
		_vramBar.Visible = reading.Fit != VramFit.Unknown;
		_vramBar.Value = reading.Share;
		_vramBar.Modulate = reading.Fit switch
		{
			VramFit.Over => new Color(1f, 0.45f, 0.4f),
			VramFit.Tight => new Color(1f, 0.8f, 0.4f),
			_ => Colors.White,
		};
		_vramLabel.Text = reading.Fit switch
		{
			VramFit.Unknown => LauncherText.Format("settings.vram.unknown", VramEstimate.Gigabytes(reading.EstimateBytes)),
			VramFit.Over => LauncherText.Format("settings.vram.over", VramEstimate.Gigabytes(reading.EstimateBytes), VramEstimate.Gigabytes(reading.BudgetBytes)),
			VramFit.Tight => LauncherText.Format("settings.vram.tight", VramEstimate.Gigabytes(reading.EstimateBytes), VramEstimate.Gigabytes(reading.BudgetBytes)),
			_ => LauncherText.Format("settings.vram.fine", VramEstimate.Gigabytes(reading.EstimateBytes), VramEstimate.Gigabytes(reading.BudgetBytes)),
		};
		_vramLabel.TooltipText = Refii.Core.Engine_GpuMemory.Describe(gpu);
	}

	private void RefreshPresetHero()
	{
		RefreshVramBar();
		if (_presetOption is null || !IsInstanceValid(_presetOption))
		{
			return;
		}

		_syncingHero = true;
		string preset = _model.CurrentGraphicsPreset();
		int index = preset switch
		{
			GraphicsPresets.UltraLow => 0,
			GraphicsPresets.Low => 1,
			GraphicsPresets.Balanced => 2,
			GraphicsPresets.High => 3,
			GraphicsPresets.Ultra => 4,
			_ => 5,
		};
		_presetOption.SetItemDisabled(5, preset != GraphicsPresets.Custom);
		_presetOption.Selected = index;
		if (_presetSummary is not null && IsInstanceValid(_presetSummary))
		{
			_presetSummary.Text = SettingMetadata.PresetSummary(preset);
		}
		_syncingHero = false;
	}

	private VBoxContainer BuildSectionCard(string title)
	{
		var col = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		col.AddThemeConstantOverride("separation", 4);

		Label header = MakeLabel(title);
		header.AddThemeColorOverride("font_color", LauncherTokens.GoldInk);
		header.AddThemeFontSizeOverride("font_size", Math.Max(13, _fontSize - 1));
		col.AddChild(header);

		var sep = new HSeparator();
		col.AddChild(sep);
		return col;
	}

	private void BuildAdvancedAccordion(
		SettingsTab tab,
		List<(string Section, List<RuntimeCVarDefinition> Rows)> advanced)
	{
		int totalCount = advanced.Sum(s => s.Rows.Count);
		bool expanded = _expandedAdvancedTabs.Contains(tab);

		var toggleBtn = new Button
		{
			Text = AdvancedHeader(expanded, tab, totalCount),
			Alignment = HorizontalAlignment.Left,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};
		StyleSecondaryButton(toggleBtn);
		toggleBtn.AddThemeFontSizeOverride("font_size", Math.Max(12, _fontSize - 2));
		_list.AddChild(toggleBtn);

		var body = new VBoxContainer
		{
			Visible = expanded,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
		};
		body.AddThemeConstantOverride("separation", LauncherTokens.Sp2);
		_list.AddChild(body);

		if (expanded)
		{
			PopulateAdvancedSections(body, advanced);
		}

		toggleBtn.Pressed += () =>
		{
			bool nowExpanded = _expandedAdvancedTabs.Add(tab);
			if (!nowExpanded)
			{
				_expandedAdvancedTabs.Remove(tab);
			}

			toggleBtn.Text = AdvancedHeader(nowExpanded, tab, totalCount);
			body.Visible = nowExpanded;
			if (nowExpanded && body.GetChildCount() == 0)
			{
				PopulateAdvancedSections(body, advanced);
			}
		};
	}

	private void PopulateAdvancedSections(
		VBoxContainer container,
		List<(string Section, List<RuntimeCVarDefinition> Rows)> advanced)
	{
		foreach ((string section, List<RuntimeCVarDefinition> rows) in advanced)
		{
			VBoxContainer card = BuildSectionCard(LauncherText.Section(section));
			foreach (RuntimeCVarDefinition def in rows)
			{
				AddModernSettingRow(card, def);
			}

			container.AddChild(card);
		}
	}

	/// <summary>The Advanced accordion's header: an arrow, then the tab's name and how many rows it holds.</summary>
	private static string AdvancedHeader(bool expanded, SettingsTab tab, int count) =>
		LauncherText.Format("settings.advanced_header", expanded ? "\u25BE" : "\u25B8", SettingMetadata.TabFullName(tab), count);

	internal void AddWindowModeRow(VBoxContainer parent)
	{
		var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		row.AddThemeConstantOverride("separation", 6);
		parent.AddChild(row);

		string windowModeTip = SettingHelpText.ForWindowMode();
		Label label = MakeLabel(LauncherText.Get("settings.window_mode.label"));
		label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		label.VerticalAlignment = VerticalAlignment.Center;
		label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		label.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
		label.CustomMinimumSize = new Vector2(LauncherScale.Px(120), 0);
		label.TooltipText = windowModeTip;
		label.MouseFilter = MouseFilterEnum.Stop;
		row.AddChild(label);
		row.AddChild(MakeInfoIcon("window_mode", windowModeTip));

		string currentMode = _model.GetWindowMode();
		var resetBtn = BuildInlineResetButton(currentMode != "windowed", () =>
		{
			_model.ApplyWindowMode("windowed");
			UpdateStatusText(_model.StatusMessage);
			Rebuild();
		}, "Windowed");
		row.AddChild(resetBtn);

		var opt = new OptionButton
		{
			FitToLongestItem = false,
			TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
			CustomMinimumSize = new Vector2(ControlColumnWidth, 0),
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
		};
		StyleDropdown(opt);
		opt.AddItem("Windowed", 0);
		opt.AddItem("Borderless Windowed", 1);
		opt.AddItem("Exclusive Fullscreen", 2);
		opt.Selected = currentMode switch
		{
			"borderless" => 1,
			"fullscreen" => 2,
			_ => 0,
		};
		opt.ItemSelected += idx =>
		{
			string mode = idx switch
			{
				1 => "borderless",
				2 => "fullscreen",
				_ => "windowed",
			};
			_model.ApplyWindowMode(mode);
			UpdateStatusText(_model.StatusMessage);
			Rebuild();
		};
		row.AddChild(opt);
		Explain("window_mode", row, () => SettingHelpText.BriefWindowMode(LauncherText.Get("settings.window_mode.label"), _model.GetWindowMode()));
	}

	/// <summary>
	/// A setting's name with its badges stacked underneath. The owner-title and cost badges used to sit
	/// beside the name on one line and pushed it off the row, so long names were trimmed to "Lighting &amp; Sha...";
	/// now the name wraps over as many lines as it needs and the badges take their own line below it.
	/// </summary>
	/// <param name="text">The name to show.</param>
	/// <param name="tooltip">The tooltip of the name.</param>
	/// <param name="badges">Badges to show under the name, in order; null ones are skipped.</param>
	/// <param name="indent">Left indent in pixels (before scaling) for the whole name and badge row; 0 for none.
	/// A real margin is used because autowrap trims leading spaces off wrapped lines.</param>
	/// <returns>The control to add to the row: the name and badge column, or a margin around it when indented.</returns>
	internal Control BuildSettingLabelColumn(string text, string tooltip, int indent, params Control?[] badges)
	{
		bool indented = indent > 0;
		var column = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
		};
		if (!indented)
		{
			// An autowrapped label has no minimum width, so keep the column from collapsing next to wide controls.
			column.CustomMinimumSize = new Vector2(LauncherScale.Px(120), 0);
		}
		column.AddThemeConstantOverride("separation", 0);

		Label name = MakeLabel(text);
		name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		name.VerticalAlignment = VerticalAlignment.Center;
		name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		name.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
		name.AddThemeFontSizeOverride("font_size", Math.Max(12, _fontSize - 1));
		name.TooltipText = tooltip;
		column.AddChild(name);

		HBoxContainer? badgeRow = null;
		foreach (Control? badge in badges)
		{
			if (badge is null)
			{
				continue;
			}

			if (badgeRow is null)
			{
				badgeRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
				badgeRow.AddThemeConstantOverride("separation", LauncherScale.Px(6));
				column.AddChild(badgeRow);
			}

			badgeRow.AddChild(badge);
		}

		if (!indented)
		{
			return column;
		}

		var margin = new MarginContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
			CustomMinimumSize = new Vector2(LauncherScale.Px(120), 0),
		};
		margin.AddThemeConstantOverride("margin_left", LauncherScale.Px(indent));
		margin.AddChild(column);
		return margin;
	}

	internal void AddModernSettingRow(VBoxContainer parent, RuntimeCVarDefinition definition)
	{
		if (definition.Name == "monitor" && DisplayServer.GetScreenCount() < 2 && string.IsNullOrWhiteSpace(_model.Filter) &&
			RuntimeConfig.SameValue(_model.GetValueOrDefault(definition.Name, definition.DefaultValue), definition.DefaultValue))
		{
			return; // Nothing to choose between.
		}

		HBoxContainer row = FillSettingRow(parent, definition);
		Explain(definition.Name, row, () => SettingHelpText.Brief(definition, _model.Values));
	}

	private HBoxContainer FillSettingRow(VBoxContainer parent, RuntimeCVarDefinition definition)
	{
		SettingPresentation meta = SettingMetadata.Classify(definition);
		bool isContextualChild = meta.ContextualParentKey is not null && string.IsNullOrWhiteSpace(_model.Filter);

		var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		row.AddThemeConstantOverride("separation", 6);
		parent.AddChild(row);

		string displayLabel = isContextualChild ? "\u21B3 " + meta.Label : meta.Label;
		string tooltip = BuildTooltip(definition, meta);
		row.AddChild(BuildSettingLabelColumn(
			displayLabel,
			tooltip,
			isContextualChild ? 16 : 0,
			MakeOwnerTitleBadge(definition.OwnerTitle),
			_details is null ? MakeCostBadge(definition.Name) : null)); // The explanation area says it.
		row.AddChild(MakeInfoIcon(definition.Name, tooltip));

		string current = _model.Values.TryGetValue(definition.Name, out string? v) ? v : definition.DefaultValue;
		string baseline = BaselineFor(definition, _model.BaseGraphicsPreset());
		bool isModified = !GraphicsPresets.SameValue(current, baseline);

		Button resetBtn = BuildInlineResetButton(isModified, () =>
		{
			Commit(definition, baseline, forceRebuild: true);
		}, baseline);
		row.AddChild(resetBtn);

		// Special inline modal buttons on Lighting Quality and HDR Output
		if (definition.Name == "lighting_preset")
		{
			AddLightingPresetControls(row, definition);
			return row;
		}

		if (definition.Name == "hdr_output")
		{
			AddHdrControls(row, definition, current, resetBtn, baseline);
			return row;
		}

		List<RuntimeCVarOption> options = RuntimeSettingsModel.OptionsFor(definition, _model.Values);
		if (definition.Name == "monitor")
		{
			options = Monitors(current);
		}

		if (definition.Name == Refii.Core.Engine_Rtx.PresetKey && current != RayTracingPresets.Custom)
		{
			options = options.Where(option => option.Value != RayTracingPresets.Custom).ToList();
		}

		Control editor = BuildModernEditor(definition, meta, current, options, resetBtn, baseline);

		// The model manager sits in front of the weights name on desktop; phones and tablets
		// have no neural upscaler to manage.
		if (definition.Name == "texture_upscaling_weights" && !Refii.Core.Engine_Platform.IsMobileOs)
		{
			AddUpscalerModelControls(row, editor);
		}
		else if (definition.Name == "render_scaler" && Refii.Core.Engine_Rtx.TakesLibrary &&
			OfferedFiles() is { } files)
		{
			AddVendorFilesControls(row, editor, files);
		}
		else if (definition.Name == Refii.Core.Engine_Rtx.PresetKey && !SettingMetadata.IsTouchLayout &&
			Refii.Core.Engine_TitleGame.Active.BenchmarkRoute is not null && _model.CurrentLook() != "classic")
		{
			AddEditorButton(row, editor, LauncherText.Get("settings.ray_tracing.compare"), LauncherText.Get("settings.ray_tracing.compare_tip"),
				() =>
				{
					SaveIfDirty();
					BenchmarkRequested?.Invoke(Refii.Core.Engine_BenchmarkComparison.CommandLineFlag);
				});
		}
		else
		{
			row.AddChild(editor);
		}

		AddSettingNote(parent, definition, current); // SettingsPanel.SettingNotes.cs
		return row;
	}

	/// <summary>
	/// A "Manage Models..." button in front of the weights editor, in one control-column-wide group:
	/// it opens <see cref="UpscalerModelsDialog"/>, which saves through the same model, so the page
	/// is rebuilt when it reports a change.
	/// </summary>
	private void AddUpscalerModelControls(HBoxContainer row, Control editor) =>
		AddDialogButton(row, editor, LauncherText.Get("settings.models.button"), LauncherText.Get("settings.models.tip"),
			() => new UpscalerModelsDialog(_model, _style, _font, _fontSize, () =>
			{
				UpdateStatusText(_model.StatusMessage);
				Rebuild();
			}));

	/// <summary>
	/// The files the Upscaler's row offers to install: NVIDIA's first on a GeForce card (then AMD's, which also runs
	/// FSR 3.1 on GeForce), and AMD's alone on Radeon or Intel cards. Null when nothing relevant is missing.
	/// </summary>
	private static VendorFiles? OfferedFiles()
	{
		string directory = Refii.Core.Engine_Rtx.LibraryDirectory;
		bool dlss = !DlssFiles.Installed(directory);
		bool fsr = Refii.Core.Engine_Rtx.TakesFsrLibrary && !FsrFiles.Installed(directory);
		bool nvidia = RenderingServer.GetVideoAdapterName().Contains("NVIDIA", StringComparison.OrdinalIgnoreCase);
		return nvidia && dlss ? VendorFiles.Dlss : fsr ? VendorFiles.Fsr : null;
	}

	/// <summary>
	/// An "Install DLSS Files..." or "Install FSR 4 Files..." button in front of the Upscaler's editor, only while files
	/// are missing. Once <see cref="VendorFilesDialog"/> has them in place, the rebuilt page offers what they are for.
	/// </summary>
	private void AddVendorFilesControls(HBoxContainer row, Control editor, VendorFiles files)
	{
		bool dlss = files == VendorFiles.Dlss;
		AddDialogButton(row, editor,
			dlss ? LauncherText.Get("settings.dlss_files.button") : LauncherText.Get("settings.fsr_files.button"),
			dlss ? LauncherText.Get("settings.dlss_files.tip") : LauncherText.Get("settings.fsr_files.tip"),
			() => new VendorFilesDialog(files, _style, _font, _fontSize, () =>
			{
				if (dlss)
				{
					Refii.Core.Engine_Rtx.LibraryInstalled();
				}
				else
				{
					Refii.Core.Engine_Rtx.FsrLibraryInstalled();
				}

				Rebuild();
			}));
	}

	/// <summary>A button in front of <paramref name="editor"/>, sharing its column, that opens a dialog over the launcher.</summary>
	/// <param name="row">The setting's row.</param>
	/// <param name="editor">The setting's own control.</param>
	/// <param name="text">The button's words.</param>
	/// <param name="tip">Its tooltip.</param>
	/// <param name="makeDialog">Makes the dialog when the button is pressed.</param>
	private void AddDialogButton(HBoxContainer row, Control editor, string text, string tip, Func<Control> makeDialog) =>
		AddEditorButton(row, editor, text, tip, () =>
		{
			Node top = (Node?)GetTree()?.Root.GetNodeOrNull("Launcher") ?? (Node?)GetWindow() ?? this;
			top.AddChild(makeDialog());
		});

	/// <summary>A button in front of a row's editor, both within the control column's width.</summary>
	private void AddEditorButton(HBoxContainer row, Control editor, string text, string tip, Action pressed)
	{
		var group = new HBoxContainer
		{
			CustomMinimumSize = new Vector2(ControlColumnWidth, 0),
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
		};
		group.AddThemeConstantOverride("separation", LauncherScale.Px(6));
		row.AddChild(group);

		var button = new Button { Text = text };
		StyleCompactButton(button);
		button.TooltipText = tip;
		button.Pressed += pressed;
		group.AddChild(button);

		// The editor shares the column with the button, so it gives up its own fixed width.
		editor.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		editor.CustomMinimumSize = new Vector2(LauncherScale.Px(96), editor.CustomMinimumSize.Y);
		group.AddChild(editor);
	}

	private void AddLightingPresetControls(HBoxContainer row, RuntimeCVarDefinition definition)
	{
		var group = new HBoxContainer
		{
			CustomMinimumSize = new Vector2(ControlColumnWidth, 0),
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
		};
		group.AddThemeConstantOverride("separation", LauncherScale.Px(6));
		row.AddChild(group);

		var fineTuneBtn = new Button { Text = LauncherText.Get("settings.finetune.button") };
		StyleCompactButton(fineTuneBtn);
		fineTuneBtn.TooltipText = LauncherText.Get("settings.finetune.tip");
		fineTuneBtn.Pressed += () =>
		{
			var dialog = new LightingSettingsDialog(_model, _style, _font, _fontSize, () =>
			{
				_model.RefreshGraphicsPreset();
				UpdateStatusText(_model.StatusMessage);
				Rebuild();
			});
			Node top = (Node?)GetTree()?.Root.GetNodeOrNull("Launcher") ?? (Node?)GetWindow() ?? this;
			top.AddChild(dialog);
		};
		group.AddChild(fineTuneBtn);

		List<RuntimeCVarOption> options = RuntimeSettingsModel.OptionsFor(definition, _model.Values);
		string activePreset = _model.CurrentLightingPreset();
		var opt = new OptionButton
		{
			FitToLongestItem = false,
			TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			CustomMinimumSize = new Vector2(LauncherScale.Px(96), 0),
		};
		StyleDropdown(opt);

		int selected = 0;
		int customIdx = -1;
		for (int i = 0; i < options.Count; i++)
		{
			opt.AddItem(options[i].Label, i);
			if (options[i].Value == activePreset) selected = i;
			if (options[i].Value == "custom") customIdx = i;
		}

		if (customIdx >= 0)
		{
			opt.SetItemDisabled(customIdx, activePreset != "custom");
		}
		bool syncingPreset = false;
		int committedIdx = selected;
		opt.Selected = selected;
		opt.ItemSelected += idx =>
		{
			if (syncingPreset)
			{
				return;
			}

			string chosen = options[(int)idx].Value;
			if (chosen == "custom")
			{
				return;
			}

			if (RuntimeSettingsModel.Presets.TryGetValue(chosen, out RuntimeSettingsModel.LightingPreset? preset))
			{
				string lower = chosen.ToLowerInvariant();
				var proposed = new Dictionary<string, string>(StringComparer.Ordinal)
				{
					["lighting_preset"] = lower,
					["placed_light_range"] = preset.LightRange.ToString("0.0", CultureInfo.InvariantCulture),
					["placed_shadow_range"] = preset.ShadowRange.ToString("0.0", CultureInfo.InvariantCulture),
					["terrain_ao_resolution"] = lower switch
					{
						"performance" => "2048",
						"quality" => "8192",
						_ => "4096",
					},
					["static_shadow_resolution"] = lower == "quality" ? "4096" : "2048",
				};

				IReadOnlyList<SettingConflict> conflicts = SettingConflictRules.DetectBatchConflicts(
					_model.Values,
					proposed,
					OperatingSystem.IsWindows(),
					SettingMetadata.IsMobileRenderer);

				if (conflicts.Count > 0)
				{
					string summary = $"{SettingConflictRules.LabelOf("lighting_preset")} = {options[(int)idx].Label}";
					OpenConflictDialog(
						summary,
						conflicts,
						isBatchChange: true,
						resolutions =>
						{
							foreach ((string key, string val) in resolutions)
							{
								_model.Values[key] = val;
								_model.RefreshGraphicsPreset(key);
							}

							_model.ApplyLightingPreset(chosen);
							UpdateStatusText(LauncherText.Format("settings.conflict.status_resolved", summary, resolutions.Count));
							Rebuild();
						},
						() =>
						{
							_model.ApplyLightingPreset(chosen);
							UpdateStatusText(LauncherText.Format("settings.conflict.status_overridden", summary));
							Rebuild();
						},
						() =>
						{
							syncingPreset = true;
							opt.Selected = committedIdx;
							syncingPreset = false;
							UpdateStatusText(LauncherText.Format("settings.conflict.status_cancelled", summary));
						});
					return;
				}
			}

			_model.ApplyLightingPreset(chosen);
			UpdateStatusText(_model.StatusMessage);
			Rebuild();
		};
		group.AddChild(opt);
	}

	private void AddHdrControls(
		HBoxContainer row,
		RuntimeCVarDefinition definition,
		string current,
		Button resetBtn,
		string baseline)
	{
		bool isEnabled = RuntimeConfig.NormalizeBoolValue(current) == "true";

		var group = new HBoxContainer
		{
			CustomMinimumSize = new Vector2(ControlColumnWidth, 0),
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
		};
		group.AddThemeConstantOverride("separation", LauncherScale.Px(6));
		group.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
		row.AddChild(group);

		var calibrateBtn = new Button
		{
			Text = LauncherText.Get("settings.calibrate.button"),
			Disabled = !isEnabled,
		};
		StyleCompactButton(calibrateBtn);
		calibrateBtn.TooltipText = LauncherText.Get("settings.calibrate.tip");
		calibrateBtn.Pressed += () =>
		{
			var dialog = new HdrSettingsDialog(_model, _style, _font, _fontSize, () =>
			{
				UpdateStatusText(_model.StatusMessage);
			});
			ModalHost().AddChild(dialog);
		};
		group.AddChild(calibrateBtn);

		var toggle = new CheckButton { ButtonPressed = isEnabled };
		Apply(toggle);
		bool reverting = false;
		toggle.Toggled += pressed =>
		{
			if (reverting)
			{
				return;
			}

			calibrateBtn.Disabled = !pressed;
			string val = pressed ? "true" : "false";
			UpdateResetVisibility(resetBtn, val, baseline);
			Commit(definition, val, onRevert: () =>
			{
				reverting = true;
				string saved = _model.Values.TryGetValue(definition.Name, out string? sv) ? sv : definition.DefaultValue;
				bool wasEnabled = RuntimeConfig.NormalizeBoolValue(saved) == "true";
				toggle.ButtonPressed = wasEnabled;
				calibrateBtn.Disabled = !wasEnabled;
				UpdateResetVisibility(resetBtn, saved, baseline);
				reverting = false;
			});
		};
		group.AddChild(toggle);
	}

	private Control BuildModernEditor(
		RuntimeCVarDefinition definition,
		SettingPresentation meta,
		string current,
		List<RuntimeCVarOption> options,
		Button resetBtn,
		string baseline)
	{
		if (RuntimeSettingsModel.IsLockedRenderingDriver(definition))
		{
			OptionButton locked = BuildDropdown(definition, "vulkan", options);
			locked.Disabled = true;
			locked.TooltipText = LauncherText.Get("settings.driver_locked.tip");
			return locked;
		}

		if (options.Count != 0)
		{
			return BuildDropdown(definition, current, options, resetBtn, baseline);
		}

		if (definition.Type == RuntimeCVarType.Bool)
		{
			var toggleBox = new HBoxContainer
			{
				CustomMinimumSize = new Vector2(ControlColumnWidth, 0),
				SizeFlagsVertical = SizeFlags.ShrinkCenter,
			};
			toggleBox.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

			var toggle = new CheckButton
			{
				ButtonPressed = RuntimeConfig.NormalizeBoolValue(current) == "true",
			};
			Apply(toggle);
			bool revertingToggle = false;
			toggle.Toggled += pressed =>
			{
				if (revertingToggle)
				{
					return;
				}

				string val = pressed ? "true" : "false";
				UpdateResetVisibility(resetBtn, val, baseline);
				Commit(definition, val, onRevert: () =>
				{
					revertingToggle = true;
					string saved = _model.Values.TryGetValue(definition.Name, out string? sv) ? sv : definition.DefaultValue;
					toggle.ButtonPressed = RuntimeConfig.NormalizeBoolValue(saved) == "true";
					UpdateResetVisibility(resetBtn, saved, baseline);
					revertingToggle = false;
				});
			};
			toggleBox.AddChild(toggle);
			return toggleBox;
		}

		if (meta.Range is { } range && definition.Type is RuntimeCVarType.Int or RuntimeCVarType.Double)
		{
			return BuildBoundedNumericEditor(definition, current, range, resetBtn, baseline);
		}

		if (definition.Type == RuntimeCVarType.Int)
		{
			var spin = new SpinBox
			{
				MinValue = -100000,
				MaxValue = 100000,
				Step = 1,
				Value = RuntimeSettingsModel.ParseInt(current, definition.DefaultValue),
				CustomMinimumSize = new Vector2(ControlColumnWidth, 0),
				SizeFlagsVertical = SizeFlags.ShrinkCenter,
			};
			Apply(spin);
			bool revertingSpin = false;
			spin.ValueChanged += v =>
			{
				if (revertingSpin)
				{
					return;
				}

				string val = ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture);
				UpdateResetVisibility(resetBtn, val, baseline);
				Commit(definition, val, onRevert: () =>
				{
					revertingSpin = true;
					string saved = _model.Values.TryGetValue(definition.Name, out string? sv) ? sv : definition.DefaultValue;
					spin.Value = RuntimeSettingsModel.ParseInt(saved, definition.DefaultValue);
					UpdateResetVisibility(resetBtn, saved, baseline);
					revertingSpin = false;
				});
			};
			return spin;
		}

		if (definition.Type == RuntimeCVarType.Double)
		{
			var spin = new SpinBox
			{
				MinValue = -10000.0,
				MaxValue = 10000.0,
				Step = 0.05,
				Value = RuntimeSettingsModel.ParseDouble(current, definition.DefaultValue),
				CustomMinimumSize = new Vector2(ControlColumnWidth, 0),
				SizeFlagsVertical = SizeFlags.ShrinkCenter,
			};
			Apply(spin);
			bool revertingSpin = false;
			spin.ValueChanged += v =>
			{
				if (revertingSpin)
				{
					return;
				}

				string val = v.ToString("0.###", CultureInfo.InvariantCulture);
				UpdateResetVisibility(resetBtn, val, baseline);
				Commit(definition, val, onRevert: () =>
				{
					revertingSpin = true;
					string saved = _model.Values.TryGetValue(definition.Name, out string? sv) ? sv : definition.DefaultValue;
					spin.Value = RuntimeSettingsModel.ParseDouble(saved, definition.DefaultValue);
					UpdateResetVisibility(resetBtn, saved, baseline);
					revertingSpin = false;
				});
			};
			return spin;
		}

		var edit = new LineEdit
		{
			Text = current,
			CustomMinimumSize = new Vector2(ControlColumnWidth, 0),
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
		};
		Apply(edit);
		StyleSearchBox(edit);
		bool revertingEdit = false;
		void RevertEdit()
		{
			revertingEdit = true;
			string saved = _model.Values.TryGetValue(definition.Name, out string? sv) ? sv : definition.DefaultValue;
			edit.Text = saved;
			UpdateResetVisibility(resetBtn, saved, baseline);
			revertingEdit = false;
		}
		edit.TextSubmitted += text =>
		{
			if (revertingEdit)
			{
				return;
			}

			UpdateResetVisibility(resetBtn, text, baseline);
			Commit(definition, text, onRevert: RevertEdit);
		};
		edit.FocusExited += () =>
		{
			if (revertingEdit || (ActiveConflictDialog is { } dlg && IsInstanceValid(dlg) && !dlg.IsQueuedForDeletion()))
			{
				return;
			}

			UpdateResetVisibility(resetBtn, edit.Text, baseline);
			Commit(definition, edit.Text, onRevert: RevertEdit);
		};
		return edit;
	}

	private Control BuildBoundedNumericEditor(
		RuntimeCVarDefinition definition,
		string current,
		NumericRange range,
		Button resetBtn,
		string baseline)
	{
		var box = new HBoxContainer
		{
			CustomMinimumSize = new Vector2(ControlColumnWidth, 0),
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
		};
		box.AddThemeConstantOverride("separation", LauncherScale.Px(8));

		double val = RuntimeSettingsModel.ParseDouble(current, definition.DefaultValue);
		bool isFsrFixedScale = definition.Name == "render_scale_percent" &&
			_model.GetValueOrDefault("render_scaler", "bilinear").Trim().Trim('"') is "fsr" or "fsr2" or Refii.Core.Engine_Rtx.DlssScaler or Refii.Core.Engine_Rtx.Fsr4Scaler &&
			_model.GetValueOrDefault("fsr_quality", "custom").Trim().Trim('"') != "custom";

		var slider = new HSlider
		{
			MinValue = range.Min,
			MaxValue = range.Max,
			AllowGreater = false,
			Step = range.Step,
			Value = Math.Clamp(val, range.Min, range.Max),
			CustomMinimumSize = new Vector2(LauncherScale.Px(72), 0),
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
			Editable = !isFsrFixedScale,
		};
		Apply(slider);
		slider.SetMeta(SliderKeyMeta, definition.Name);

		// A drag commits when it ends; a step by key or pad, which is no drag, commits at once. A setting
		// that rebuilds the launcher around the panel (the Launcher Size) must not do it under the drag.
		bool allowNeg = definition.Name == "corpse_max_count";
		bool dragging = false;
		bool pendingConflictDrag = false;
		bool syncing = false;
		SpinBox? spinRef = null;
		Label? readoutRef = null;

		void RevertNumeric()
		{
			syncing = true;
			string saved = _model.Values.TryGetValue(definition.Name, out string? sv) ? sv : definition.DefaultValue;
			double savedVal = RuntimeSettingsModel.ParseDouble(saved, definition.DefaultValue);
			slider.Value = Math.Clamp(savedVal, range.Min, range.Max);
			if (spinRef is not null)
			{
				spinRef.Value = allowNeg ? Math.Max(savedVal, -1) : Math.Max(savedVal, range.Min);
			}
			if (readoutRef is not null)
			{
				readoutRef.Text = FormatNumericReadout(savedVal, definition.Type == RuntimeCVarType.Int, range);
			}
			UpdateResetVisibility(resetBtn, saved, baseline);
			syncing = false;
		}

		void ApplySliderStep(string formatted)
		{
			if (dragging)
			{
				if (SettingConflictRules.DetectConflicts(
					_model.Values,
					definition.Name,
					formatted,
					OperatingSystem.IsWindows(),
					SettingMetadata.IsMobileRenderer).Count == 0)
				{
					pendingConflictDrag = false;
					CommitDirect(definition, formatted, notify: false);
				}
				else
				{
					pendingConflictDrag = true;
				}
				return;
			}

			Commit(definition, formatted, onRevert: RevertNumeric);
		}

		// Conflict-free steps are saved live under the drag, so Cancel on a conflict raised at the
		// drag's end must restore the value from before the drag, not the last intermediate step.
		string? preDragValue = null;
		void RevertDrag()
		{
			string? before = preDragValue;
			string now = _model.Values.TryGetValue(definition.Name, out string? nv) ? nv : definition.DefaultValue;
			if (before is not null && !string.Equals(before, now, StringComparison.Ordinal))
			{
				CommitDirect(definition, before, notify: false);
			}
			RevertNumeric();
		}

		slider.DragStarted += () =>
		{
			dragging = true;
			preDragValue = _model.Values.TryGetValue(definition.Name, out string? pv) ? pv : definition.DefaultValue;
		};
		slider.DragEnded += valueChanged =>
		{
			dragging = false;
			bool deferred = pendingConflictDrag;
			pendingConflictDrag = false;
			if (deferred)
			{
				if (valueChanged)
				{
					Commit(definition, FormatCommitted(definition.Type, slider.Value), onRevert: RevertDrag);
				}
				else
				{
					RevertDrag();
				}
				return;
			}

			if (valueChanged)
			{
				NotifyCommitted(definition.Name, FormatCommitted(definition.Type, slider.Value));
			}
		};

		if (range.AllowGreater)
		{
			var spin = new SpinBox
			{
				MinValue = allowNeg ? -1 : range.Min,
				MaxValue = range.Max,
				AllowGreater = true,
				AllowLesser = allowNeg,
				Step = definition.Type == RuntimeCVarType.Int ? 1 : range.Step,
				Format = range.SpinFormat,
				Value = allowNeg ? Math.Max(val, -1) : Math.Max(val, range.Min),
				CustomMinimumSize = new Vector2(SliderReadoutWidth + LauncherScale.Px(26), 0),
				Editable = !isFsrFixedScale,
			};
			Apply(spin);
			spinRef = spin;
			if (range.ZeroLabel is not null)
			{
				spin.TooltipText = allowNeg
					? "0 = Auto, -1 = Unlimited, >0 = Exact cap"
					: $"0 = {range.ZeroLabel} (no upper limit)";
			}

			string FormatVal(double v) => FormatCommitted(definition.Type, v);

			slider.ValueChanged += next =>
			{
				if (syncing) return;
				syncing = true;
				spin.Value = next;
				syncing = false;
				string formatted = FormatVal(next);
				UpdateResetVisibility(resetBtn, formatted, baseline);
				ApplySliderStep(formatted);
			};

			spin.ValueChanged += next =>
			{
				if (syncing) return;
				syncing = true;
				slider.Value = Math.Clamp(next, range.Min, range.Max);
				syncing = false;
				string formatted = FormatVal(next);
				UpdateResetVisibility(resetBtn, formatted, baseline);
				Commit(definition, formatted, onRevert: RevertNumeric);
			};

			box.AddChild(slider);
			box.AddChild(spin);
			return box;
		}

		var readout = MakeLabel(FormatNumericReadout(val, definition.Type == RuntimeCVarType.Int, range));
		readout.CustomMinimumSize = new Vector2(SliderReadoutWidth, 0);
		readout.HorizontalAlignment = HorizontalAlignment.Right;
		readout.VerticalAlignment = VerticalAlignment.Center;
		readout.AddThemeFontSizeOverride("font_size", Math.Max(11, _fontSize - 2));
		readout.AddThemeColorOverride("font_color", isFsrFixedScale ? _style.TextDisabled : _style.Text);
		readoutRef = readout;

		if (isFsrFixedScale)
		{
			string tip = "Controlled by FSR Quality Mode (choose Custom in FSR Quality Mode to set a manual scale).";
			slider.TooltipText = tip;
			readout.TooltipText = tip;
		}

		slider.ValueChanged += next =>
		{
			if (syncing) return;
			string formatted = FormatCommitted(definition.Type, next);
			readout.Text = FormatNumericReadout(next, definition.Type == RuntimeCVarType.Int, range);
			UpdateResetVisibility(resetBtn, formatted, baseline);
			ApplySliderStep(formatted);
		};

		box.AddChild(slider);
		box.AddChild(readout);
		return box;
	}

	/// <summary>The text a numeric setting is saved as for <paramref name="value"/>.</summary>
	private static string FormatCommitted(RuntimeCVarType type, double value) =>
		type == RuntimeCVarType.Int
			? ((int)Math.Round(value)).ToString(CultureInfo.InvariantCulture)
			: value.ToString("0.###", CultureInfo.InvariantCulture);

	private static string FormatNumericReadout(double value, bool isInt, NumericRange range)
	{
		if (range.ZeroLabel is not null && Math.Abs(value) < 1e-6)
		{
			return range.ZeroLabel;
		}

		string num = isInt
			? ((int)Math.Round(value)).ToString(CultureInfo.InvariantCulture)
			: value.ToString("0.##", CultureInfo.InvariantCulture);
		return num + range.Suffix;
	}

	private OptionButton BuildDropdown(
		RuntimeCVarDefinition definition,
		string current,
		List<RuntimeCVarOption> options,
		Button? resetBtn = null,
		string? baseline = null)
	{
		string display = current.Length == 0 ? definition.DefaultValue : current;
		var option = new OptionButton
		{
			FitToLongestItem = false,
			TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
			CustomMinimumSize = new Vector2(ControlColumnWidth, 0),
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
		};
		StyleDropdown(option);

		int selected = -1;
		for (int i = 0; i < options.Count; i++)
		{
			option.AddItem(options[i].Label);
			if (options[i].Value == display)
			{
				selected = i;
			}
		}

		if (selected < 0)
		{
			options.Add(new RuntimeCVarOption(display, display));
			option.AddItem(display);
			selected = options.Count - 1;
		}

		option.Selected = selected;
		bool reverting = false;
		option.ItemSelected += index =>
		{
			if (reverting)
			{
				return;
			}

			string chosen = options[(int)index].Value;
			if (resetBtn is not null && baseline is not null)
			{
				UpdateResetVisibility(resetBtn, chosen, baseline);
			}

			Commit(definition, chosen, onRevert: () =>
			{
				reverting = true;
				string saved = _model.Values.TryGetValue(definition.Name, out string? sv) && sv.Length > 0
					? sv
					: definition.DefaultValue;
				int restoreIdx = options.FindIndex(o => GraphicsPresets.SameValue(o.Value, saved) || o.Value == saved);
				if (restoreIdx >= 0)
				{
					option.Selected = restoreIdx;
				}

				if (resetBtn is not null && baseline is not null)
				{
					UpdateResetVisibility(resetBtn, saved, baseline);
				}

				reverting = false;
			});
		};
		return option;
	}

	private Button BuildInlineResetButton(bool visible, Action onReset, string defaultDisplay)
	{
		var btn = new Button
		{
			Text = "\u21BA",
			Flat = true,
			Disabled = !visible,
			Modulate = visible ? Colors.White : Colors.Transparent,
			CustomMinimumSize = new Vector2(LauncherScale.Px(22), 0),
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
			TooltipText = LauncherText.Format("settings.reset_tooltip", defaultDisplay),
		};
		Apply(btn);
		btn.AddThemeFontSizeOverride("font_size", Math.Max(12, _fontSize - 2));
		btn.AddThemeColorOverride("font_color", LauncherTokens.GoldInk);
		btn.AddThemeColorOverride("font_hover_color", LauncherTokens.Emerald);
		btn.Pressed += onReset;
		return btn;
	}

	private static void UpdateResetVisibility(Button resetBtn, string current, string baseline)
	{
		bool modified = !GraphicsPresets.SameValue(current, baseline);
		resetBtn.Disabled = !modified;
		resetBtn.Modulate = modified ? Colors.White : Colors.Transparent;
	}

	private static string BaselineFor(RuntimeCVarDefinition definition, string activePreset) =>
		SettingMetadata.Baseline(definition.Name, activePreset) ?? definition.DefaultValue;

	/// <summary>The setting's cost badge ("GPU ●●● · VRAM ●●"), or null when it is unrated or costs nothing.</summary>
	private Label? MakeCostBadge(string key)
	{
		if (SettingMetadata.CostOf(key) is not { Any: true } cost)
		{
			return null;
		}

		Label badge = MakeLabel(cost.Badge());
		badge.VerticalAlignment = VerticalAlignment.Center;
		badge.AddThemeFontSizeOverride("font_size", Math.Max(10, _fontSize - 4));
		badge.AddThemeColorOverride("font_color", LauncherTokens.SepiaInk);
		badge.TooltipText = cost.Describe();
		badge.MouseFilter = MouseFilterEnum.Stop;
		return badge;
	}

	private string BuildTooltip(RuntimeCVarDefinition definition, SettingPresentation meta) =>
		SettingHelpText.ForSetting(definition, _model.Values);

	private SettingInfoIcon MakeInfoIcon(string key, string tooltip) =>
		new(key, tooltip, _style, _font, _fontSize);

	private Node ModalHost() =>
		(Node?)GetTree()?.Root.GetNodeOrNull("Launcher") ?? (Node?)GetWindow() ?? this;

	private void OpenConflictDialog(
		string changeSummary,
		IReadOnlyList<SettingConflict> conflicts,
		bool isBatchChange,
		Action<IReadOnlyDictionary<string, string>> onResolve,
		Action onOverride,
		Action onCancel)
	{
		if (ActiveConflictDialog is { } existing && IsInstanceValid(existing) && !existing.IsQueuedForDeletion())
		{
			existing.QueueFree();
			ActiveConflictDialog = null;
		}

		SettingConflictDialog? dialog = null;
		dialog = new SettingConflictDialog(
			changeSummary,
			conflicts,
			_style,
			_font,
			_fontSize,
			resolutions =>
			{
				if (ReferenceEquals(ActiveConflictDialog, dialog)) ActiveConflictDialog = null;
				onResolve(resolutions);
			},
			() =>
			{
				if (ReferenceEquals(ActiveConflictDialog, dialog)) ActiveConflictDialog = null;
				onOverride();
			},
			() =>
			{
				if (ReferenceEquals(ActiveConflictDialog, dialog)) ActiveConflictDialog = null;
				onCancel();
			},
			isBatchChange);

		dialog.TreeExited += () =>
		{
			if (ReferenceEquals(ActiveConflictDialog, dialog)) ActiveConflictDialog = null;
		};

		ActiveConflictDialog = dialog;
		ModalHost().AddChild(dialog);
	}

	/// <param name="notify">False while a slider is still being dragged: the release commits it (<see cref="LauncherSettingCommitted"/>).</param>
	private void Commit(
		RuntimeCVarDefinition definition,
		string value,
		bool forceRebuild = false,
		bool notify = true,
		Action? onRevert = null)
	{
		bool rayPreset = definition.Name == Refii.Core.Engine_Rtx.PresetKey;
		IReadOnlyDictionary<string, string>? members = rayPreset ? RayTracingPresets.Values(value) : null;
		if (rayPreset && members is null)
		{
			// Custom is what the single effects add up to, not something to choose.
			Rebuild();
			return;
		}

		IReadOnlyList<SettingConflict> conflicts = members is not null
			? SettingConflictRules.DetectBatchConflicts(
				_model.Values, members, OperatingSystem.IsWindows(), SettingMetadata.IsMobileRenderer)
			: SettingConflictRules.DetectConflicts(
				_model.Values, definition.Name, value, OperatingSystem.IsWindows(), SettingMetadata.IsMobileRenderer);

		if (conflicts.Count == 0)
		{
			CommitDirect(definition, value, forceRebuild, notify);
			return;
		}

		string summary = $"{SettingConflictRules.LabelOf(definition.Name)} = {SettingConflictRules.FormatValue(definition.Name, value)}";
		OpenConflictDialog(
			summary,
			conflicts,
			isBatchChange: rayPreset,
			resolutions =>
			{
				foreach ((string key, string val) in resolutions)
				{
					_model.Values[key] = val;
					_model.RefreshGraphicsPreset(key);
				}

				CommitDirect(definition, value, forceRebuild: true, notify: true);
				foreach ((string key, string val) in resolutions)
				{
					if (!string.Equals(key, definition.Name, StringComparison.Ordinal))
					{
						NotifyCommitted(key, val);
					}
				}
				UpdateStatusText(LauncherText.Format("settings.conflict.status_resolved", summary, resolutions.Count));
			},
			() =>
			{
				CommitDirect(definition, value, forceRebuild, notify: true);
				UpdateStatusText(LauncherText.Format("settings.conflict.status_overridden", summary));
			},
			() =>
			{
				if (onRevert is not null)
				{
					onRevert();
				}
				else
				{
					Rebuild();
				}

				UpdateStatusText(LauncherText.Format("settings.conflict.status_cancelled", summary));
			});
	}

	private void CommitDirect(RuntimeCVarDefinition definition, string value, bool forceRebuild = false, bool notify = true)
	{
		_model.Values[definition.Name] = value;
		bool rayPreset = definition.Name == Refii.Core.Engine_Rtx.PresetKey && RayTracingPresets.Apply(value, _model.Values);
		_model.Save();
		if (_model.RefreshGraphicsPreset(definition.Name))
		{
			RefreshPresetHero();
		}
		if (definition.Name is "lighting_model" or "modern_tone_curve")
		{
			RefreshLook();
		}
		RefreshSettingNote(definition.Name, value); // SettingsPanel.SettingNotes.cs
		RefreshVramBar();
		UpdateStatusText(_model.StatusMessage);

		bool contextualTrigger = definition.Name is
			"display_aspect" or "monitor" or "fsr_quality" || SettingMetadata.HasDependents(definition.Name) ||
			rayPreset || RayTracingPresets.IsMember(definition.Name);
		if (forceRebuild || contextualTrigger)
		{
			Rebuild();
		}
		else
		{
			ShowDetails(); // What the new choice means.
		}

		if (notify)
		{
			NotifyCommitted(definition.Name, value);
		}
	}

	// ==================== STYLING HELPERS ====================

	private void StyleTabButton(Button button, bool selected)
	{
		var normal = new StyleBoxFlat
		{
			BgColor = selected ? LauncherTokens.Emerald : LauncherTokens.ParchmentLit,
			BorderColor = selected ? LauncherTokens.Emerald : new Color(LauncherTokens.Gold, 0.45f),
			CornerRadiusBottomLeft = LauncherTokens.RadiusSm,
			CornerRadiusBottomRight = LauncherTokens.RadiusSm,
			CornerRadiusTopLeft = LauncherTokens.RadiusSm,
			CornerRadiusTopRight = LauncherTokens.RadiusSm,
			ContentMarginLeft = 6,
			ContentMarginRight = 6,
			ContentMarginTop = 4,
			ContentMarginBottom = 4,
		};
		normal.SetBorderWidthAll(1);

		var hover = new StyleBoxFlat
		{
			BgColor = selected ? LauncherTokens.EmeraldLit : LauncherTokens.ParchmentRaised,
			BorderColor = selected ? LauncherTokens.EmeraldLit : LauncherTokens.Gold,
			CornerRadiusBottomLeft = LauncherTokens.RadiusSm,
			CornerRadiusBottomRight = LauncherTokens.RadiusSm,
			CornerRadiusTopLeft = LauncherTokens.RadiusSm,
			CornerRadiusTopRight = LauncherTokens.RadiusSm,
			ContentMarginLeft = 6,
			ContentMarginRight = 6,
			CornerDetail = 4,
			ContentMarginTop = 4,
			ContentMarginBottom = 4,
		};
		hover.SetBorderWidthAll(1);

		button.AddThemeStyleboxOverride("normal", normal);
		button.AddThemeStyleboxOverride("hover", hover);
		button.AddThemeStyleboxOverride("pressed", hover);
		button.AddThemeStyleboxOverride("focus", hover);

		Color fg = selected ? LauncherTokens.Cream : LauncherTokens.Walnut;
		button.AddThemeColorOverride("font_color", fg);
		button.AddThemeColorOverride("font_hover_color", selected ? Colors.White : LauncherTokens.Oak);
		button.AddThemeColorOverride("font_pressed_color", fg);
		button.AddThemeColorOverride("font_focus_color", fg);
	}

	private void StyleSecondaryButton(Button button)
	{
		Apply(button);
		var normal = new StyleBoxFlat
		{
			BgColor = LauncherTokens.ParchmentLit,
			BorderColor = new Color(LauncherTokens.Gold, 0.55f),
			CornerRadiusBottomLeft = LauncherTokens.RadiusSm,
			CornerRadiusBottomRight = LauncherTokens.RadiusSm,
			CornerRadiusTopLeft = LauncherTokens.RadiusSm,
			CornerRadiusTopRight = LauncherTokens.RadiusSm,
			ContentMarginLeft = 10,
			ContentMarginRight = 10,
			ContentMarginTop = 4,
			ContentMarginBottom = 4,
		};
		normal.SetBorderWidthAll(1);

		var hover = (StyleBoxFlat)normal.Duplicate();
		hover.BorderColor = LauncherTokens.Gold;
		hover.BgColor = LauncherTokens.ParchmentRaised;

		button.AddThemeStyleboxOverride("normal", normal);
		button.AddThemeStyleboxOverride("hover", hover);
		button.AddThemeStyleboxOverride("pressed", hover);
		button.AddThemeStyleboxOverride("focus", hover);
		var disabled = (StyleBoxFlat)normal.Duplicate();
		disabled.BgColor = new Color(LauncherTokens.ParchmentLit, 0.45f);
		disabled.BorderColor = new Color(LauncherTokens.Gold, 0.25f);
		button.AddThemeStyleboxOverride("disabled", disabled);
		button.AddThemeColorOverride("font_disabled_color", LauncherTokens.Sepia);
		button.AddThemeColorOverride("font_color", LauncherTokens.Walnut);
		button.AddThemeColorOverride("font_hover_color", LauncherTokens.Oak);
		button.AddThemeColorOverride("font_pressed_color", LauncherTokens.Walnut);
		button.AddThemeColorOverride("font_hover_pressed_color", LauncherTokens.Walnut);
		button.AddThemeColorOverride("font_focus_color", LauncherTokens.Walnut);
	}

	private void StyleCompactButton(Button button)
	{
		StyleSecondaryButton(button);
		button.AddThemeFontSizeOverride("font_size", Math.Max(11, _fontSize - 3));
	}

	private void StyleSearchBox(LineEdit edit)
	{
		var box = new StyleBoxFlat
		{
			BgColor = LauncherTokens.ParchmentLit,
			BorderColor = new Color(LauncherTokens.Gold, 0.55f),
			CornerRadiusBottomLeft = LauncherTokens.RadiusSm,
			CornerRadiusBottomRight = LauncherTokens.RadiusSm,
			CornerRadiusTopLeft = LauncherTokens.RadiusSm,
			CornerRadiusTopRight = LauncherTokens.RadiusSm,
			ContentMarginLeft = 8,
			ContentMarginRight = 8,
			ContentMarginTop = 4,
			ContentMarginBottom = 4,
		};
		box.SetBorderWidthAll(1);

		var focus = (StyleBoxFlat)box.Duplicate();
		focus.BorderColor = LauncherTokens.Emerald;

		edit.AddThemeStyleboxOverride("normal", box);
		edit.AddThemeStyleboxOverride("focus", focus);
		edit.AddThemeColorOverride("font_color", LauncherTokens.Walnut);
		edit.AddThemeColorOverride("font_placeholder_color", LauncherTokens.Sepia);
		edit.AddThemeColorOverride("caret_color", LauncherTokens.Walnut);
	}

	private void StyleDropdown(OptionButton option)
	{
		Apply(option);
		option.AddThemeFontSizeOverride("font_size", Math.Max(12, _fontSize - 2));

		var normal = new StyleBoxFlat
		{
			BgColor = LauncherTokens.ParchmentLit,
			BorderColor = new Color(LauncherTokens.Gold, 0.55f),
			CornerRadiusBottomLeft = LauncherTokens.RadiusSm,
			CornerRadiusBottomRight = LauncherTokens.RadiusSm,
			CornerRadiusTopLeft = LauncherTokens.RadiusSm,
			CornerRadiusTopRight = LauncherTokens.RadiusSm,
			ContentMarginLeft = 8,
			ContentMarginRight = 8,
			ContentMarginTop = 3,
			ContentMarginBottom = 3,
		};
		normal.SetBorderWidthAll(1);

		var hover = (StyleBoxFlat)normal.Duplicate();
		hover.BorderColor = LauncherTokens.Gold;

		option.AddThemeStyleboxOverride("normal", normal);
		option.AddThemeStyleboxOverride("hover", hover);
		option.AddThemeStyleboxOverride("pressed", hover);
		option.AddThemeStyleboxOverride("focus", hover);
		option.AddThemeColorOverride("font_color", LauncherTokens.Walnut);
		option.AddThemeColorOverride("font_hover_color", LauncherTokens.Oak);
		option.AddThemeColorOverride("font_pressed_color", LauncherTokens.Walnut);
		option.AddThemeColorOverride("font_focus_color", LauncherTokens.Walnut);
		option.AddThemeColorOverride("font_disabled_color", LauncherTokens.Sepia);

		StylePopupMenu(option.GetPopup());
	}

	private void StylePopupMenu(PopupMenu popup)
	{
		if (_font is not null)
		{
			popup.AddThemeFontOverride("font", _font);
		}
		popup.AddThemeFontSizeOverride("font_size", Math.Max(12, _fontSize - 2));

		var panel = new StyleBoxFlat
		{
			BgColor = LauncherTokens.ParchmentRaised,
			BorderColor = LauncherTokens.Gold,
			CornerRadiusBottomLeft = LauncherTokens.RadiusSm,
			CornerRadiusBottomRight = LauncherTokens.RadiusSm,
			CornerRadiusTopLeft = LauncherTokens.RadiusSm,
			CornerRadiusTopRight = LauncherTokens.RadiusSm,
			ShadowColor = new Color(0, 0, 0, 0.35f),
			ShadowSize = 8,
			ContentMarginLeft = 6,
			ContentMarginRight = 6,
			ContentMarginTop = 6,
			ContentMarginBottom = 6,
		};
		panel.SetBorderWidthAll(1);
		popup.AddThemeStyleboxOverride("panel", panel);

		var hover = new StyleBoxFlat
		{
			BgColor = new Color(LauncherTokens.Gold, 0.22f),
			CornerRadiusBottomLeft = LauncherTokens.RadiusSm - 2,
			CornerRadiusBottomRight = LauncherTokens.RadiusSm - 2,
			CornerRadiusTopLeft = LauncherTokens.RadiusSm - 2,
			CornerRadiusTopRight = LauncherTokens.RadiusSm - 2,
			ContentMarginLeft = 6,
			ContentMarginRight = 6,
			ContentMarginTop = 3,
			ContentMarginBottom = 3,
		};
		popup.AddThemeStyleboxOverride("hover", hover);
		popup.AddThemeColorOverride("font_color", LauncherTokens.Walnut);
		popup.AddThemeColorOverride("font_hover_color", LauncherTokens.Oak);
		popup.AddThemeColorOverride("font_disabled_color", LauncherTokens.Sepia);
	}

	private readonly Dictionary<string, Label> _settingNotes = new();

	private static string? ComposeSettingNote(string key, string value)
	{
		string? valueNote = SettingMetadata.ValueNote(key, value);
		string? restartNote = SettingMetadata.NeedsRestartAt(key, value) ? LauncherText.Get("settings.note.restart") : null;
		if (valueNote is null)
		{
			return restartNote;
		}

		return restartNote is null ? valueNote : $"{valueNote} {restartNote}";
	}

	private void AddSettingNote(VBoxContainer parent, RuntimeCVarDefinition definition, string current)
	{
		if (ComposeSettingNote(definition.Name, current) is not { } text)
		{
			return;
		}

		Label note = MakeLabel(text);
		note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		note.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		note.AddThemeFontSizeOverride("font_size", Math.Max(11, _fontSize - 3));
		note.AddThemeColorOverride("font_color", LauncherTokens.SepiaInk);
		parent.AddChild(note);
		_settingNotes[definition.Name] = note;
	}

	private void RefreshSettingNote(string name, string value)
	{
		if (_settingNotes.TryGetValue(name, out Label? note) && IsInstanceValid(note) &&
		    ComposeSettingNote(name, value) is { } text)
		{
			note.Text = text;
		}
	}
}
