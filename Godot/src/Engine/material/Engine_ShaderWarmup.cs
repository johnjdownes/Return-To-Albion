using System.Collections.Generic;
using Godot;

namespace Refii.Models;

/// <summary>
/// The shader-preparation screen: compiles every pipeline BEFORE the guest boots.
///
/// Editing any .gdshader invalidates the Vulkan pipeline cache, and Godot compiles a
/// pipeline synchronously on the main thread the first time a material is drawn. The host's
/// 30 Hz step pump lives on that thread, so a first run after a shader edit stalls it for
/// seconds at a time — during exactly the boot window where the guest loses wake races it
/// normally wins, which is how "shader edit" became "cannot get in game" five runs straight.
///
/// So the storm is paid up front, behind a visible screen, while the asset mount runs on its
/// worker: every shader in the tree is drawn for real — spatial ones on a full-attribute mesh
/// under a shadow-casting light, canvas ones as a quad, sky ones as the warm viewport's sky —
/// and only when the last one has rendered does <see cref="Done"/> release the guest boot.
/// The game child never exits cleanly (GameExit.EndChildProcess hard-exits past Godot's teardown),
/// so the pipeline cache persists only through Godot's chunked saves, kept small on every platform
/// in project.godot (`pipeline_cache/save_chunk_size_mb`). Whatever a run did not save, the next
/// one warms again behind the same screen instead of starving the pump.
/// </summary>
public partial class Engine_ShaderWarmup : Node
{
	public const string ShaderRoot = "res://src/Engine";

	/// <summary>Shaders drawn per frame. Each first draw compiles; more per frame means a
	/// longer hitch between progress updates, fewer means a longer total wall time.</summary>
	public const int PerFrame = 3;

	/// <summary>Frames the finished set stays alive so every queued draw actually lands.</summary>
	public const int SettleFrames = 3;

	public static bool Done { get; private set; }

	public const string MenuMusicPath = "audio/music/menu_interlude.wav";

	private static bool _begun;

	private static Engine_ShaderWarmup? _instance;

	private readonly List<string> _paths = new();
	// Shaders the game builds in code (the FX_HARD particle builds, spell recipe glow, magic-circle
	// motes, the UI glint quad): no file scan finds them, so each is named here and made lazily.
	private readonly List<(string Name, System.Func<Shader?> Make)> _built = new();
	private int Total => _paths.Count + _built.Count;
	private int _next;
	private bool _batchShown;
	private int _settle = SettleFrames;
	private ulong _startedMs;

	private AudioStreamPlayer? _musicPlayer;
	private bool _musicRequested;
	private bool _shutDown;
	private string _gameDirectory = string.Empty;
	private System.Threading.CancellationTokenSource? _musicCancel;

	private SubViewport _viewport = null!;
	private Node3D _spatialRoot = null!;
	private Camera3D _camera = null!;
	private CanvasLayer _screen = null!;
	private Control _canvasRoot = null!;
	private Label _label = null!;
	private SpinnerArc? _spinner;
	// AAA-07: the step's bar and the Skip offer (a background sweep only; see Engine_WarmupProgress).
	private ProgressStrip? _bar;
	private Button? _skip;
	private Label? _skipNote;
	private System.Action? _onSkip;
	// The shader step's own tracker: progress and time left while the pipelines compile.
	private readonly Refii.Core.Engine_WarmupProgress _shaderProgress = Refii.Core.Engine_WarmupProgress.OnWallClock();
	private ArrayMesh _mesh = null!;
	private QuadMesh _quadMesh = null!;
	private ArrayMesh _uiIconQuadMesh = null!;
	private ArrayMesh _uiTextMesh = null!;
	private ArrayMesh _uiTextUv2Mesh = null!;

	/// <summary>Fable's gold — the loading screen's lettering and seal tone.</summary>
	private static readonly Color Gold = new(0.78f, 0.63f, 0.35f);

	private static readonly Color GoldDim = new(0.45f, 0.35f, 0.18f);

	public static void Begin(Node parent, string? gameDirectory = null)
	{
		if (Done || _begun)
		{
			return;
		}

		_begun = true;

		bool enabled = true;
		try
		{
			enabled = Refii.Core.Engine_RefiiConfig.Bool(
				Refii.Core.Engine_RefiiConfig.Read(out _), "shader_warmup_enabled", true);
		}
		catch (System.Exception)
		{
		}

		if (!enabled)
		{
			Done = true;
			return;
		}

		_instance = new Engine_ShaderWarmup
		{
			Name = "ShaderWarmup",
			_gameDirectory = gameDirectory ?? string.Empty,
		};
		parent.AddChild(_instance);
	}

	/// <summary>Status line while the guest itself boots, after the compiles are done.</summary>
	public static void SetStatus(string text)
	{
		if (_instance is { } warm && IsInstanceValid(warm) && warm._label is not null)
		{
			warm._label.Text = text;
		}
	}

	/// <summary>
	/// The bar under the status line (AAA-07): <paramref name="fraction"/> 0..1 of the current step, or
	/// below 0 to hide it.
	/// </summary>
	public static void SetProgress(double fraction)
	{
		if (_instance is { } warm && IsInstanceValid(warm) && warm._bar is { } bar && IsInstanceValid(bar))
		{
			bar.Visible = fraction >= 0.0;
			bar.Fraction = (float)System.Math.Clamp(fraction, 0.0, 1.0);
			bar.QueueRedraw();
		}
	}

	/// <summary>
	/// Offers Skip on the screen (AAA-07) with <paramref name="text"/> on the button and
	/// <paramref name="note"/> beside it; <paramref name="onSkip"/> runs once, on the main thread, when it
	/// is pressed (mouse, Enter, or the pad's confirm: the button takes focus). A null
	/// <paramref name="onSkip"/> withdraws the offer.
	/// </summary>
	public static void OfferSkip(string text, string note, System.Action? onSkip)
	{
		if (_instance is not { } warm || !IsInstanceValid(warm) || warm._skip is not { } skip || !IsInstanceValid(skip))
		{
			return;
		}

		warm._onSkip = onSkip;
		bool shown = onSkip is not null;
		if (shown && skip.Text != text)
		{
			skip.Text = text;
		}

		if (warm._skipNote is { } label && IsInstanceValid(label))
		{
			label.Visible = shown;
			if (shown && label.Text != note)
			{
				label.Text = note;
			}
		}

		if (skip.Visible != shown)
		{
			skip.Visible = shown;
			if (shown)
			{
				skip.GrabFocus();
			}
		}
	}

	private void OnSkipPressed()
	{
		System.Action? skip = _onSkip;
		_onSkip = null;
		if (_skip is { } button && IsInstanceValid(button))
		{
			button.Visible = false;
		}

		if (_skipNote is { } note && IsInstanceValid(note))
		{
			note.Visible = false;
		}

		skip?.Invoke();
	}

	/// <summary>Takes the screen down. The caller decides when the boot is far enough along.</summary>
	public static void ReleaseScreen()
	{
		if (_instance is { } warm && IsInstanceValid(warm))
		{
			warm.ShutdownMusic();
			warm.QueueFree();
		}

		_instance = null;
	}

	public override void _Ready()
	{
		_startedMs = Time.GetTicksMsec();
		if (ReadyStartupScreen()) return;
		Collect(ShaderRoot);
		// The mobile lite builds are made in code, not files the scan finds.
		if (Engine_ShaderVariant.Lite)
		{
			_paths.AddRange(Engine_ShaderVariant.ActiveVariantPaths);
		}

		_paths.Sort();
		if (Refii.Core.Engine_TitleGame.Active.WarmsEffectPipelines)
		{
			AddBuiltEffectShaders();
		}

		AddComposedSurfaceShaders();
		AddCodeBuiltShaders();

		if (Total == 0)
		{
			GD.Print("[shader-warmup] no shaders found; skipping");
			Done = true;
			QueueFree();
			return;
		}

		BuildScreen();
		BuildViewport();
		_shaderProgress.Begin(Refii.Core.Engine_WarmupProgress.Step.Shaders, 1, 1);
		_shaderProgress.Report(0, Total);
		GD.Print($"[shader-warmup] compiling {Total} shader(s) before the guest starts");

		TryRequestWarmupMusic();
	}

	public override void _ExitTree()
	{
		ShutdownMusic();
	}

	private void TryRequestWarmupMusic()
	{
		if (_musicRequested || _shutDown)
		{
			return;
		}

		bool muted = false;
		try
		{
			muted = Refii.Core.Engine_RefiiConfig.Bool(
				Refii.Core.Engine_RefiiConfig.Read(out _), "audio_mute", false);
		}
		catch (System.Exception)
		{
		}

		if (muted)
		{
			GD.Print("[shader-warmup] audio is muted by config; skipping warmup music");
			_musicRequested = true;
			return;
		}

		string dataRoot = _gameDirectory;
		if (string.IsNullOrEmpty(dataRoot) || !System.IO.Directory.Exists(dataRoot))
		{
			dataRoot = Refii.Core.Engine_GameData.Resolve();
		}

		_musicRequested = true;
		_musicCancel = new System.Threading.CancellationTokenSource();
		var token = _musicCancel.Token;

		System.Threading.Tasks.Task.Run(() =>
		{
			if (token.IsCancellationRequested)
			{
				return;
			}

			byte[]? bytes = null;

			// Direct load from music.bnk: opens in <50ms without waiting 28s for the full game mount.
			if (!string.IsNullOrEmpty(dataRoot) && System.IO.Directory.Exists(dataRoot))
			{
				string musicBnk = System.IO.Path.Combine(dataRoot, "data", "audio", "music.bnk");
				if (!System.IO.File.Exists(musicBnk))
				{
					musicBnk = System.IO.Path.Combine(dataRoot, "audio", "music.bnk");
				}

				if (System.IO.File.Exists(musicBnk))
				{
					GD.Print($"[shader-warmup] opening {musicBnk} directly...");
					if (Refii.Bnk.BnkArchive.TryOpen(musicBnk, out Refii.Bnk.BnkArchive? archive, out string archiveErr) && archive is not null)
					{
						using (archive)
						{
							foreach (var entry in archive.Entries)
							{
								if (entry.RelativePath.Contains("menu_interlude", System.StringComparison.OrdinalIgnoreCase))
								{
									bytes = archive.ReadEntryBytes(entry);
									break;
								}
							}
						}
					}
					else
					{
						GD.PrintErr($"[shader-warmup] failed to open {musicBnk}: {archiveErr}");
					}
				}
			}

			// Fallback: if direct load didn't find it, query Engine_GameAssets if mounted
			if (bytes is null || bytes.Length == 0)
			{
				var assets = Refii.Assets.Engine_GameAssets.Instance;
				if (assets is { IsMounted: true })
				{
					bytes = assets.ReadAllBytes(MenuMusicPath);
				}
			}

			if (bytes is null || bytes.Length == 0 || token.IsCancellationRequested)
			{
				GD.Print($"[shader-warmup] {MenuMusicPath} could not be read or was empty");
				return;
			}

			GD.Print($"[shader-warmup] read {bytes.Length} bytes of {MenuMusicPath}; decoding XMA...");
			if (!Refii.Audio.Engine_XmaDecoder.TryDecode(
				    bytes, out short[] pcm, out int sampleRate, out int channels, out string xmaError))
			{
				GD.PrintErr($"[shader-warmup] could not decode {MenuMusicPath}: {xmaError}");
				return;
			}

			if (token.IsCancellationRequested)
			{
				return;
			}

			Callable.From(() => OnMusicPcmReady(pcm, sampleRate, channels)).CallDeferred();
		}, token).ContinueWith(t =>
		{
			if (t.IsFaulted && t.Exception is { } ex)
			{
				GD.PrintErr($"[shader-warmup] music decode task faulted: {ex.GetBaseException().Message}");
			}
		}, System.Threading.Tasks.TaskScheduler.Default);
	}

	private void OnMusicPcmReady(short[] pcm, int sampleRate, int channels)
	{
		if (_shutDown || !IsInstanceValid(this) || IsQueuedForDeletion() || _musicPlayer is not null)
		{
			return;
		}

		AudioStreamWav? stream = Refii.Audio.Engine_AudioStream.FromPcm16(pcm, sampleRate, channels, out string error);
		if (stream is null)
		{
			GD.PrintErr($"[shader-warmup] failed to build AudioStreamWav: {error}");
			return;
		}

		int sampleCount = pcm.Length / System.Math.Max(1, channels);
		stream.LoopBegin = 0;
		// Inclusive: the mixer decodes the loop-end frame, so the end is the last frame, not the
		// count — one past the data is a click at every repeat.
		stream.LoopEnd = sampleCount - 1;
		stream.LoopMode = AudioStreamWav.LoopModeEnum.Forward;

		try
		{
			int masterIdx = AudioServer.GetBusIndex("Master");
			if (masterIdx >= 0 && AudioServer.IsBusMute(masterIdx))
			{
				AudioServer.SetBusMute(masterIdx, false);
			}
		}
		catch (System.Exception)
		{
		}

		_musicPlayer = new AudioStreamPlayer
		{
			Name = "WarmupMusic",
			Stream = stream,
			Bus = "Master",
			VolumeDb = -10.0f,
		};
		AddChild(_musicPlayer);
		_musicPlayer.Play();
		GD.Print($"[shader-warmup] playing {MenuMusicPath} ({sampleRate} Hz, {channels} ch, {sampleCount} samples, {sampleCount / (float)sampleRate:F1}s)");
	}

	private void ShutdownMusic()
	{
		_shutDown = true;

		_musicCancel?.Cancel();
		_musicCancel?.Dispose();
		_musicCancel = null;

		if (_musicPlayer is { } player && IsInstanceValid(player))
		{
			player.Stop();
			player.Stream = null;
			player.QueueFree();
		}

		_musicPlayer = null;
	}

	public override void _Process(double delta)
	{
		using var _framePhase = Refii.Core.Engine_FramePhases.Measure("shaderwarmup");
		if (!_musicRequested && !_shutDown)
		{
			TryRequestWarmupMusic();
		}

		if (Done)
		{
			_spinner?.QueueRedraw();
			return;
		}

		if (_next < Total)
		{
			// THE COUNT GOES UP FIRST AND COMPILES ON THE NEXT FRAME. A compile stalls
			// presentation, so a count written after its batch is always one stall stale —
			// the screen reads "18/23" while 19..23 compile and the whole thing looks like it
			// bailed early. Showing the batch, presenting a frame, THEN compiling it keeps the
			// number on screen true for the stall it labels.
			int until = System.Math.Min(_next + PerFrame, Total);
			if (!_batchShown)
			{
				_shaderProgress.Report(until, Total);
				_label.Text = _shaderProgress.StatusLine();
				SetProgress(_shaderProgress.Fraction);
				_batchShown = true;
				return;
			}

			for (; _next < until; _next++)
			{
				WarmAt(_next);
			}

			_batchShown = false;
			_spinner?.QueueRedraw();
			return;
		}

		if (--_settle > 0)
		{
			return;
		}

		GD.Print($"[shader-warmup] {Total} shader(s) compiled in " +
			$"{Time.GetTicksMsec() - _startedMs} ms");
		if (_viewport is not null && IsInstanceValid(_viewport))
		{
			_viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
			_viewport.QueueFree();
		}
		_mesh = null!;
		_quadMesh = null!;
		_uiIconQuadMesh = null!;
		_uiTextMesh = null!;
		_uiTextUv2Mesh = null!;
		_label.Text = Refii.Text.Engine_OwnWords.Say("REFII_WARMUP_PREPARING");
		SetProgress(-1.0);
		Done = true;
	}

	/// <summary>
	/// One shader, drawn by its own processor type. The material carries default uniforms —
	/// pipelines key on the shader and pass state, never on uniform values, so defaults warm
	/// the same pipelines the real materials use. Instance-uniform branches (foliage, the
	/// debug views) are runtime branches inside one pipeline, not variants.
	/// </summary>
	private void Warm(string path)
	{
		if (Engine_ShaderSpecialisation.LoadFile(path) is not { } shader)
		{
			GD.PrintErr($"[shader-warmup] could not load {path}");
			return;
		}

		Draw(shader, path);
	}

	private void WarmAt(int index)
	{
		if (index < _paths.Count)
		{
			Warm(_paths[index]);
			return;
		}

		(string name, System.Func<Shader?> make) = _built[index - _paths.Count];
		Shader? shader = null;
		try
		{
			shader = make();
		}
		catch (System.Exception e)
		{
			GD.PrintErr($"[shader-warmup] could not build {name}: {e.Message}");
		}
		if (shader is not null)
		{
			Draw(shader, name);
		}
	}

	/// <summary>
	/// The FX shader files whose particles may draw from an FX_HARD build
	/// (<see cref="Refii.Fx.Engine_FxDepthReads.Hard"/>): those that include the soft-fade file.
	/// </summary>
	public static bool HasHardBuild(string path, string code) =>
		path.Contains("/fx/", System.StringComparison.Ordinal) &&
		path.EndsWith(".gdshader", System.StringComparison.Ordinal) &&
		code.Contains("fx_soft.gdshaderinc", System.StringComparison.Ordinal);

	/// <summary>
	/// Names the code-built effect shaders to draw after the files. The FX_HARD builds are the very
	/// Shader objects <see cref="Refii.Fx.Engine_FxDepthReads.Hard"/> hands the particles, and the
	/// recipe and circle shaders are the cached ones their makers reuse, so their first draw in play
	/// finds the pipelines compiled. Fable 2 only (<see cref="Refii.Core.Engine_TitleGame.WarmsEffectPipelines"/>).
	/// </summary>
	private void AddBuiltEffectShaders()
	{
		bool hard = Refii.Fx.Engine_FxDepthReads.Enabled || Refii.Fx.Engine_FxDepthReads.HardAll;
		if (hard)
		{
			foreach (string path in _paths.ToArray())
			{
				if (!path.Contains("/fx/", System.StringComparison.Ordinal))
				{
					continue;
				}
				string file = path;
				_built.Add(($"{file} (FX_HARD)", () =>
					Engine_ShaderSpecialisation.LoadFile(file) is { } soft && HasHardBuild(file, soft.Code)
						? Refii.Fx.Engine_FxDepthReads.Hard(soft)
						: null));
			}
		}

		if (!Refii.Core.Engine_RendererMode.ClassicActive)
		{
			_built.Add(("spell recipe glow", Refii.Fx.Engine_FxRecipePieces.GlowShaderForWarmup));
			_built.Add(("spell recipe embers", Refii.Fx.Engine_FxEmbers.ProcessShaderForWarmup));
			_built.Add(("magic circle motes", Refii.Fx.Engine_RemasterMagicCircle.MoteRenderShaderForWarmup));
			_built.Add(("magic circle mote process", Refii.Fx.Engine_RemasterMagicCircle.MoteProcessShaderForWarmup));
		}
		_built.Add(("UI glint quad", Refii.Ui.Engine_UiParticles.WarmQuadShader));
	}

	/// <summary>
	/// The surfaces the game draws from code-composed builds, not the files the scan warms: the
	/// water and sky as their `*_zenith_once` / `sky_dome_globals` builds (the water at the tier
	/// the level will pick), the Ultra Low clouds, and the tree cards with this process's defines.
	/// Each is the cached Shader (or the same code) the level will use, so the first region does
	/// not compile them. Every title and platform.
	/// </summary>
	private void AddComposedSurfaceShaders()
	{
		if (Refii.Core.Engine_RendererMode.ClassicActive)
		{
			return;
		}

		bool lowWater = !Refii.Level.Engine_WaterMaterial.GuestMode &&
			Refii.Level.Engine_WaterMaterial.CurrentQuality == Refii.Level.WaterQualityTier.Low;
		_built.Add(("water (composed)", () =>
			Refii.Level.Engine_WaterZenith.Load(Refii.Level.Engine_WaterMaterial.ShaderPath, lowWater)));
		_built.Add(("sky (composed)", () =>
			Refii.Level.Engine_SkyGlobals.Load(Refii.Level.Engine_SkyEnvironment.ShaderPath)));
		if (Engine_ShaderVariant.UltraLow)
		{
			_built.Add(("clouds (FABLE_CLOUDS_LOW)", () => Refii.Level.Engine_Clouds.LoadShader(lowQuality: true)));
		}
		_built.Add(("tree cards (composed)", Refii.Level.Engine_TreeCards.CardShaderForWarmup));
	}

	/// <summary>
	/// Shaders built in code that every renderer mode draws: the hidden-cluster collapse, the entity
	/// fade and saturation overlays (as the cached materials hold them), and whatever the active
	/// title builds itself (<see cref="Refii.Core.Engine_TitleGame.BuiltShadersForWarmup"/>).
	/// </summary>
	private void AddCodeBuiltShaders()
	{
		_built.Add(("hidden clusters (collapsed)", Refii.Entities.Engine_HiddenClusters.CollapsedShaderForWarmup));
		for (int overlay = 1; overlay < 4; ++overlay)
		{
			int which = overlay;
			_built.Add(($"entity overlay {which}", () => Refii.Entities.Engine_EntityAppearance.OverlayShaderForWarmup(which)));
		}

		foreach ((string name, System.Func<Shader?> make) in Refii.Core.Engine_TitleGame.Active.BuiltShadersForWarmup)
		{
			_built.Add((name, make));
		}
	}

	/// <summary>
	/// One shader, drawn by its own processor type: canvas as a quad, sky as the viewport's sky,
	/// particles as a one-particle emitter, everything else as a full-attribute mesh.
	/// </summary>
	private void Draw(Shader shader, string path)
	{
		Engine_MaterialCopy.WarmShader(shader);

		var material = new ShaderMaterial { Shader = shader };
		string code = shader.Code;
		int at = code.IndexOf("shader_type", System.StringComparison.Ordinal);
		string type = at >= 0 ? code.Substring(at, System.Math.Min(40, code.Length - at)) : "";

		if (type.Contains("particles"))
		{
			_spatialRoot.AddChild(new GpuParticles3D
			{
				Amount = 1,
				ProcessMaterial = material,
				DrawPass1 = _quadMesh,
				Emitting = true,
			});
		}
		else if (type.Contains("canvas_item"))
		{
			_canvasRoot.AddChild(new ColorRect
			{
				Material = material,
				Size = new Vector2(8, 8),
			});
		}
		else if (type.Contains("sky"))
		{
			_camera.Environment = new Godot.Environment
			{
				BackgroundMode = Godot.Environment.BGMode.Sky,
				Sky = new Sky { SkyMaterial = material },
			};
		}
		else
		{
			_spatialRoot.AddChild(new MeshInstance3D
			{
				Mesh = _mesh,
				MaterialOverride = material,
				CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
			});

			// 3D UI shaders (`ui_quad.gdshader`, `ui_text.gdshader`, `ui_world_marker.gdshader`)
			// draw on `QuadMesh`, `IconQuad` `(Vertex, Normal, TexUV)`, Fable 2 glyph meshes
			// `(Vertex, Normal, Color, TexUV)`, and Fable 3 run-mode glyph meshes with `TexUV2`.
			// Warming all exact UI vertex formats prevents draw-time PSO compilation spikes when
			// `frontendstartupscreen` or `frontendmainmenu` first renders in D3D12/Vulkan.
			if (path.Contains("/ui/", System.StringComparison.Ordinal))
			{
				_spatialRoot.AddChild(new MeshInstance3D
				{
					Mesh = _quadMesh,
					MaterialOverride = material,
					CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
				});
				_spatialRoot.AddChild(new MeshInstance3D
				{
					Mesh = _uiIconQuadMesh,
					MaterialOverride = material,
					CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
				});
				_spatialRoot.AddChild(new MeshInstance3D
				{
					Mesh = _uiTextMesh,
					MaterialOverride = material,
					CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
				});
				_spatialRoot.AddChild(new MeshInstance3D
				{
					Mesh = _uiTextUv2Mesh,
					MaterialOverride = material,
					CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
				});
			}
		}
	}

	private void Collect(string dir)
	{
		using DirAccess access = DirAccess.Open(dir);
		if (access is null)
		{
			return;
		}

		access.ListDirBegin();
		for (string name = access.GetNext(); name.Length != 0; name = access.GetNext())
		{
			string full = $"{dir}/{name}";
			if (access.CurrentIsDir())
			{
				if (!name.StartsWith('.'))
				{
					Collect(full);
				}

				continue;
			}

			// Exported PCKs list text resources with a .remap suffix; the load path is the
			// original name.
			if (name.EndsWith(".remap", System.StringComparison.Ordinal))
			{
				full = full.Substring(0, full.Length - ".remap".Length);
			}

			// Only the surface shader set this process draws (and dynamic weather shaders only when
			// dynamic weather is enabled in Modern mode).
			if (ShouldWarmShader(full, Refii.Level.Engine_DynamicSky.Enabled, Refii.Core.Engine_RendererMode.ClassicActive))
			{
				_paths.Add(full);
			}
		}

		access.ListDirEnd();
	}

	/// <summary>True for shader files belonging to the opt-in dynamic sky/weather subsystem.</summary>
	public static bool IsDynamicWeatherShader(string path) =>
		path.Replace('\\', '/').Contains("/level/environment/dynamic/", System.StringComparison.Ordinal);

	/// <summary>True for shaders exclusive to the Modern pipeline.</summary>
	public static bool IsModernPipelineShader(string path)
	{
		string p = path.Replace('\\', '/');
		return p.Contains("/material/standard_material", System.StringComparison.Ordinal) ||
			p.EndsWith("/material/families/tree_canopy.gdshader", System.StringComparison.Ordinal) ||
			p.Contains("/material/fur_shell", System.StringComparison.Ordinal) ||
			p.EndsWith("/material/tree_cards.gdshader", System.StringComparison.Ordinal) ||
			p.EndsWith("/level/environment/modern_mist.gdshader", System.StringComparison.Ordinal) ||
			p.EndsWith("/level/environment/sky.gdshader", System.StringComparison.Ordinal) ||
			p.EndsWith("/level/environment/weather.gdshader", System.StringComparison.Ordinal) ||
			p.EndsWith("/level/water/water.gdshader", System.StringComparison.Ordinal) ||
			p.Contains("/fx/fx_particle", System.StringComparison.Ordinal) ||
			p.EndsWith("/fx/fx_mesh_disp.gdshader", System.StringComparison.Ordinal) ||
			p.EndsWith("/fx/fx_magic_circle_remaster.gdshader", System.StringComparison.Ordinal);
	}

	/// <summary>True for shaders exclusive to the Classic pipeline.</summary>
	public static bool IsClassicPipelineShader(string path) =>
		path.Replace('\\', '/').Contains("/material/classic_caster_depth", System.StringComparison.Ordinal);

	/// <summary>
	/// Returns whether <paramref name="path"/> should be pre-warmed at startup for this process.
	/// Dynamic sky/weather shaders are skipped whenever dynamic weather is disabled, and
	/// Modern/Classic pipeline-exclusive shaders are filtered by launch-locked mode.
	/// </summary>
	public static bool ShouldWarmShader(string path, bool dynamicWeatherEnabled, bool classicActive = false)
	{
		if (!path.EndsWith(".gdshader", System.StringComparison.Ordinal) ||
		    Engine_ShaderVariant.SkipWarm(path))
		{
			return false;
		}
		if (!dynamicWeatherEnabled && IsDynamicWeatherShader(path))
		{
			return false;
		}
		if (classicActive && IsModernPipelineShader(path))
		{
			return false;
		}
		if (!classicActive && IsClassicPipelineShader(path))
		{
			return false;
		}
		return true;
	}

	/// <summary>The backdrop behind the preparation text — the seal art, our own, shipped with
	/// the app rather than read from the banks, which are still mounting while this is up.</summary>
	public const string BackdropPath = "res://assets/ui/preparation_seal.png";

	public const string SmokeShaderPath = "res://src/Engine/material/preparation_smoke.gdshader";

	public const string SmokeNoisePath = "res://src/Engine/material/preparation_smoke_noise.tres";

	public const string MedallionShaderPath = "res://src/Engine/material/preparation_medallion.gdshader";

	/// <summary>
	/// STYLED LIKE THE GAME'S OWN LOAD SCREENS, but code-drawn: the real one draws bank art
	/// with the guest's fonts, and during warm-up the banks are still mounting and the guest
	/// does not exist. The seal backdrop over black ground, the gold the loading seal uses, a
	/// drawn spinner arc in the lower right where the game puts its own, and the text beside
	/// it. The picture covers the window keeping its aspect, so a wide or tall window crops
	/// the seal rather than letterboxing it; black shows only if the art is missing.
	/// </summary>
	private void BuildScreen()
	{
		_screen = new CanvasLayer { Layer = 120 };
		AddChild(_screen);

		// The canvas warm quads draw first, the opaque backdrop covers them.
		_canvasRoot = new Control();
		_screen.AddChild(_canvasRoot);

		_screen.AddChild(BuildSmokeBackground());

		if (ResourceLoader.Exists(BackdropPath) &&
			ResourceLoader.Load<Texture2D>(BackdropPath) is { } seal)
		{
			var medallionLayer = new Control
			{
				Name = "MedallionLayer",
				AnchorRight = 1.0f,
				AnchorBottom = 1.0f,
				MouseFilter = Control.MouseFilterEnum.Ignore,
			};
			_screen.AddChild(medallionLayer);

			var medallion = new TextureRect
			{
				Name = "Medallion",
				Texture = seal,
				AnchorRight = 1.0f,
				AnchorBottom = 1.0f,
				ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
				StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
				TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
			};

			if (ResourceLoader.Exists(MedallionShaderPath) &&
				ResourceLoader.Load<Shader>(MedallionShaderPath) is { } medallionShader)
			{
				medallion.Material = new ShaderMaterial { Shader = medallionShader };
			}

			medallionLayer.AddChild(medallion);
		}
		else
		{
			GD.Print($"[shader-warmup] no backdrop at {BackdropPath}; smoke ground only");
		}

		_spinner = new SpinnerArc
		{
			AnchorLeft = 1.0f,
			AnchorTop = 1.0f,
			AnchorRight = 1.0f,
			AnchorBottom = 1.0f,
			OffsetLeft = -96,
			OffsetTop = -96,
			OffsetRight = -40,
			OffsetBottom = -40,
		};
		_screen.AddChild(_spinner);

		_label = new Label
		{
			Text = Refii.Text.Engine_OwnWords.Say("REFII_WARMUP_SHADERS"),
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Center,
			AnchorLeft = 0.0f,
			AnchorTop = 1.0f,
			AnchorRight = 1.0f,
			AnchorBottom = 1.0f,
			OffsetLeft = 40,
			OffsetTop = -96,
			OffsetRight = -112,
			OffsetBottom = -40,
		};
		_label.AddThemeColorOverride("font_color", Gold);
		_label.AddThemeFontSizeOverride("font_size", 22);
		_screen.AddChild(_label);

		// AAA-07: a thin gold bar above the status line, hidden until a step reports a size.
		_bar = new ProgressStrip
		{
			Name = "WarmupProgress",
			Visible = false,
			AnchorLeft = 0.55f,
			AnchorTop = 1.0f,
			AnchorRight = 1.0f,
			AnchorBottom = 1.0f,
			OffsetLeft = 0,
			OffsetTop = -104,
			OffsetRight = -112,
			OffsetBottom = -98,
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};
		_screen.AddChild(_bar);

		// AAA-07: Skip, shown only while a background sweep runs (OfferSkip).
		_skip = new Button
		{
			Name = "WarmupSkip",
			Visible = false,
			Flat = true,
			FocusMode = Control.FocusModeEnum.All,
			AnchorLeft = 0.0f,
			AnchorTop = 1.0f,
			AnchorRight = 0.0f,
			AnchorBottom = 1.0f,
			OffsetLeft = 40,
			OffsetTop = -96,
			OffsetRight = 40,
			OffsetBottom = -56,
			GrowHorizontal = Control.GrowDirection.End,
		};
		_skip.AddThemeColorOverride("font_color", GoldDim);
		_skip.AddThemeColorOverride("font_hover_color", Gold);
		_skip.AddThemeColorOverride("font_focus_color", Gold);
		_skip.AddThemeFontSizeOverride("font_size", 20);
		_skip.Pressed += OnSkipPressed;
		_screen.AddChild(_skip);

		_skipNote = new Label
		{
			Name = "WarmupSkipNote",
			Visible = false,
			AutowrapMode = TextServer.AutowrapMode.WordSmart,
			AnchorLeft = 0.0f,
			AnchorTop = 1.0f,
			AnchorRight = 0.45f,
			AnchorBottom = 1.0f,
			OffsetLeft = 44,
			OffsetTop = -54,
			OffsetRight = 0,
			OffsetBottom = -8,
		};
		_skipNote.AddThemeColorOverride("font_color", GoldDim);
		_skipNote.AddThemeFontSizeOverride("font_size", 14);
		_screen.AddChild(_skipNote);
	}

	/// <summary>The start-up screen's progress bar (AAA-07): a dim track and a gold fill.</summary>
	private sealed partial class ProgressStrip : Control
	{
		/// <summary>The share filled, 0..1.</summary>
		public float Fraction { get; set; }

		public override void _Draw()
		{
			var track = new Rect2(Vector2.Zero, Size);
			DrawRect(track, new Color(GoldDim, 0.6f), true);
			DrawRect(new Rect2(Vector2.Zero, new Vector2(Size.X * Mathf.Clamp(Fraction, 0f, 1f), Size.Y)), Gold, true);
		}
	}

	private static Control BuildSmokeBackground()
	{
		var smokeRect = new ColorRect
		{
			Name = "SmokeBackground",
			AnchorRight = 1.0f,
			AnchorBottom = 1.0f,
			Color = Colors.Black,
		};

		if (ResourceLoader.Exists(SmokeShaderPath) &&
			ResourceLoader.Load<Shader>(SmokeShaderPath) is { } shader)
		{
			var mat = new ShaderMaterial { Shader = shader };
			if (ResourceLoader.Exists(SmokeNoisePath) &&
				ResourceLoader.Load<Texture2D>(SmokeNoisePath) is { } noiseTex)
			{
				mat.SetShaderParameter("noise_texture", noiseTex);
			}
			else
			{
				var noise = new FastNoiseLite
				{
					NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex,
					Frequency = 0.008f,
					FractalType = FastNoiseLite.FractalTypeEnum.Fbm,
					FractalOctaves = 4,
				};
				mat.SetShaderParameter("noise_texture", new NoiseTexture2D
				{
					Width = 512,
					Height = 512,
					Seamless = true,
					Noise = noise,
				});
			}

			smokeRect.Material = mat;
		}

		return smokeRect;
	}

	/// <summary>
	/// The loading spinner's shape without its art: a golden arc sweeping a dim ring. The
	/// game's own is a bank texture the mount has not produced yet.
	/// </summary>
	private sealed partial class SpinnerArc : Control
	{
		private float _angle;

		public override void _Draw()
		{
			_angle += 0.35f;
			Vector2 centre = Size * 0.5f;
			float radius = Mathf.Min(centre.X, centre.Y) - 4.0f;
			DrawArc(centre, radius, 0, Mathf.Tau, 48, GoldDim, 3.0f, true);
			DrawArc(centre, radius, _angle, _angle + Mathf.Tau * 0.28f, 24, Gold, 3.0f, true);
		}
	}

	/// <summary>
	/// The warm viewport draws with the world's MSAA and temporal AA (the settings', not the
	/// root's: the root runs without AA under the boot cover), so the pipelines it compiles are
	/// the multisampled and motion-vector ones the game draws with, not plain ones it never uses.
	/// FSR 2 needs the same motion vectors as TAA. Every title and platform.
	/// </summary>
	private static void MirrorWorldAntiAliasing(SubViewport view)
	{
		Refii.Game.GameWindowSettings settings = Refii.Game.GameWindowSettings.Load();
		bool mobile = Refii.Core.Engine_Platform.IsMobileRenderer;
		view.Msaa3D = settings.MsaaInWorld(mobile);
		view.UseTaa = settings.TemporalInWorld(mobile);
	}

	private void BuildViewport()
	{
		// Its own world so nothing leaks into the game's; UpdateAlways so it renders during
		// the warm-up even though nothing else looks at it.
		_viewport = new SubViewport
		{
			Size = new Vector2I(128, 128),
			OwnWorld3D = true,
			World3D = new World3D(),
			RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
		};
		AddChild(_viewport);
		MirrorWorldAntiAliasing(_viewport);

		_spatialRoot = new Node3D();
		_viewport.AddChild(_spatialRoot);

		_camera = new Camera3D { Position = new Vector3(0, 0, 4) };
		_viewport.AddChild(_camera);

		// Shadows on, so the depth and shadow pass pipelines warm alongside the colour ones.
		_viewport.AddChild(new DirectionalLight3D
		{
			ShadowEnabled = true,
			Rotation = new Vector3(-0.9f, 0.4f, 0.0f),
		});

		// Under `stable_light_counts` the game's draws all pair with several omni and spot
		// lights; the same fillers here warm that pipeline instead of the lightless one.
		Refii.Renderer.Mobile.MobileStableLightCounts.Configure(Refii.Core.Engine_RefiiConfig.Read(out _));
		Refii.Renderer.Mobile.MobileStableLightCounts.Mount(_viewport);
		Refii.Lighting.Engine_LevelAmbientOcclusion.EnsureFallbackTextureBound();
		Refii.Ui.Engine_UiParticles.WarmQuadShader();

		_mesh = FullAttributeMesh();
		_quadMesh = new QuadMesh { Size = Vector2.One };
		_uiIconQuadMesh = UiIconQuadAttributeMesh();
		_uiTextMesh = UiTextAttributeMesh(includeUv2: false);
		_uiTextUv2Mesh = UiTextAttributeMesh(includeUv2: true);
	}

	/// <summary>
	/// Matches the exact vertex format emitted by <see cref="Refii.Ui.Engine_UiTheme.IconQuad"/>:
	/// indexed triangles with Vertex, Normal, and TexUV1 (no Tangent, Color, or TexUV2).
	/// </summary>
	private static ArrayMesh UiIconQuadAttributeMesh()
	{
		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		arrays[(int)Mesh.ArrayType.Vertex] = new Vector3[]
		{
			new(0, 0, 0), new(0, -1, 0), new(1, -1, 0), new(1, 0, 0),
		};
		arrays[(int)Mesh.ArrayType.Normal] = new Vector3[]
		{
			Vector3.Back, Vector3.Back, Vector3.Back, Vector3.Back,
		};
		arrays[(int)Mesh.ArrayType.TexUV] = new Vector2[]
		{
			new(0, 0), new(0, 1), new(1, 1), new(1, 0),
		};
		arrays[(int)Mesh.ArrayType.Index] = new int[] { 0, 1, 2, 0, 2, 3 };

		var mesh = new ArrayMesh();
		Refii.Core.Engine_ArrayMeshes.AddSurface(mesh, Mesh.PrimitiveType.Triangles, arrays);
		return mesh;
	}

	/// <summary>
	/// Matches the exact vertex formats emitted by <see cref="Refii.Ui.Engine_UiTextMesh"/>:
	/// indexed triangles with Vertex, Normal, Color, TexUV1, and optional TexUV2 (no Tangent).
	/// </summary>
	private static ArrayMesh UiTextAttributeMesh(bool includeUv2)
	{
		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		arrays[(int)Mesh.ArrayType.Vertex] = new Vector3[]
		{
			new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0),
		};
		arrays[(int)Mesh.ArrayType.Normal] = new Vector3[]
		{
			new(0, 0, 1), new(0, 0, 1), new(0, 0, 1), new(0, 0, 1),
		};
		arrays[(int)Mesh.ArrayType.Color] = new Color[]
		{
			Colors.White, Colors.White, Colors.White, Colors.White,
		};
		arrays[(int)Mesh.ArrayType.TexUV] = new Vector2[]
		{
			new(0, 0), new(1, 0), new(1, 1), new(0, 1),
		};
		if (includeUv2)
		{
			arrays[(int)Mesh.ArrayType.TexUV2] = new Vector2[]
			{
				Vector2.Zero, Vector2.Zero, Vector2.Zero, Vector2.Zero,
			};
		}
		arrays[(int)Mesh.ArrayType.Index] = new int[] { 0, 1, 2, 0, 2, 3 };

		var mesh = new ArrayMesh();
		Refii.Core.Engine_ArrayMeshes.AddSurface(mesh, Mesh.PrimitiveType.Triangles, arrays);
		return mesh;
	}

	/// <summary>
	/// A triangle carrying every attribute our real meshes use — position, normal, tangent,
	/// colour, two UV channels. Pipelines key on the vertex format, so warming with a plain
	/// quad would leave the formats the .mdl meshes actually use cold.
	/// </summary>
	private static ArrayMesh FullAttributeMesh()
	{
		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		arrays[(int)Mesh.ArrayType.Vertex] = new Vector3[]
		{
			new(-1, -1, 0), new(1, -1, 0), new(0, 1, 0),
		};
		arrays[(int)Mesh.ArrayType.Normal] = new Vector3[]
		{
			new(0, 0, 1), new(0, 0, 1), new(0, 0, 1),
		};
		arrays[(int)Mesh.ArrayType.Tangent] = new float[]
		{
			1, 0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 1,
		};
		arrays[(int)Mesh.ArrayType.Color] = new Color[]
		{
			new(1, 1, 1), new(1, 1, 1), new(1, 1, 1),
		};
		arrays[(int)Mesh.ArrayType.TexUV] = new Vector2[]
		{
			new(0, 0), new(1, 0), new(0.5f, 1),
		};
		arrays[(int)Mesh.ArrayType.TexUV2] = new Vector2[]
		{
			new(0, 0), new(1, 0), new(0.5f, 1),
		};

		var mesh = new ArrayMesh();
		Refii.Core.Engine_ArrayMeshes.AddSurface(mesh, Mesh.PrimitiveType.Triangles, arrays);
		return mesh;
	}

	/// <summary>Above touch controls (140) and below Options (150): blocks stray taps during boot.</summary>
	private const int StartupScreenLayer = 145;

	private bool _screenOnly;
	private string _startupStatus = string.Empty;

	/// <summary>Shows the startup screen with <paramref name="status"/> beside the spinner unless warm-up already owns it.</summary>
	public static void BeginStartupScreen(Node parent, string status)
	{
		if (_instance is { } live && IsInstanceValid(live))
		{
			return;
		}

		_instance = new Engine_ShaderWarmup
		{
			Name = "StartupScreen",
			_screenOnly = true,
			_startupStatus = status,
		};
		parent.AddChild(_instance);
	}

	/// <summary>Hides the startup screen and pauses its music while a video covers the viewport.</summary>
	public static void ShowStartupScreen(bool shown, bool music)
	{
		if (_instance is not { _screenOnly: true } screen || !IsInstanceValid(screen) || screen._screen is null)
		{
			return;
		}

		screen._screen.Visible = shown;
		if (screen._musicPlayer is { } player && IsInstanceValid(player))
		{
			player.StreamPaused = !(shown && music);
		}
	}

	/// <summary>NVIDIA's credit (<see cref="Refii.Core.Engine_Rtx.Attribution"/>), small and muted in the lower left.</summary>
	private static Label BuildAttribution()
	{
		var credit = new Label
		{
			Name = "Attribution",
			Text = Refii.Core.Engine_Rtx.Attribution,
			VerticalAlignment = VerticalAlignment.Center,
			AnchorTop = 1.0f,
			AnchorBottom = 1.0f,
			OffsetLeft = 40,
			OffsetTop = -96,
			OffsetBottom = -40,
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};
		credit.AddThemeColorOverride("font_color", new Color(Gold, 0.6f));
		credit.AddThemeFontSizeOverride("font_size", 14);
		return credit;
	}

	/// <summary>Builds the startup screen and its music without compiling pipelines; marks warm-up done.</summary>
	private bool ReadyStartupScreen()
	{
		if (!_screenOnly)
		{
			return false;
		}

		Done = true;
		BuildScreen();
		_screen.Layer = StartupScreenLayer;
		_label.Text = _startupStatus;
		if (Refii.Core.Engine_Rtx.EngineBuilt)
		{
			_screen.AddChild(BuildAttribution());
		}

		TryRequestWarmupMusic();
		return true;
	}
}
