namespace Refii.Tests.Ui;

using GdUnit4;
using Godot;
using static GdUnit4.Assertions;
using Refii.Titles.Fable2;
using Refii.Ui;

/// <summary>A block authored under a text is pushed down only when the text reaches it (the spell page's stats). Pure.</summary>
[TestSuite]
public class FlowPushTests
{
	[TestCase]
	public void ABlockStandsWhereAuthoredUntilTheTextReachesIt()
	{
		// Y up: the block's top at 0, the text ending well above it.
		AssertThat(Engine_UiOwnedBook.FlowPush(40f, 0f, 8f, 1f)).IsEqual(0f);
		AssertThat(Engine_UiOwnedBook.FlowPush(8f, 0f, 8f, 1f)).IsEqual(0f);

		// Ending below it: the block goes to the gap under the text, in the parent's units.
		AssertThat(Engine_UiOwnedBook.FlowPush(-20f, 0f, 8f, 1f)).IsEqual(-28f);
		AssertThat(Engine_UiOwnedBook.FlowPush(-20f, 0f, 8f, 2f)).IsEqual(-14f);
		AssertThat(Engine_UiOwnedBook.FlowPush(-20f, 0f, 8f, 0f)).IsEqual(0f);
	}

	[TestCase]
	public void TheSpellPageHangsItsStatsUnderTheDescription()
	{
		// Screen 14 is the abilities screen.
		Engine_UiScreenTemplate abilities = Fable2UiTemplates.AuthoredDefaults().Screens[14];
		AssertThat(abilities.FlowDownOnly).IsTrue();
		AssertThat(abilities.FlowMeasured).EndsWith(".Text.Description");
		AssertThat(abilities.FlowMoved.Count).IsEqual(1);
		AssertThat(abilities.FlowMoved[0]).IsEqual(abilities.FlowBase);
	}

	[TestCase, RequireGodotRuntime]
	public void TheTailRowsArePlacedWhenTheTextDoesNotReachTheBlock()
	{
		const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
		string[] names = { "Description", "Stats", "Amount", "Row" };
		var document = new Engine_UiScreen { Nodes = new UiNode[names.Length] };
		var host = new Node3D();
		var parts = new Node3D[names.Length];
		for (int i = 0; i < names.Length; ++i)
		{
			document.Nodes[i] = new UiNode { Ordinal = i, Name = names[i], HasAuthoredName = true, ObjectId = (uint)(i + 1) };
			parts[i] = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(10f, 10f) } };
			parts[i].SetMeta("object_id", i + 1);
			host.AddChild(parts[i]);
		}

		// The text stands far above the block; the anchor and its tail row apart from both.
		parts[0].Position = new Vector3(0f, 500f, 0f);
		parts[2].Position = new Vector3(0f, -200f, 0f);
		parts[3].Position = new Vector3(0f, -10f, 0f);
		var book = new Engine_UiOwnedBook
		{
			Document = document,
			Template = new Engine_UiScreenTemplate
			{
				FlowMeasured = "Description", FlowBase = "Stats", FlowDownOnly = true, FlowMoved = { "Stats" },
				FlowTailAnchor = "Amount", FlowTailMoved = { "Row" },
			},
		};
		var root = ((SceneTree)Godot.Engine.GetMainLoop()).Root;
		try
		{
			root.AddChild(host);
			var binding = (Engine_UiCloneBinding)typeof(Engine_UiOwnedBook).GetField("_binding", Hidden)!.GetValue(book)!;
			foreach (Node3D part in parts)
			{
				binding.Bind(part, document);
			}

			typeof(Engine_UiOwnedBook).GetMethod("FlowMeasuredText", Hidden)!.Invoke(book, null);

			AssertThat(parts[1].Position.Y).IsEqual(0f);
			AssertThat(parts[3].Position.Y).IsEqual(-200f);
		}
		finally
		{
			root.RemoveChild(host);
			host.Free();
			book.Free();
		}
	}
}
