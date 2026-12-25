using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Refii.Game;
using Refii.Launcher.Core;

namespace Refii.Launcher.Core
{
	/// <summary>
	/// Pure-C# helper for parsing, formatting, and editing primary/secondary keybinding slots in
	/// <c>refii.toml</c> without touching Godot UI nodes.
	/// </summary>
	public static class KeybindingSlotHelper
	{
		/// <summary>Parses a stored comma-separated binding value into individual trimmed tokens.</summary>
		public static List<string> ParseTokens(string? rawValue, string defaultValue, bool isModBinding)
		{
			string trimmed = (rawValue ?? string.Empty).Trim().Trim('"');
			if (string.Equals(trimmed, "none", StringComparison.OrdinalIgnoreCase))
			{
				return new List<string>();
			}

			if (trimmed.Length == 0)
			{
				if (isModBinding)
				{
					return new List<string>();
				}

				trimmed = defaultValue;
			}

			return trimmed
				.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
				.Where(t => !string.Equals(t, "none", StringComparison.OrdinalIgnoreCase))
				.ToList();
		}

		/// <summary>
		/// Updates slot <paramref name="slotIndex"/> (0 = Primary, 1 = Secondary) with <paramref name="newToken"/>
		/// (or clears that slot when <paramref name="newToken"/> is null/empty) and returns the serialized
		/// <c>refii.toml</c> string.
		/// </summary>
		public static string UpdateSlot(
			string? currentRaw,
			string defaultValue,
			bool isModBinding,
			int slotIndex,
			string? newToken)
		{
			List<string> tokens = ParseTokens(currentRaw, defaultValue, isModBinding);
			string cleaned = (newToken ?? string.Empty).Trim();

			if (cleaned.Length == 0)
			{
				if (slotIndex >= 0 && slotIndex < tokens.Count)
				{
					tokens.RemoveAt(slotIndex);
				}
			}
			else
			{
				int targetIdx = Math.Max(0, slotIndex);
				if (targetIdx < tokens.Count)
				{
					tokens[targetIdx] = cleaned;
				}
				else
				{
					tokens.Add(cleaned);
					targetIdx = tokens.Count - 1;
				}

				// Deduplicate if the newly bound key was also in another slot
				for (int i = tokens.Count - 1; i >= 0; i--)
				{
					if (i != targetIdx && string.Equals(tokens[i], cleaned, StringComparison.OrdinalIgnoreCase))
					{
						tokens.RemoveAt(i);
						if (i < targetIdx)
						{
							targetIdx--;
						}
					}
				}
			}

			if (tokens.Count == 0)
			{
				return "none";
			}

			return string.Join(",", tokens);
		}

		/// <summary>
		/// The key tokens a binding row shows, and the list an edit starts from: one path for both, so what the
		/// player edits is what they saw. A built-in action reads through <paramref name="bound"/> (its pad
		/// tokens stripped, a superseded default mapped to today's); a mod binding with nothing stored shows
		/// the mod's own keys, <paramref name="modDefaultHint"/>.
		/// </summary>
		/// <param name="stored">The stored setting value.</param>
		/// <param name="defaultValue">The setting's default.</param>
		/// <param name="isModBinding">The row belongs to a mod.</param>
		/// <param name="modDefaultHint">The mod's declared default keys, or null.</param>
		/// <param name="bound">A built-in action's stored-to-keys read, or null for a mod binding.</param>
		public static List<string> DisplayTokens(
			string? stored,
			string defaultValue,
			bool isModBinding,
			string? modDefaultHint,
			Func<string, string>? bound)
		{
			string value = stored ?? string.Empty;
			if (isModBinding && string.IsNullOrEmpty(value.Trim()))
			{
				return string.IsNullOrEmpty(modDefaultHint)
					? new List<string>()
					: ParseTokens(modDefaultHint, string.Empty, isModBinding: false);
			}

			return ParseTokens(bound is null ? value : bound(value), defaultValue, isModBinding);
		}

		/// <summary>
		/// Edits slot <paramref name="slotIndex"/> of what the row shows (<see cref="DisplayTokens"/>) and returns
		/// the value to store. A built-in action keeps its stored pad tokens (controller combos), which the key
		/// slots do not show; the row's default keys are written out so a rebind keeps the other slot. Without
		/// this an edit started from the raw stored text and lost the combos, the default second key, or a mod's
		/// own keys.
		/// </summary>
		/// <param name="stored">The stored setting value.</param>
		/// <param name="defaultValue">The setting's default.</param>
		/// <param name="isModBinding">The row belongs to a mod.</param>
		/// <param name="modDefaultHint">The mod's declared default keys, or null.</param>
		/// <param name="bound">A built-in action's stored-to-keys read, or null for a mod binding.</param>
		/// <param name="slotIndex">0 = Primary, 1 = Secondary.</param>
		/// <param name="newToken">The new key, or null to clear the slot.</param>
		public static string EditSlot(
			string? stored,
			string defaultValue,
			bool isModBinding,
			string? modDefaultHint,
			Func<string, string>? bound,
			int slotIndex,
			string? newToken)
		{
			List<string> shown = DisplayTokens(stored, defaultValue, isModBinding, modDefaultHint, bound);
			// "none" for an empty list: an empty string would read as "the default" again.
			string keys = UpdateSlot(shown.Count == 0 ? "none" : string.Join(",", shown), defaultValue, isModBinding, slotIndex, newToken);
			if (isModBinding)
			{
				return keys;
			}

			string pad = Refii.Core.Engine_PadActionBinding.Format(Refii.Core.Engine_PadActionBinding.Chords(stored));
			return Refii.Core.Engine_PadActionBinding.Combine(keys, pad) ?? keys;
		}

		/// <summary>Formats a raw <c>refii.toml</c> input token as a compact human-readable keycap label.</summary>
		public static string FormatToken(string? token)
		{
			if (string.IsNullOrWhiteSpace(token) || string.Equals(token, "none", StringComparison.OrdinalIgnoreCase))
			{
				return "\u2014";
			}

			return token!.Trim() switch
			{
				"MouseLeft" or "Mouse1" => "Left Click",
				"MouseRight" or "Mouse2" => "Right Click",
				"MouseMiddle" or "Mouse3" => "Mid Click",
				"Mouse4" => "Mouse 4",
				"Mouse5" => "Mouse 5",
				"PageUp" or "Pageup" => "PgUp",
				"PageDown" or "Pagedown" => "PgDn",
				"BracketLeft" or "Bracketleft" => "[",
				"BracketRight" or "Bracketright" => "]",
				"BackSpace" or "Backspace" => "Backspace",
				"Escape" => "Esc",
				var other => other,
			};
		}

		/// <summary>Extracts the mod's declared default keys from a mod keybinding description if present.</summary>
		public static string? ExtractModDefaultHint(string description)
		{
			const string marker = "keeps the mod's own (";
			int start = description.IndexOf(marker, StringComparison.Ordinal);
			if (start < 0)
			{
				return null;
			}

			start += marker.Length;
			int end = description.IndexOf(')', start);
			return end > start ? description[start..end] : null;
		}
	}
}

namespace Refii.Launcher
{
	public partial class SettingsPanel
	{
		private sealed record ActiveKeyCapture(
			RuntimeCVarDefinition Definition,
			int SlotIndex,
			Button TargetButton,
			string PreviousCaption,
			bool IsModBinding);

		private ActiveKeyCapture? _activeCapture;

		/// <summary>Whether a key slot is waiting for its key (the controller's navigation then stands aside).</summary>
		public bool Capturing => _activeCapture is not null;

		private void CancelKeyCapture()
		{
			if (_activeCapture is not { } cap)
			{
				return;
			}

			_activeCapture = null;
			if (IsInstanceValid(cap.TargetButton))
			{
				cap.TargetButton.Text = cap.PreviousCaption;
				StyleKeySlotButton(cap.TargetButton, capturing: false, empty: cap.PreviousCaption == "\u2014");
			}
		}

		/// <inheritdoc />
		public override void _Input(InputEvent @event)
		{
			if (_activeCapture is not { } cap)
			{
				return;
			}

			if (@event is InputEventKey { Pressed: true, Echo: false } keyEvent)
			{
				GetViewport().SetInputAsHandled();
				Key code = keyEvent.Keycode != Key.None ? keyEvent.Keycode : keyEvent.PhysicalKeycode;
				if (code == Key.None)
				{
					return;
				}

				if (code == Key.Escape)
				{
					CancelKeyCapture();
					UpdateStatusText(LauncherText.Get("settings.keys.cancelled"));
					return;
				}

				if (code == Key.Delete)
				{
					ApplyCapturedSlot(cap, null);
					return;
				}

				string keyName = OS.GetKeycodeString(code);
				if (!string.IsNullOrEmpty(keyName))
				{
					ApplyCapturedSlot(cap, keyName);
				}
				return;
			}

			if (@event is InputEventMouseButton { Pressed: true } mouseEvent)
			{
				string? mouseToken = mouseEvent.ButtonIndex switch
				{
					MouseButton.Left => "MouseLeft",
					MouseButton.Right => "MouseRight",
					MouseButton.Middle => "MouseMiddle",
					MouseButton.Xbutton1 => "Mouse4",
					MouseButton.Xbutton2 => "Mouse5",
					_ => null,
				};
				if (mouseToken is null)
				{
					return;
				}

				GetViewport().SetInputAsHandled();
				ApplyCapturedSlot(cap, mouseToken);
			}
		}

		/// <summary>The built-in key action a <c>key_*</c> row binds, or null for a mod binding or an unknown name.</summary>
		private static GameInput.KeyAction? BuiltInActionOf(RuntimeCVarDefinition definition, bool isModBinding)
		{
			if (isModBinding || !definition.Name.StartsWith("key_", StringComparison.Ordinal))
			{
				return null;
			}

			string actionId = definition.Name[4..];
			foreach (GameInput.KeyAction ka in GameInput.KeyActions)
			{
				if (ka.Name == actionId)
				{
					return ka;
				}
			}

			return null;
		}

		/// <summary>The key tokens a row shows: the one read both the display and every edit use.</summary>
		private static List<string> DisplayTokensOf(RuntimeCVarDefinition definition, string stored, bool isModBinding)
		{
			GameInput.KeyAction? action = BuiltInActionOf(definition, isModBinding);
			return KeybindingSlotHelper.DisplayTokens(stored, definition.DefaultValue, isModBinding,
				isModBinding ? KeybindingSlotHelper.ExtractModDefaultHint(definition.Description) : null,
				action is { } a ? a.Bound : null);
		}

		/// <summary>The value to store after editing one slot of a row (<see cref="KeybindingSlotHelper.EditSlot"/>).</summary>
		private static string EditStoredSlot(RuntimeCVarDefinition definition, string stored, bool isModBinding, int slotIndex, string? newToken)
		{
			GameInput.KeyAction? action = BuiltInActionOf(definition, isModBinding);
			return KeybindingSlotHelper.EditSlot(stored, definition.DefaultValue, isModBinding,
				isModBinding ? KeybindingSlotHelper.ExtractModDefaultHint(definition.Description) : null,
				action is { } a ? a.Bound : null, slotIndex, newToken);
		}

		private void ApplyCapturedSlot(ActiveKeyCapture cap, string? newToken)
		{
			_activeCapture = null;
			string currentRaw = _model.Values.TryGetValue(cap.Definition.Name, out string? v)
				? v
				: cap.Definition.DefaultValue;

			string updated = EditStoredSlot(cap.Definition, currentRaw, cap.IsModBinding, cap.SlotIndex, newToken);

			_model.Values[cap.Definition.Name] = updated;
			_model.Save();
			SettingPresentation meta = SettingMetadata.Classify(cap.Definition);
			UpdateStatusText(newToken is null
				? LauncherText.Format("settings.keys.cleared_slot", cap.SlotIndex + 1, meta.Label)
				: LauncherText.Format("settings.keys.bound", meta.Label, KeybindingSlotHelper.FormatToken(newToken)));
			Rebuild();
		}

		private void BuildKeybindingsTab()
		{
			// Instruction + Reset All Keys header card
			var introRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
			introRow.AddThemeConstantOverride("separation", LauncherTokens.Sp2);
			_list.AddChild(introRow);

			Label hint = MakeLabel(LauncherText.Get("settings.keys.hint"));
			hint.SizeFlagsHorizontal = SizeFlags.ExpandFill;
			hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
			hint.AddThemeFontSizeOverride("font_size", Math.Max(11, _fontSize - 3));
			hint.AddThemeColorOverride("font_color", LauncherTokens.SepiaInk);
			introRow.AddChild(hint);

			var resetAllKeysBtn = new Button { Text = LauncherText.Get("settings.keys.reset_all_button") };
			StyleCompactButton(resetAllKeysBtn);
			resetAllKeysBtn.SizeFlagsVertical = SizeFlags.ShrinkCenter;
			resetAllKeysBtn.Pressed += () =>
			{
				CancelKeyCapture();
				_model.ResetTabToDefaults(SettingsTab.Keybindings);
				UpdateStatusText(LauncherText.Get("settings.keys.reset_all_done"));
				Rebuild();
			};
			introRow.AddChild(resetAllKeysBtn);

			(var essential, var advanced) = _model.BuildTabSections(SettingsTab.Keybindings);
			foreach ((string section, List<RuntimeCVarDefinition> rows) in essential.Concat(advanced))
			{
				VBoxContainer card = BuildSectionCard(LauncherText.Section(section));
				foreach (RuntimeCVarDefinition def in rows)
				{
					AddKeybindingRowForDefinition(card, def);
				}

				_list.AddChild(card);
			}
		}

		internal void AddKeybindingRowForDefinition(VBoxContainer parent, RuntimeCVarDefinition definition)
		{
			SettingPresentation meta = SettingMetadata.Classify(definition);
			bool isModBinding = definition.Category.StartsWith(RuntimeCVarsGodot.ControlsCategory + ": ", StringComparison.Ordinal);

			string stored = _model.Values.TryGetValue(definition.Name, out string? val)
				? val
				: definition.DefaultValue;

			GameInput.KeyAction? builtInAction = BuiltInActionOf(definition, isModBinding);

			bool isModified = builtInAction is { } kaCheck
				? !kaCheck.IsDefault(stored)
				: !string.IsNullOrEmpty(stored.Trim());

			List<string> tokens = DisplayTokensOf(definition, stored, isModBinding);

			string primaryCaption = tokens.Count > 0 ? KeybindingSlotHelper.FormatToken(tokens[0]) : "\u2014";
			string secondaryCaption = tokens.Count > 1 ? KeybindingSlotHelper.FormatToken(tokens[1]) : "\u2014";
			if (tokens.Count > 2)
			{
				secondaryCaption += $" (+{tokens.Count - 2})";
			}

			var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
			row.AddThemeConstantOverride("separation", 5);
			parent.AddChild(row);

			string tooltip = SettingHelpText.ForKeybinding(definition, meta);
			row.AddChild(BuildSettingLabelColumn(
				meta.Label,
				tooltip,
				0,
				MakeOwnerTitleBadge(definition.OwnerTitle)));
			row.AddChild(MakeInfoIcon(definition.Name, tooltip));

			string defaultHint = isModBinding
				? (KeybindingSlotHelper.ExtractModDefaultHint(definition.Description) ?? LauncherText.Get("settings.keys.mod_default"))
				: definition.DefaultValue;
			Button resetBtn = BuildInlineResetButton(isModified, () =>
			{
				CancelKeyCapture();
				_model.Values[definition.Name] = definition.DefaultValue;
				_model.Save();
				UpdateStatusText(LauncherText.Format("settings.keys.reset_one", meta.Label, defaultHint));
				Rebuild();
			}, defaultHint);
			row.AddChild(resetBtn);

			var slotGroup = new HBoxContainer
			{
				CustomMinimumSize = new Vector2(ControlColumnWidth, 0),
				SizeFlagsVertical = SizeFlags.ShrinkCenter,
			};
			slotGroup.AddThemeConstantOverride("separation", LauncherScale.Px(6));
			slotGroup.AddChild(BuildSlotButton(definition, 0, primaryCaption, isModBinding, meta.Label));
			slotGroup.AddChild(BuildSlotButton(definition, 1, secondaryCaption, isModBinding, meta.Label));
			row.AddChild(slotGroup);
			Explain(definition.Name, row, () => new SettingBrief(
				meta.Label, RuntimeSettingsModel.FormatDescription(definition), LauncherText.Get("settings.keys.details"), string.Empty));
		}

		private Button BuildSlotButton(
			RuntimeCVarDefinition definition,
			int slotIndex,
			string caption,
			bool isModBinding,
			string actionLabel)
		{
			bool empty = caption == "\u2014";
			var btn = new Button
			{
				Text = caption,
				ClipText = true,
				SizeFlagsHorizontal = SizeFlags.ExpandFill,
				CustomMinimumSize = new Vector2(LauncherScale.Px(76), 0),
				SizeFlagsVertical = SizeFlags.ShrinkCenter,
				TooltipText = LauncherText.Format(
					"settings.keys.slot_tooltip",
					actionLabel,
					slotIndex == 0 ? LauncherText.Get("settings.keys.primary") : LauncherText.Get("settings.keys.secondary")),
			};
			Apply(btn);
			btn.AddThemeFontSizeOverride("font_size", Math.Max(11, _fontSize - 3));
			StyleKeySlotButton(btn, capturing: false, empty: empty);

			btn.GuiInput += @event =>
			{
				if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right } &&
				    _activeCapture is null)
				{
					btn.AcceptEvent();
					string currentRaw = _model.Values.TryGetValue(definition.Name, out string? v)
						? v
						: definition.DefaultValue;
					_model.Values[definition.Name] = EditStoredSlot(definition, currentRaw, isModBinding, slotIndex, null);
					_model.Save();
					UpdateStatusText(LauncherText.Format(slotIndex == 0 ? "settings.keys.cleared_primary" : "settings.keys.cleared_secondary", actionLabel));
					Rebuild();
				}
			};

			btn.Pressed += () =>
			{
				if (_activeCapture is { } existing && ReferenceEquals(existing.TargetButton, btn))
				{
					return;
				}

				CancelKeyCapture();
				btn.Text = LauncherText.Get("settings.keys.press_key");
				StyleKeySlotButton(btn, capturing: true, empty: false);
				_activeCapture = new ActiveKeyCapture(definition, slotIndex, btn, caption, isModBinding);
				UpdateStatusText(LauncherText.Format("settings.keys.listening", actionLabel));
			};

			return btn;
		}

		private void StyleKeySlotButton(Button button, bool capturing, bool empty)
		{
			var normal = new StyleBoxFlat
			{
				BgColor = capturing
					? LauncherTokens.Emerald
					: empty
						? new Color(LauncherTokens.Parchment, 0.55f)
						: LauncherTokens.ParchmentLit,
				BorderColor = capturing
					? LauncherTokens.GoldBright
					: new Color(LauncherTokens.Gold, empty ? 0.30f : 0.60f),
				CornerRadiusBottomLeft = LauncherTokens.RadiusSm,
				CornerRadiusBottomRight = LauncherTokens.RadiusSm,
				CornerRadiusTopLeft = LauncherTokens.RadiusSm,
				CornerRadiusTopRight = LauncherTokens.RadiusSm,
				ContentMarginLeft = 6,
				ContentMarginRight = 6,
				ContentMarginTop = 3,
				ContentMarginBottom = 3,
			};
			normal.SetBorderWidthAll(1);

			var hover = (StyleBoxFlat)normal.Duplicate();
			if (!capturing)
			{
				hover.BorderColor = LauncherTokens.Gold;
				hover.BgColor = LauncherTokens.ParchmentRaised;
			}

			button.AddThemeStyleboxOverride("normal", normal);
			button.AddThemeStyleboxOverride("hover", hover);
			button.AddThemeStyleboxOverride("pressed", hover);
			button.AddThemeStyleboxOverride("focus", hover);

			Color fg = capturing
				? LauncherTokens.Cream
				: empty
					? LauncherTokens.Sepia
					: LauncherTokens.Walnut;
			button.AddThemeColorOverride("font_color", fg);
			button.AddThemeColorOverride("font_hover_color", capturing ? Colors.White : LauncherTokens.Oak);
			button.AddThemeColorOverride("font_pressed_color", fg);
			button.AddThemeColorOverride("font_focus_color", fg);
		}
	}
}
