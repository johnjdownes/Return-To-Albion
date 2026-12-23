using Godot;
using Refii.Core;

namespace Refii.Ui;

/// <summary>
/// THE COLOUR-BLIND CORRECTION (colorblind_mode, colorblind_strength): one full-screen pass over what
/// the window shows, game and HUD and menus alike, with the matrix
/// <see cref="Engine_Accessibility.ColorblindMatrix"/> gives.
/// </summary>
/// <remarks>
/// <para>ONE PASS FOR BOTH LOOKS. It reads the finished picture (Godot's screen texture), after
/// whichever chain drew it, Modern or Classic, so neither pipeline is touched and the two never mix.
/// Below the developer overlays and the HDR calibration patterns, which must show true colours.</para>
/// <para>OFF COSTS NOTHING: the layer is hidden, and no screen copy is made.</para>
/// </remarks>
public partial class Engine_ColorblindFilter : CanvasLayer
{
	/// <summary>Above the game's menus and HUD; below the HDR calibration (125), dev menu (127) and perf overlay (128).</summary>
	public const int FilterLayer = 120;

	private const string ShaderPath = "res://src/Engine/ui/colorblind_filter.gdshader";

	private static readonly StringName Row0 = "row0";
	private static readonly StringName Row1 = "row1";
	private static readonly StringName Row2 = "row2";
	private static readonly StringName LinearInput = "linear_input";

	private static Engine_ColorblindFilter? _instance;

	private ColorRect? _rect;
	private ShaderMaterial? _material;
	private int _generation = -1;
	private bool _linear;

	/// <summary>The filter while one exists (tests).</summary>
	internal static Engine_ColorblindFilter? Instance => _instance;

	/// <summary>Makes the filter if there is none and a scene tree to put it in.</summary>
	public static void Ensure()
	{
		if (_instance is not null && IsInstanceValid(_instance))
		{
			return;
		}

		if (Engine.GetMainLoop() is not SceneTree tree || tree.Root is null)
		{
			return;
		}

		_instance = new Engine_ColorblindFilter { Name = "ColorblindFilter", Layer = FilterLayer, Visible = false };
		tree.Root.CallDeferred(Node.MethodName.AddChild, _instance);
	}

	/// <summary>Whether the filter covers the window now.</summary>
	public static bool Active { get; private set; }

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		if (GD.Load<Shader>(ShaderPath) is not { } shader)
		{
			GD.PushError("[accessibility] colour-blind filter shader missing: " + ShaderPath);
			return;
		}

		_material = new ShaderMaterial { Shader = shader };
		_rect = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore, Material = _material };
		_rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		AddChild(_rect);
	}

	public override void _Process(double delta)
	{
		if (_material is null)
		{
			return;
		}

		bool linear = GetViewport()?.UseHdr2D ?? false;
		if (_generation == Engine_Accessibility.Generation && linear == _linear)
		{
			return;
		}

		_generation = Engine_Accessibility.Generation;
		_linear = linear;
		Engine_Accessibility.Settings settings = Engine_Accessibility.Current;
		Basis m = Engine_Accessibility.ColorblindMatrix(settings.ColorblindMode, settings.ColorblindStrength);
		bool on = m != Basis.Identity;
		if (on)
		{
			_material.SetShaderParameter(Row0, m.Row0);
			_material.SetShaderParameter(Row1, m.Row1);
			_material.SetShaderParameter(Row2, m.Row2);
			_material.SetShaderParameter(LinearInput, linear);
		}

		if (Visible != on)
		{
			Visible = on;
			Active = on;
			GD.Print(on
				? $"[accessibility] colour-blind correction on: {settings.ColorblindMode} at {settings.ColorblindStrength:P0}"
				: "[accessibility] colour-blind correction off");
		}
	}

	public override void _ExitTree()
	{
		if (ReferenceEquals(_instance, this))
		{
			_instance = null;
			Active = false;
		}
	}
}
