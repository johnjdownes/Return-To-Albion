using System;
using System.Collections.Generic;
using System.Globalization;
using Refii.Core;
using Refii.Game;
using Refii.Launcher.Core;
using Refii.Text;

namespace Refii.Titles.Fable2;

using Refii.Ui;

/// <summary>
/// THE CONTROLLER STICKS PAGE (Options › Controls): how the sticks feel, the launcher's own settings in
/// game — the responsive camera (<see cref="GameInput.GamepadHostCameraKey"/>, <see cref="Engine_PadHostCamera"/>),
/// each stick's dead zone and the camera's response curve (<see cref="Engine_StickShaping"/>).
/// </summary>
/// <remarks>
/// <para>ONE TABLE with the launcher: the rows read and write the same refii.toml keys through the
/// launcher's own model (<see cref="RuntimeSettingsModel"/>), so a change here is the launcher's change.
/// <see cref="GameInput"/> re-reads its control settings every two seconds, so a commit takes effect
/// in play at once.</para>
/// <para>A dead zone row steps Game Default (stored 0: the guest's own 24% / 27%) then 1..40%; the
/// curve row steps 1.0 (linear, as the console) to 3.0 by 0.1.</para>
/// </remarks>
public sealed class Engine_UiControllerSticksOptions : Engine_UiHostOptionsPage
{
	public const string PageName = "ControllerSticks";
	public const string OpenCommand = "options:controller-sticks";
	public const string TitleKey = "REFII_F2_STICKS_TITLE";

	public const int CameraRow = 0;
	public const int LeftDeadzoneRow = 1;
	public const int RightDeadzoneRow = 2;
	public const int CurveRow = 3;

	/// <summary>The largest dead zone a row offers, in percent (<see cref="Engine_StickShaping.MaxInnerDeadzone"/>).</summary>
	public const int DeadzoneTop = 40;

	/// <summary>The curve row's steps above linear: 1.0 to 3.0 by 0.1.</summary>
	public const int CurveSteps = 20;

	/// <summary>The guest's own dead zones, in whole percent of the stick's travel, as the Game Default captions say them.</summary>
	public static readonly int GuestLeftPercent = (int)Math.Round(Engine_StickShaping.GuestLeftDeadzone * 100.0 / 32767.0);

	public static readonly int GuestRightPercent = (int)Math.Round(Engine_StickShaping.GuestRightDeadzone * 100.0 / 32767.0);

	private static readonly string[] Labels =
	{
		"REFII_F2_STICKS_CAMERA", "REFII_F2_STICKS_LEFT_DEADZONE", "REFII_F2_STICKS_RIGHT_DEADZONE", "REFII_F2_STICKS_CURVE",
	};

	private static readonly string[] Descriptions =
	{
		"REFII_F2_STICKS_CAMERA_DESC", "REFII_F2_STICKS_LEFT_DEADZONE_DESC",
		"REFII_F2_STICKS_RIGHT_DEADZONE_DESC", "REFII_F2_STICKS_CURVE_DESC",
	};

	public static readonly Engine_UiControllerSticksOptions Page = new();

	private RuntimeSettingsModel? _model;
	private int[] _stored = new int[4];

	/// <summary>The page's title in the language in force.</summary>
	public static string PageTitle => Engine_OwnWords.Say(TitleKey);

	public override string Name => PageName;

	public override string Title => PageTitle;

	public override int Count => Labels.Length;

	public override string RowTitle(int row) => row >= 0 && row < Labels.Length ? Engine_OwnWords.Say(Labels[row]) : string.Empty;

	public override string Description(int row) =>
		row >= 0 && row < Descriptions.Length ? Engine_OwnWords.Say(Descriptions[row]) : string.Empty;

	public override int Choices(int row) => row switch
	{
		CameraRow => 2,
		LeftDeadzoneRow or RightDeadzoneRow => DeadzoneTop + 1,
		CurveRow => CurveSteps + 1,
		_ => 1,
	};

	public override string Caption(int row, int index) => row switch
	{
		CameraRow => Engine_OwnWords.Say(index != 0 ? "REFII_DISPLAY_ON" : "REFII_DISPLAY_OFF"),
		LeftDeadzoneRow => DeadzoneCaption(index, GuestLeftPercent),
		RightDeadzoneRow => DeadzoneCaption(index, GuestRightPercent),
		CurveRow => index <= 0
			? Engine_OwnWords.Say("REFII_F2_STICKS_LINEAR")
			: CurveAt(index).ToString("0.0", CultureInfo.InvariantCulture) + "x",
		_ => string.Empty,
	};

	private static string DeadzoneCaption(int index, int guestPercent) =>
		index <= 0
			? Engine_OwnWords.Say("REFII_F2_STICKS_GAME_DEFAULT", guestPercent)
			: index.ToString(CultureInfo.InvariantCulture) + "%";

	/// <summary>The curve a row index stands for.</summary>
	public static double CurveAt(int index) => 1.0 + (Math.Clamp(index, 0, CurveSteps) / 10.0);

	/// <summary>Every row's index for the stored settings <paramref name="values"/> (the launcher's values).</summary>
	public static int[] Indices(IReadOnlyDictionary<string, string> values)
	{
		static int Deadzone(float percent) =>
			percent > 0f && float.IsFinite(percent) ? Math.Clamp((int)Math.Round(percent), 1, DeadzoneTop) : 0;

		float curve = Engine_RefiiConfig.Float(values, GameInput.CameraCurveKey, 1f);
		return new[]
		{
			Engine_RefiiConfig.Bool(values, GameInput.GamepadHostCameraKey, true) ? 1 : 0,
			Deadzone(Engine_RefiiConfig.Float(values, GameInput.LeftDeadzoneKey, 0f)),
			Deadzone(Engine_RefiiConfig.Float(values, GameInput.RightDeadzoneKey, 0f)),
			float.IsFinite(curve) ? Math.Clamp((int)Math.Round((curve - 1.0) * 10.0), 0, CurveSteps) : 0,
		};
	}

	/// <summary>The rows' chosen <paramref name="index"/> as the launcher's values.</summary>
	public static void Store(Func<int, int> index, IDictionary<string, string> values)
	{
		values[GameInput.GamepadHostCameraKey] = index(CameraRow) != 0 ? "true" : "false";
		values[GameInput.LeftDeadzoneKey] = Math.Clamp(index(LeftDeadzoneRow), 0, DeadzoneTop).ToString(CultureInfo.InvariantCulture);
		values[GameInput.RightDeadzoneKey] = Math.Clamp(index(RightDeadzoneRow), 0, DeadzoneTop).ToString(CultureInfo.InvariantCulture);
		values[GameInput.CameraCurveKey] = CurveAt(index(CurveRow)).ToString("0.0", CultureInfo.InvariantCulture);
	}

	/// <summary>Reads the launcher's settings afresh and answers each row's stored index.</summary>
	public override int[] Read()
	{
		_model = new RuntimeSettingsModel();
		_model.Initialize();
		_stored = Indices(_model.Values);
		return (int[])_stored.Clone();
	}

	/// <summary>A: the rows into the launcher's model and saved by it; play rereads them at once.</summary>
	public override bool Commit(Func<int, int> index)
	{
		if (_model is null)
		{
			Read();
		}

		bool differs = false;
		for (int row = 0; row < _stored.Length; row++)
		{
			differs |= index(row) != _stored[row];
		}

		if (_model is null || !differs)
		{
			return true;
		}

		var values = new Dictionary<string, string>(StringComparer.Ordinal);
		Store(index, values);
		foreach ((string key, string value) in values)
		{
			_model.Values[key] = value;
		}

		_model.Save();
		Refii.Core.Engine_RefiiConfig.NotifySaved(values);
		Godot.GD.Print($"[controller-sticks] {_model.StatusMessage}: {string.Join(", ", values)}");
		// Play takes the new sticks at once, not at the next two-second settings read.
		GameInput.RereadControlSettings();
		Read();
		return true;
	}
}
