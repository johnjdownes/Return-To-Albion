namespace Refii.Tests.Ui;

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Godot;
using GdUnit4;
using Refii.Titles.Fable2;
using Refii.Ui;
using static GdUnit4.Assertions;

/// <summary>
/// The world map's state across frames: what a hidden or closed map forgets, the stops it clears, the folder it shuts,
/// the box that comes back from being concealed, and the scroll bar's held cursor edge. The private flows are driven
/// on real objects through reflection.
/// </summary>
[TestSuite]
public sealed class WorldMapStateTests
{
	private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

	private static FieldInfo Field(object on, string name)
	{
		for (Type? type = on.GetType(); type is not null; type = type.BaseType)
		{
			if (type.GetField(name, Hidden) is { } field)
			{
				return field;
			}
		}

		throw new MissingFieldException(on.GetType().Name, name);
	}

	private static void Set(object on, string name, object? value) => Field(on, name).SetValue(on, value);

	private static T Get<T>(object on, string name) => (T)Field(on, name).GetValue(on)!;

	private static object? Call(object on, string name, params object?[] args)
	{
		for (Type? type = on.GetType(); type is not null; type = type.BaseType)
		{
			if (type.GetMethod(name, Hidden) is { } method)
			{
				return method.Invoke(on, args);
			}
		}

		throw new MissingMethodException(on.GetType().Name, name);
	}

	[TestCase, RequireGodotRuntime]
	public void AHiddenShutMapStillForgetsItsAsks()
	{
		var ui = new GameUi();
		try
		{
			Engine_UiWorldMapPicture.Reset();
			var row = new Engine_UiExpandableMenu.Item("a", "x");
			Set(ui, "_worldWant", 2);
			Set(ui, "_worldAcceptRow", row);
			Set(ui, "_worldReturnRow", row);
			Set(ui, "_worldUnfolded", true);
			Call(ui, "CloseWorldMapFull", false);
			AssertThat(Get<int>(ui, "_worldWant")).IsEqual(-1);
			AssertThat(Field(ui, "_worldAcceptRow").GetValue(ui)).IsNull();
			AssertThat(Field(ui, "_worldReturnRow").GetValue(ui)).IsNull();
			AssertThat(Get<bool>(ui, "_worldUnfolded")).IsFalse();
		}
		finally
		{
			ui.Free();
		}
	}

	[TestCase, RequireGodotRuntime]
	public void BShutsTheFolderTheMapOpenedBeforeTheHighlightReachedARegion()
	{
		var ui = new GameUi();
		var view = new Engine_FrontEndMenuView();
		try
		{
			var screen = new Engine_UiScreenMenu { ScreenId = 23 };
			Engine_UiExpandableMenu list = screen.Script;
			Engine_UiExpandableMenu.Item map = list.Add(Engine_UiWorldMapPicture.RowName);
			map.HostOnly = true;
			Engine_UiExpandableMenu.Item regions = list.Add("Regions");
			regions.EventType = 301;
			list.Add("Region999", regions).EventType = 41;
			list.UpdateAfterSpawning();
			list.Highlight(1);
			screen.Unfold(regions);
			view.Bind(screen.Menu);

			Set(ui, "_screenMenu", screen);
			Set(ui, "_screenMenuView", view);
			Set(ui, "_worldMapRow", map);
			Set(ui, "_worldUnfolded", true);
			Engine_UiWorldMapPicture.OpenMap();
			Call(ui, "CloseWorldMapFull", true);

			AssertThat(regions.IsOpen).IsFalse();
			AssertThat(list.Highlighted).IsSame(map);

			// The return to the `Map` row is still asked for after the pending asks were forgotten.
			AssertThat(Field(ui, "_worldReturnRow").GetValue(ui)).IsSame(map);
		}
		finally
		{
			Engine_UiWorldMapPicture.Reset();
			view.Free();
			ui.Free();
		}
	}

	[TestCase(true), RequireGodotRuntime]
	[TestCase(false)]
	public void BPutsADrawnListOnTheMapRowAtOnceWithTheFolderShut(bool onRegion)
	{
		var ui = new GameUi();
		var view = new Engine_FrontEndMenuView();
		Node root = ((SceneTree)Godot.Engine.GetMainLoop()).Root;
		void Settle()
		{
			for (int i = 0; i < 100 && view.Sliding; ++i)
			{
				view._Process(0.1);
			}

			AssertThat(view.Sliding).IsFalse();
		}

		try
		{
			var screen = new Engine_UiScreenMenu { ScreenId = 23 };
			Engine_UiExpandableMenu list = screen.Script;
			Engine_UiExpandableMenu.Item map = list.Add(Engine_UiWorldMapPicture.RowName);
			map.HostOnly = true;
			Engine_UiExpandableMenu.Item regions = list.Add("Regions");
			regions.EventType = 301;
			Engine_UiExpandableMenu.Item region = list.Add("Region999", regions);
			region.EventType = 41;
			list.UpdateAfterSpawning();
			list.Highlight(1);
			screen.Unfold(regions);
			list.Highlight(list.VisibleIndexOf(onRegion ? region : map));
			root.AddChild(view);
			view.Bind(screen.Menu);
			view.Refresh();
			Settle();

			Set(ui, "_screenMenu", screen);
			Set(ui, "_screenMenuView", view);
			Set(ui, "_worldMapRow", map);
			Set(ui, "_worldUnfolded", true);
			Engine_UiWorldMapPicture.OpenMap();
			Call(ui, "CloseWorldMapFull", true);

			AssertThat(regions.IsOpen).IsFalse();
			AssertThat(list.Highlighted).IsSame(map);

			// The shut folder's row is no longer drawn.
			AssertThat(Array.IndexOf(Get<Engine_UiExpandableMenu.Item?[]>(view, "_rowItem"), region)).IsEqual(-1);
		}
		finally
		{
			Engine_UiWorldMapPicture.Reset();
			root.RemoveChild(view);
			view.Free();
			ui.Free();
		}
	}

	[TestCase(-1), RequireGodotRuntime]
	[TestCase(1)]
	public void StopsWrittenUnderAnotherPlaceAreClearedAndTheNewOnesStayPending(int openDrop)
	{
		var ui = new GameUi();
		var view = new Engine_FrontEndMenuView();
		try
		{
			var menu = new Engine_FrontEndMenu();
			var first = new Engine_UiExpandableMenu.Item("a", "x");
			var other = new Engine_UiExpandableMenu.Item("b", "x");
			menu.Add(first);
			menu.Add(other);
			view.Bind(menu);
			string?[] stops = { "Inn", "Gate" };
			Engine_UiWorldMapPicture.SetStops(other, stops, 2, 3u);
			menu.Model.DirtyLayout();
			menu.Model.Highlight(menu.Model.VisibleIndexOf(other));

			Set(ui, "_worldListView", view);
			Get<List<Engine_UiExpandableMenu.Item?>>(ui, "_worldListRoots").AddRange(new[] { first, other });
			Set(ui, "_worldSelected", 0);
			Set(ui, "_worldDrop", openDrop);
			Set(ui, "_worldDropPending", 1);
			Engine_UiMenuChooser.Publish("Stops", stops, 2, 0, 3u);
			Call(ui, "SetWorldDrop", Engine_UiMenuChooser.Current);

			AssertThat(other.Children.Count).IsEqual(0);
			AssertThat(Get<int>(ui, "_worldDropPending")).IsEqual(0);
		}
		finally
		{
			Engine_UiMenuChooser.Withdraw();
			view.Free();
			ui.Free();
		}
	}

	private sealed class BoxSource : Engine_UiSource
	{
		public override Engine_UiModel.MenuBoxState? GetMenuBox() => new(1, 0, true, false, 1u);
	}

	[TestCase, RequireGodotRuntime]
	public void ABoxBackFromBeingTheChooserIsDrawnAgainWithTheSameWords()
	{
		Engine_UiSource before = Engine_UiSource.Current;
		var view = new Engine_UiMenuBox { Theme = new Engine_UiTheme() };
		var group = new Node3D();
		view.AddChild(group);
		try
		{
			Engine_UiSource.Current = new BoxSource();
			Engine_UiDisplayBoxes.MenuOpened(
				0x1000u,
				new Engine_UiGuiBoxes.MenuBoxModel("Stops", new[] { new Engine_UiGuiBoxes.MenuOption("Inn", true) }, true),
				false);
			bool chooser = false;
			bool gone = false;
			var surface = new Engine_UiMenuBoxSurface { DrawsChooser = () => chooser, ChooserGone = () => gone };
			typeof(Engine_UiSurface<Engine_UiMenuBox>).GetProperty("View")!.GetSetMethod(true)!
				.Invoke(surface, new object[] { view });
			Set(view, "_group", group);
			Set(surface, "_joins", new Engine_UiMenuBox.Joins());
			void Frame()
			{
				Call(surface, "IsOpen", new object?[] { null });
				AssertThat((bool)Call(surface, "ApplyHost", new object?[] { null })!).IsTrue();
			}

			Frame();
			AssertThat(group.Visible).IsTrue();
			AssertThat(surface.ChooserTakesClick).IsFalse();

			chooser = true;
			Frame();
			AssertThat(group.Visible).IsFalse();
			AssertThat(surface.ChooserTakesClick).IsTrue();

			chooser = false;
			gone = true;
			Frame();
			AssertThat(group.Visible).IsTrue();
		}
		finally
		{
			Engine_UiDisplayBoxes.MenuClosed(0u);
			Engine_UiMenuChooser.Withdraw();
			Engine_UiSource.Current = before;
			view.Free();
		}
	}

	[TestCase, RequireGodotRuntime]
	public void TheHeldCursorEdgeMovesWithTheView()
	{
		var view = new Engine_FrontEndMenuView();
		Node root = ((SceneTree)Godot.Engine.GetMainLoop()).Root;
		try
		{
			root.AddChild(view);
			view.Position = Vector3.Zero;
			Set(view, "_cursorLeftOffset", (float?)-20f);
			AssertThat((float)Call(view, "CursorLeft")!).IsEqual(-20f);
			view.Position = new Vector3(300f, 0f, 0f);
			AssertThat((float)Call(view, "CursorLeft")!).IsEqual(280f);
		}
		finally
		{
			root.RemoveChild(view);
			view.Free();
		}
	}

	[TestCase]
	public void TheMapIsClosedBeforeItsResetAndHiddenUnderWhatTakesTheFrame()
	{
		string root = Path.Combine(RepoSourceHelper.RepoRoot, "Godot/src/Titles/Fable2/game");
		string ui = File.ReadAllText(Path.Combine(root, "GameUi.cs")).Replace("\r\n", "\n");
		int resets = 0;
		for (int at = ui.IndexOf("Engine_UiWorldMapPicture.Reset();", StringComparison.Ordinal); at >= 0;
			at = ui.IndexOf("Engine_UiWorldMapPicture.Reset();", at + 1, StringComparison.Ordinal), ++resets)
		{
			AssertThat(ui[(at - 200)..at]).Contains("CloseWorldMapFull(false);");
		}

		AssertThat(resets).IsEqual(2);

		foreach (string taker in new[] { "DriveFrontEndHostBox(delta) || DriveHostModMenu(delta))", "boxScreen, Fable2Input.MenuAcceptPressed" })
		{
			int from = ui.IndexOf(taker, StringComparison.Ordinal);
			AssertThat(ui[from..ui.IndexOf("return;", from, StringComparison.Ordinal)]).Contains("HideWorldMapUnderHostScreen();");
		}

		string list = File.ReadAllText(Path.Combine(root, "GameUi.WorldMapList.cs"));
		int note = list.IndexOf("private void NoteWorldChooserClick()", StringComparison.Ordinal);
		AssertThat(list[note..list.IndexOf("return;", note, StringComparison.Ordinal)]).Contains("ChooserTakesClick");
	}
}
