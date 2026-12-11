using Godot;

namespace Refii.Ui;

/// <summary>
/// The HDR calibration's test patterns (<see cref="Engine_UiHdrCalibration"/>), drawn above the game
/// and the menus while the calibration page is the open page, in a panel on the right of the screen.
/// </summary>
/// <remarks>
/// <para>WHILE IT SHOWS, the window is set up for measuring: HDR 2D on, so canvas values above 1.0
/// reach the swap chain; the window's peak at <see cref="Engine_UiHdrCalibration.SurroundNits"/>, so
/// Godot does not clip the patterns before the display does; and its white at the pending paper
/// white, so the player sees the row's effect as it moves.</para>
/// <para>WHEN IT HIDES (A saved, or B left), the window gets back what it had: HDR 2D as it stood,
/// and the stored peak and white (or the display's and the OS's, where they are 0). A save also tells
/// the game, whose HDR listener applies the new values.</para>
/// <para>One node, made when the page is read and freed a frame after the page closes.</para>
/// </remarks>
public partial class Engine_UiHdrCalibrationOverlay : CanvasLayer
{
	/// <summary>Above the menus (the perf overlay is 128, the dev menu 127).</summary>
	public const int OverlayLayer = 125;

	private static Engine_UiHdrCalibrationOverlay? _instance;

	private Patterns? _patterns;
	private bool _shown;
	private bool _hdr2DBefore;

	/// <summary>The overlay while one exists (tests).</summary>
	internal static Engine_UiHdrCalibrationOverlay? Instance => _instance;

	/// <summary>Whether the window is drawing HDR now; false outside a game window (tests, tools).</summary>
	public static bool HdrActive { get; private set; }

	/// <summary>Makes the overlay if there is none and a scene tree to put it in.</summary>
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

		_instance = new Engine_UiHdrCalibrationOverlay { Name = "HdrCalibration", Layer = OverlayLayer, Visible = false };
		tree.Root.CallDeferred(Node.MethodName.AddChild, _instance);
	}

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		_patterns = new Patterns { MouseFilter = Control.MouseFilterEnum.Ignore };
		_patterns.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		AddChild(_patterns);
	}

	public override void _Process(double delta)
	{
		const int Main = (int)DisplayServer.MainWindowId;
		HdrActive = DisplayServer.WindowIsHdrOutputEnabled(Main);
		bool open = ReferenceEquals(Engine_UiHostOptionsPage.Current, Engine_UiHdrCalibration.Page);
		if (open && !_shown)
		{
			Begin();
		}
		else if (!open && _shown)
		{
			End();
		}
		else if (!open)
		{
			Retire();
			return;
		}

		if (_shown && _patterns is not null)
		{
			(float peak, float paper) = Engine_UiHdrCalibration.Page.Pending();
			if (HdrActive && !Mathf.IsEqualApprox(DisplayServer.WindowGetHdrOutputReferenceLuminance(Main), paper))
			{
				DisplayServer.WindowSetHdrOutputReferenceLuminance(paper, Main);
			}

			_patterns.Set(peak, paper);
		}
	}

	private void Begin()
	{
		const int Main = (int)DisplayServer.MainWindowId;
		_shown = true;
		Visible = true;
		Window root = GetTree().Root;
		_hdr2DBefore = root.UseHdr2D;
		if (HdrActive)
		{
			root.UseHdr2D = true;
			DisplayServer.WindowSetHdrOutputMaxLuminance(Engine_UiHdrCalibration.SurroundNits, Main);
		}
	}

	private void End()
	{
		const int Main = (int)DisplayServer.MainWindowId;
		_shown = false;
		Visible = false;
		GetTree().Root.UseHdr2D = _hdr2DBefore;
		if (HdrActive)
		{
			var values = Refii.Core.Engine_RefiiConfig.Read(out _);
			float peak = Refii.Core.Engine_RefiiConfig.Float(values, Engine_UiHdrCalibration.PeakKey, 0f);
			float paper = Refii.Core.Engine_RefiiConfig.Float(values, Engine_UiHdrCalibration.PaperKey, 0f);
			// -1 hands the value back to the display (peak) or the OS (white).
			DisplayServer.WindowSetHdrOutputMaxLuminance(peak > 0f ? peak : -1f, Main);
			DisplayServer.WindowSetHdrOutputReferenceLuminance(paper > 0f ? paper : -1f, Main);
		}
	}

	private void Retire()
	{
		if (ReferenceEquals(_instance, this))
		{
			_instance = null;
		}

		QueueFree();
	}

	/// <summary>The panel: the peak square and its sun, the white square and grey card, and the black strip.</summary>
	private sealed partial class Patterns : Control
	{
		private float _peak = Engine_UiHdrCalibration.PeakStart;
		private float _paper = Engine_UiHdrCalibration.PaperStart;

		public void Set(float peak, float paper)
		{
			if (!Mathf.IsEqualApprox(peak, _peak) || !Mathf.IsEqualApprox(paper, _paper))
			{
				_peak = peak;
				_paper = paper;
				QueueRedraw();
			}
		}

		public override void _Draw()
		{
			Vector2 size = GetViewportRect().Size;
			float width = size.X * 0.34f;
			float left = size.X - width - size.X * 0.03f;
			float top = size.Y * 0.1f;
			float height = size.Y * 0.8f;
			DrawRect(new Rect2(left, top, width, height), Colors.Black);

			float pad = width * 0.08f;
			float block = Mathf.Min(width - 2 * pad, height * 0.3f);
			float x = left + (width - block) / 2f;

			// Peak: the clipped surround and the sun at the pending peak.
			float surround = Engine_UiHdrCalibration.SurroundValue(_paper);
			float sun = Engine_UiHdrCalibration.SunValue(_peak, _paper);
			var peakRect = new Rect2(x, top + pad, block, block);
			DrawRect(peakRect, new Color(surround, surround, surround));
			DrawCircle(peakRect.GetCenter(), block * 0.18f, new Color(sun, sun, sun));

			// Paper white: the white square and the grey card.
			float paperTop = peakRect.End.Y + pad;
			float half = (block - pad / 2f) / 2f;
			DrawRect(new Rect2(x, paperTop, half, half), new Color(1f, 1f, 1f));
			float grey = Engine_UiHdrCalibration.GreyCard;
			DrawRect(new Rect2(x + half + pad / 2f, paperTop, half, half), new Color(grey, grey, grey));

			// Black: the near-black steps on black.
			float blackTop = paperTop + half + pad;
			int steps = Engine_UiHdrCalibration.BlackSteps.Length;
			float cell = block / steps;
			for (int i = 0; i < steps; ++i)
			{
				float value = Engine_UiHdrCalibration.BlackValue(i);
				DrawRect(new Rect2(x + i * cell + cell * 0.1f, blackTop, cell * 0.8f, cell * 0.8f), new Color(value, value, value));
			}
		}
	}
}
