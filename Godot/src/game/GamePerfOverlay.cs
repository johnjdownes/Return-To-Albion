using System.Collections.Generic;
using System.Text;
using Godot;
using Refii.Core;

namespace Refii.Game;

/// <summary>
/// The live performance readout, toggled with its key (<c>key_perf_overlay</c>, F5 by default): frame
/// rate, frame time, the CPU and GPU clocks and their thermal caps where the platform publishes them,
/// the main thread's own work, the render thread's CPU and GPU time, draw calls, video memory, GC, what DLSS,
/// frame generation and ray tracing do now or why they do nothing (<see cref="Engine_Rtx.StatusNow"/>), and
/// Godot's per-pass GPU split when the engine is capturing it (`gpu_profile = true`).
/// </summary>
/// <remarks>
/// Read only: the phases come from <see cref="Engine_FramePhases"/>, the render times from the
/// viewport's own measurement published by <see cref="Engine_RenderStats"/>, the passes from
/// <see cref="Engine_GpuPasses"/>, the counts from Godot's `Performance` monitors. The text is
/// rebuilt four times a second.
///
/// THREE LAYOUTS (9B-1a AAA-30, <c>perf_overlay_mode</c>): <c>compact</c> is one line, frame rate,
/// frame time and the 1% low; <c>detailed</c> is every reading; <c>graph</c> is the frame time over
/// the last seconds (<see cref="GameDevGraph"/>) with the average, 1% low and 0.1% low frame rates
/// (<see cref="Engine_FrameTimeStats"/>, every frame while it shows). It stands in the corner
/// <c>perf_overlay_corner</c> names, inside the display's safe area. Both apply at once.
///
/// For watching, not capture: RenderDoc's layer costs most of the render thread while attached.
/// </remarks>
public partial class GamePerfOverlay : CanvasLayer
{
	/// <summary>The layout's setting.</summary>
	public const string ModeKey = "perf_overlay_mode";

	/// <summary>The corner's setting.</summary>
	public const string CornerKey = "perf_overlay_corner";

	public const string Compact = "compact";
	public const string Detailed = "detailed";
	public const string Graph = "graph";

	public const string TopLeft = "top_left";
	public const string TopRight = "top_right";
	public const string BottomLeft = "bottom_left";
	public const string BottomRight = "bottom_right";

	private const double RefreshSeconds = 0.25;

	private Label? _label;
	private PanelContainer? _panel;
	private GameDevGraph? _graph;
	private double _sinceRefresh;
	private string _mode = Detailed;
	private string _corner = TopLeft;
	private System.Action<string, string>? _onConfigChanged;
	private readonly Engine_FrameTimeStats _stats = new();

	/// <summary>The panel's distance from the usable screen's corner, in canvas units.</summary>
	private static readonly Vector2 Inset = new(12, 12);
	private bool _measuring;
	private readonly StringBuilder _text = new(768);

	private const int FontSize = 15, OutlineSize = 3;
	private static readonly Vector2 GraphSize = new(420, 140);
	private float _scale = 1f;

	/// <summary>A stored layout as one of the three; anything else is <see cref="Detailed"/>.</summary>
	public static string ModeOf(string? stored) => (stored ?? string.Empty).Trim().Trim('"').ToLowerInvariant() switch
	{
		Compact => Compact,
		Graph => Graph,
		_ => Detailed,
	};

	/// <summary>A stored corner as one of the four; anything else is <see cref="TopLeft"/>.</summary>
	public static string CornerOf(string? stored) => (stored ?? string.Empty).Trim().Trim('"').ToLowerInvariant() switch
	{
		TopRight => TopRight,
		BottomLeft => BottomLeft,
		BottomRight => BottomRight,
		_ => TopLeft,
	};

	public override void _Ready()
	{
		Layer = 128;
		ProcessMode = ProcessModeEnum.Always;

		var panel = new PanelContainer
		{
			Position = Inset,
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};
		_panel = panel;
		var style = new StyleBoxFlat
		{
			BgColor = new Color(0, 0, 0, 0.6f),
			ContentMarginLeft = 10, ContentMarginRight = 10,
			ContentMarginTop = 6, ContentMarginBottom = 6,
		};
		style.SetCornerRadiusAll(4);
		panel.AddThemeStyleboxOverride("panel", style);

		_label = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
		GameOverlayScale.Size(_label, FontSize, OutlineSize, _scale);
		_label.AddThemeColorOverride("font_color", new Color(0.92f, 0.95f, 0.92f));
		_label.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.9f));
		var column = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
		column.AddChild(_label);
		_graph = new GameDevGraph
		{
			MouseFilter = Control.MouseFilterEnum.Ignore,
			CustomMinimumSize = GraphSize,
			Visible = false,
		};
		_graph.Lines.Add(new GameDevGraph.Series { Name = "frame", Colour = new Color(0.55f, 0.9f, 0.55f) });
		_graph.Lines.Add(new GameDevGraph.Series { Name = "1% low", Colour = new Color(1f, 0.8f, 0.35f) });
		_graph.Lines.Add(new GameDevGraph.Series { Name = "0.1% low", Colour = new Color(1f, 0.45f, 0.4f) });
		column.AddChild(_graph);
		panel.AddChild(column);
		AddChild(panel);

		IReadOnlyDictionary<string, string> config = Engine_RefiiConfig.Read(out _);
		Visible = Engine_RefiiConfig.Bool(config, "perf_overlay", false);
		ReadLayout(config);
		_onConfigChanged = (name, _) =>
		{
			if (name is ModeKey or CornerKey)
			{
				CallDeferred(MethodName.RefreshLayout);
			}
		};
		Engine_RefiiConfig.OnConfigChanged += _onConfigChanged;
	}

	public override void _ExitTree()
	{
		if (_onConfigChanged is not null)
		{
			Engine_RefiiConfig.OnConfigChanged -= _onConfigChanged;
			_onConfigChanged = null;
		}
	}

	public override void _Input(InputEvent @event)
	{
		if (GameInput.Pressed(GameInput.PerfOverlayAction, @event))
		{
			Toggle();
			GetViewport().SetInputAsHandled();
		}
	}

	/// <summary>Takes the layout and corner from the settings now in force (a save in game says so).</summary>
	private void RefreshLayout() => ReadLayout(Engine_RefiiConfig.Read(out _));

	private void ReadLayout(IReadOnlyDictionary<string, string> config)
	{
		_mode = ModeOf(Engine_RefiiConfig.String(config, ModeKey, Detailed));
		_corner = CornerOf(Engine_RefiiConfig.String(config, CornerKey, TopLeft));
		if (_graph is not null)
		{
			_graph.Visible = _mode == Graph;
		}

		_sinceRefresh = RefreshSeconds;
	}

	/// <summary>Toggles the existing readout from a keyboard or Android diagnostic button.</summary>
	public void Toggle()
	{
		Visible = !Visible;
		_sinceRefresh = RefreshSeconds;
		_stats.Clear();
		PlaceInSafeArea(GetViewport());
	}

	public override void _Process(double delta)
	{
		if (!Visible || _label is null)
		{
			return;
		}

		Viewport viewport = GetViewport();
		if (!_measuring)
		{
			Engine_RenderStats.Track(viewport);
			_measuring = true;
		}

		_stats.Add(delta * 1000.0);
		if (_mode == Graph && _graph is not null)
		{
			_graph.Push((float)(delta * 1000.0), (float)_stats.PercentileMs(99.0), (float)_stats.PercentileMs(99.9));
		}

		_sinceRefresh += delta;
		if (_sinceRefresh < RefreshSeconds)
		{
			return;
		}

		_sinceRefresh = 0.0;
		_label.Text = _mode switch
		{
			Compact => CompactLine(_stats),
			Graph => LowsLine(_stats),
			_ => Compose(viewport),
		};
		float scale = GameOverlayScale.For(viewport.GetVisibleRect().Size.Y);
		if (scale != _scale)
		{
			_scale = scale;
			GameOverlayScale.Size(_label, FontSize, OutlineSize, scale);
			_graph!.CustomMinimumSize = GraphSize * scale;
			_graph.TextScale = scale;
		}

		_panel!.ResetSize();
		PlaceInSafeArea(viewport);
	}

	/// <summary>The compact layout's one line: frame rate, frame time and the 1% low.</summary>
	public static string CompactLine(Engine_FrameTimeStats stats) => stats.Count == 0
		? "-- fps"
		: string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0} fps   {1:0.0} ms   1% low {2:0}",
			stats.AverageFps(), stats.AverageMs(), stats.OnePercentLowFps());

	/// <summary>The graph layout's heading: the average frame rate and its 1% and 0.1% lows.</summary>
	public static string LowsLine(Engine_FrameTimeStats stats) => stats.Count == 0
		? "-- fps"
		: string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0} fps avg   1% low {1:0}   0.1% low {2:0}",
			stats.AverageFps(), stats.OnePercentLowFps(), stats.PointOnePercentLowFps());

	/// <summary>
	/// Keeps the panel inside the display's safe area: a phone's camera cutout sits in the top-left
	/// corner in one landscape orientation and moves to the other side when the phone is turned
	/// round, so the area is read again at every refresh. The safe area is in screen pixels; the
	/// panel lives on the stretched canvas, so it is scaled into canvas units first. A screen with no
	/// cutout reports the whole window and the panel stays where it always was.
	/// </summary>
	private void PlaceInSafeArea(Viewport viewport)
	{
		if (_panel is null)
		{
			return;
		}

		Rect2I safe = DisplayServer.GetDisplaySafeArea();
		Vector2I window = DisplayServer.WindowGetSize();
		Vector2 canvas = viewport.GetVisibleRect().Size;
		if (window.X <= 0 || window.Y <= 0)
		{
			_panel.Position = CornerPosition(_corner, _panel.Size, canvas, Vector2.Zero, Vector2.Zero);
			return;
		}

		var windowRect = new Rect2I(DisplayServer.WindowGetPosition(), window);
		Vector2I near = SafeAreaOffset(safe, windowRect);
		Vector2I far = SafeAreaFarOffset(safe, windowRect);
		var toCanvas = new Vector2(canvas.X / window.X, canvas.Y / window.Y);
		_panel.Position = CornerPosition(_corner, _panel.Size, canvas,
			new Vector2(near.X * toCanvas.X, near.Y * toCanvas.Y), new Vector2(far.X * toCanvas.X, far.Y * toCanvas.Y));
	}

	/// <summary>
	/// The panel's position for <paramref name="corner"/>: <see cref="Inset"/> in from that corner of the
	/// canvas, inside the safe area's near (top-left) and far (bottom-right) margins.
	/// </summary>
	public static Vector2 CornerPosition(string corner, Vector2 panel, Vector2 canvas, Vector2 near, Vector2 far)
	{
		bool right = corner is TopRight or BottomRight;
		bool bottom = corner is BottomLeft or BottomRight;
		float x = right ? canvas.X - far.X - Inset.X - panel.X : near.X + Inset.X;
		float y = bottom ? canvas.Y - far.Y - Inset.Y - panel.Y : near.Y + Inset.Y;
		return new Vector2(Mathf.Max(0f, x), Mathf.Max(0f, y));
	}

	/// <summary>
	/// How far in from the window's bottom-right corner the safe area ends, in screen pixels: the far
	/// side of <see cref="SafeAreaOffset"/>, by the same rule (only the part the window shows counts).
	/// </summary>
	internal static Vector2I SafeAreaFarOffset(Rect2I safe, Rect2I window)
	{
		if (safe.Size.X <= 0 || safe.Size.Y <= 0 || window.Size.X <= 0 || window.Size.Y <= 0)
		{
			return Vector2I.Zero;
		}

		Rect2I shown = window.Intersection(safe);
		if (shown.Size.X <= 0 || shown.Size.Y <= 0)
		{
			return Vector2I.Zero;
		}

		return window.End - shown.End;
	}

	/// <summary>
	/// How far into the window the safe area starts, in screen pixels. Both rectangles are in the
	/// desktop's coordinates, which on a phone start at the window's corner and on a desktop with
	/// several monitors do not: there the safe area is the primary screen's usable rectangle, at
	/// (2560, 1440) when that screen sits right of and below another, and taken as it is it put
	/// the panel outside the window. Only the part of the safe area the window shows counts, so a
	/// window on another screen, or one smaller than the area, keeps the panel at its corner.
	/// </summary>
	internal static Vector2I SafeAreaOffset(Rect2I safe, Rect2I window)
	{
		if (safe.Size.X <= 0 || safe.Size.Y <= 0 || window.Size.X <= 0 || window.Size.Y <= 0)
		{
			return Vector2I.Zero;
		}

		Rect2I shown = window.Intersection(safe);
		if (shown.Size.X <= 0 || shown.Size.Y <= 0)
		{
			return Vector2I.Zero;
		}

		return shown.Position - window.Position;
	}

	/// <summary>Formats measured performance and the platform goal independently of presentation caps.</summary>
	private string Compose(Viewport viewport)
	{
		(double frameMs, double framePeak) = Engine_FramePhases.Get("frame_total");
		(double processMs, _) = Engine_FramePhases.Get("process_total");
		(double waitMs, _) = Engine_FramePhases.Get("draw");
		(double entitiesMs, _) = Engine_FramePhases.Get("ent.loop");

		// Read off the render thread's published sample, never the server: a getter from here
		// would block on the whole render queue (Engine_RenderStats).
		Engine_RenderStats.Sample render = Engine_RenderStats.Of(viewport);
		double renderCpu = render.CpuMs + RenderingServer.GetFrameSetupTimeCpu();
		double renderGpu = render.GpuMs;

		double fps = Engine.GetFramesPerSecond();
		double drawCalls = Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
		double primitives = Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame);
		double vram = Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / 1048576.0;
		double assetVram = (Performance.GetMonitor(Performance.Monitor.RenderTextureMemUsed) +
			Performance.GetMonitor(Performance.Monitor.RenderBufferMemUsed)) / 1048576.0;

		_text.Clear();
		if (GameWhereabouts.Current is { } place)
		{
			_text.Append(place.DisplayName).Append('\n');
		}

		_text.Append($"{fps:0} fps   {frameMs:0.0} ms  (peak {framePeak:0})\n");
		if (_stats.Count != 0)
		{
			_text.Append($"1% low {_stats.OnePercentLowFps():0} fps   0.1% low {_stats.PointOnePercentLowFps():0} fps\n");
		}

		// The clocks the frame rate was made at: a warm phone runs at a fraction of them.
		foreach (string line in Engine_DeviceClocks.Format(Engine_DeviceClocks.Read()))
		{
			_text.Append(line).Append('\n');
		}
		_text.Append($"main  {processMs:0.0} ms   entities {entitiesMs:0.0}   waiting on render {waitMs:0.0}\n");
		_text.Append($"render cpu {renderCpu:0.0} ms   gpu {renderGpu:0.0} ms   ");
		_text.Append(Bound(processMs, renderCpu, renderGpu)).Append('\n');
		_text.Append($"draws {drawCalls:0}   prims {primitives / 1e6:0.0} M   vram {vram / 1024.0:0.00} GB (assets {assetVram / 1024.0:0.00})\n");
		_text.Append($"gc gen2 {System.GC.CollectionCount(2)}   pause {System.GC.GetTotalPauseDuration().TotalMilliseconds / 1000.0:0.0} s total");

		foreach (string line in Engine_Rtx.StatusNow())
		{
			_text.Append('\n').Append(line);
		}

		if (Engine_GpuPasses.Available &&
			Engine_GpuPasses.Report().TryGetValue("passes", out object? value) &&
			value is List<Dictionary<string, object?>> passes)
		{
			var top = new List<(string Name, double Ms)>();
			foreach (Dictionary<string, object?> pass in passes)
			{
				if (pass["pass"] is string name && name != "total" && pass["avgMs"] is double ms && ms >= 0.2)
				{
					top.Add((name, ms));
				}
			}

			top.Sort((a, b) => b.Ms.CompareTo(a.Ms));
			_text.Append($"\ngpu passes (total {Engine_GpuPasses.LastTotalMs:0.0} ms)");
			for (int i = 0; i < top.Count && i < 6; ++i)
			{
				_text.Append($"\n  {top[i].Ms,5:0.0}  {top[i].Name}");
			}
		}
		else
		{
			_text.Append("\ngpu passes: set gpu_profile = true");
		}

		return _text.ToString();
	}

	/// <summary>Which wall the frame is standing on right now, by the largest of the three.</summary>
	private static string Bound(double main, double renderCpu, double gpu)
	{
		if (gpu >= renderCpu && gpu >= main)
		{
			return "[GPU-bound]";
		}

		return renderCpu >= main ? "[render-thread-bound]" : "[main-thread-bound]";
	}
}
