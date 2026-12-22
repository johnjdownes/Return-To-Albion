using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Refii.Core;

namespace Refii.Game;

/// <summary>
/// THE SCREENSHOT KEY (9B-6a AAA-36): key_screenshot (F12; F7 while RenderDoc holds F12, see
/// <see cref="Engine_Screenshot"/>) saves the screen as a PNG in the photo folder, where Photo Mode's
/// gallery lists it. With screenshot_hide_hud on, the HUD and menus are hidden for the two frames the
/// picture takes. Every title and platform alike; the PNG is encoded and written off the main thread.
/// </summary>
public sealed partial class GameScreenshot : Node
{
	private bool _hideHud;
	private bool _taking;

	/// <summary>The layers the shot being taken hid: a field, so a node leaving mid-shot still shows them.</summary>
	private readonly List<CanvasLayer> _hidden = new();
	private Action<string, string>? _onConfigChanged;

	/// <summary>Screenshots saved this session, and the last one's path, for the debug channel.</summary>
	public static int Taken { get; private set; }

	public static string LastPath { get; private set; } = string.Empty;

	/// <summary>Whether a viewport read-back holds linear light: an HDR 2D viewport holds linear light whatever
	/// format it reads back in (float on the desktop, eight bits on Android's mobile renderer), and a float
	/// read-back does whatever the viewport says. F12, Photo Mode and the debug channel's `shot` all decide it
	/// here.</summary>
	public static bool HoldsLinearLight(Viewport source, Image image)
		=> source.UseHdr2D || HoldsLinearLight(image.GetFormat());

	/// <summary>The format half of <see cref="HoldsLinearLight(Viewport, Image)"/>: float read-backs are linear.</summary>
	public static bool HoldsLinearLight(Image.Format format) => format is Image.Format.Rgbah or Image.Format.Rgbaf;

	/// <summary><paramref name="source"/>'s picture, the caller's to dispose; an <see cref="IOException"/> when it gives none.</summary>
	public static Image ReadBack(Viewport? source)
	{
		Image? image = source?.GetTexture()?.GetImage();
		if (image is null || image.IsEmpty())
		{
			image?.Dispose();
			throw new IOException("no picture");
		}

		return image;
	}

	/// <summary>Eight-bit sRGB for a PNG: converts first, since Godot's sRGB encode only works on eight bits.</summary>
	public static void ToSrgb8(Image image, bool linear)
	{
		image.Convert(Image.Format.Rgba8);
		if (linear)
		{
			image.LinearToSrgb();
		}
	}

	public override void _Ready()
	{
		_hideHud = Engine_RefiiConfig.Bool(Engine_RefiiConfig.Read(out _), Engine_Screenshot.HideHudKey, false);
		_onConfigChanged = (name, value) =>
		{
			if (name == Engine_Screenshot.HideHudKey)
			{
				_hideHud = Engine_RefiiConfig.Bool(new Dictionary<string, string> { [name] = value }, name, false);
			}
		};
		Engine_RefiiConfig.OnConfigChanged += _onConfigChanged;
	}

	public override void _ExitTree()
	{
		// A node freed during a shot's awaits may never reach the shot's own restore.
		Show(_hidden);
		if (_onConfigChanged is not null)
		{
			Engine_RefiiConfig.OnConfigChanged -= _onConfigChanged;
			_onConfigChanged = null;
		}
	}

	public override void _Input(InputEvent @event)
	{
		if (_taking || @event.IsEcho() || !@event.IsPressed())
		{
			return;
		}

		// A key typed into the dev menu, a rebind row or a text entry is not a screenshot.
		if (GameDevMenu.KeyboardCaptured || Refii.Ui.Engine_UiInputCapture.Blocking || Refii.Ui.Engine_UiTextEntry.AnyOpen)
		{
			return;
		}

		Key key = @event is InputEventKey press ? (press.Keycode != Key.None ? press.Keycode : press.PhysicalKeycode) : Key.None;
		if (!Engine_Screenshot.Takes(GameInput.Pressed(GameInput.ScreenshotAction, @event), key, Engine_RenderDoc.Armed))
		{
			return;
		}

		GetViewport().SetInputAsHandled();
		_ = Take();
	}

	private async Task Take()
	{
		_taking = true;
		try
		{
			if (_hideHud)
			{
				GamePhotoMode.HideCanvasLayers(GetTree().Root, this, _hidden);
			}

			// Two frames: the first draws without the hidden layers, the second has it in the texture.
			await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
			await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
			if (!IsInstanceValid(this) || !IsInsideTree())
			{
				return;
			}

			Viewport source = GetViewport();
			Image shot = ReadBack(source);
			bool linear = HoldsLinearLight(source, shot);
			Show(_hidden);

			string folder = GamePhotoMode.PhotoFolder();
			string path = Path.Combine(folder, Engine_Screenshot.FileName(Engine_Title.Active.Folder, DateTime.Now,
				Guid.NewGuid().ToString("N")[..6]));
			await Task.Run(() =>
			{
				using (shot)
				{
					ToSrgb8(shot, linear);

					byte[] png = shot.SavePngToBuffer();
					if (png.Length == 0)
					{
						throw new IOException("PNG could not be encoded.");
					}

					Directory.CreateDirectory(folder);
					File.WriteAllBytes(path, png);
				}
			});
			Taken++;
			LastPath = path;
			GD.Print($"[screenshot] {path}");
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
		{
			GD.PushWarning($"[screenshot] not saved: {exception.Message}");
		}
		finally
		{
			Show(_hidden);
			_taking = false;
		}
	}

	private static void Show(List<CanvasLayer> hidden)
	{
		foreach (CanvasLayer layer in hidden)
		{
			if (IsInstanceValid(layer))
			{
				layer.Visible = true;
			}
		}

		hidden.Clear();
	}
}
