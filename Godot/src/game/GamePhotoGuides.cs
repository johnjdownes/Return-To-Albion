using Godot;

namespace Refii.Game;

/// <summary>
/// Photo mode's composition guides over the picture: the rule-of-thirds lines, and the bars of a
/// 2.39:1 letterbox. They help frame a shot and are never in it — photo mode hides their layer
/// while it takes the photo.
/// </summary>
public partial class GamePhotoGuides : Control
{
	/// <summary>The cinema aspect the letterbox frames.</summary>
	public const float LetterboxAspect = 2.39f;

	private static readonly Color Line = new(1f, 1f, 1f, 0.55f);
	private static readonly Color Shadow = new(0f, 0f, 0f, 0.35f);
	private static readonly Color Bar = new(0f, 0f, 0f, 0.6f);

	private bool _thirds;
	private bool _letterbox;

	public GamePhotoGuides()
	{
		MouseFilter = MouseFilterEnum.Ignore;
	}

	public void SetGuides(bool thirds, bool letterbox)
	{
		if (thirds == _thirds && letterbox == _letterbox)
			return;
		_thirds = thirds;
		_letterbox = letterbox;
		QueueRedraw();
	}

	public override void _Notification(int what)
	{
		if (what == NotificationResized)
			QueueRedraw();
	}

	public override void _Draw()
	{
		Vector2 size = Size;
		float top = 0;
		float height = size.Y;
		if (_letterbox && size.X / System.Math.Max(size.Y, 1) < LetterboxAspect)
		{
			height = size.X / LetterboxAspect;
			top = (size.Y - height) / 2f;
			DrawRect(new Rect2(0, 0, size.X, top), Bar);
			DrawRect(new Rect2(0, top + height, size.X, size.Y - top - height), Bar);
		}

		if (!_thirds)
			return;
		float width = System.Math.Max(1f, size.Y / 720f);
		for (int i = 1; i < 3; i++)
		{
			float x = size.X * i / 3f;
			float y = top + (height * i / 3f);
			DrawLine(new Vector2(x + 1, top), new Vector2(x + 1, top + height), Shadow, width);
			DrawLine(new Vector2(0, y + 1), new Vector2(size.X, y + 1), Shadow, width);
			DrawLine(new Vector2(x, top), new Vector2(x, top + height), Line, width);
			DrawLine(new Vector2(0, y), new Vector2(size.X, y), Line, width);
		}
	}
}
