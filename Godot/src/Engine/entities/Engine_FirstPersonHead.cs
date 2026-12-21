using Godot;

namespace Refii.Entities;

/// <summary>
/// A hero's head, hair and hat, gone while that hero's player has the first-person camera: the
/// camera mode the game states for the player is CAMERA_FIRST_PERSON (<see cref="Engine_FirstPersonView"/>)
/// — the game's own first-person look (the left bumper, View on the touch controls) and a
/// first-person camera override (a mod's <c>camera_override</c> hold, a quest's first-person shot)
/// alike, all of which put the camera at the head.
/// </summary>
/// <remarks>
/// FOR A FIRST PERSON THE GAME DOES NOT FADE. Where the game's cameras fade the hero the stated
/// opacity hides all of it, hair and hat included (Engine_EntityAppearance): the shipped
/// FirstPersonCamera:FrameUpdate calls FadeEntityBasedOnPositionIfNeeded(self.Player, 1.5, 0, 3),
/// which sets camera alpha max(0, (d - 0.75) / 0.75) = 0 with the camera at the head, and a
/// SimpleCamera's SourceEntityToHide and the occlusion pull-ins take the same path. A first-person
/// hold that keeps the body in view leaves that fade out (the built-in first person, which states
/// "no fade: the body stays in view"), so the hero is drawn opaque and nothing the game states
/// takes the head away from around the eye; this does, keyed on the stated mode, not the opacity,
/// so the game's own look (faded to 0 at once) is unchanged by it.
///
/// So a SkeletonModifier3D on the hero's body skeleton states, while the mode holds, the neck bone
/// (and with it the head and every face bone) hidden in its player's view, and the rig's
/// <see cref="Engine_HiddenPartModifier"/> (made beside it, kept after it) draws it at nothing there
/// after the game has posed it. Drawing only: the game's pose is never written, and the shadow proxy
/// has its own skeleton, so the shadow keeps its head. The mode is read from
/// <c>RefiiHost.camera_mode</c>, which the host hears whether or not a mod script is loaded; the
/// player is restated by the entity walk on every pass.
///
/// SPLIT SCREEN HIDES IT IN ONE VIEW (<see cref="Engine_ViewHides"/>).
/// Both views draw the one skeleton, so there the head goes by instance: a <see cref="Engine_ViewTwin"/>
/// collapsing the neck subtree — and any part a mod hides for the same player — is drawn in the
/// player's own view alone. On one view the head goes from the pose. Either player, or both, may be
/// in first person; each hero answers to its own player.
/// </remarks>
public partial class Engine_FirstPersonHead : SkeletonModifier3D
{
	public const string NodeName = "FirstPersonHead";

	private int _bone = -1;
	private int _head = -1;
	private ulong _skeletonId;
	private static readonly Engine_FirstPersonHead?[] CurrentFor = new Engine_FirstPersonHead?[3];
	private int _player;
	private Engine_HiddenPartModifier? _parts;
	private static readonly System.Collections.Generic.Dictionary<Skeleton3D, Engine_FirstPersonHead> BySkeleton = new();
	private static NodePath? _nodeNamePath;
	private static NodePath NodeNamePath => _nodeNamePath ??= new NodePath(NodeName);

	/// <summary>
	/// Gives <paramref name="skeleton"/> a head hider unless it has one, and states whose hero it is
	/// (<paramref name="player"/> 1 or 2, 0 for none); false when it has no head bone. The rig's
	/// <see cref="Engine_HiddenPartModifier"/>, which draws the head away, is made with it.
	/// </summary>
	public static bool Ensure(Skeleton3D skeleton, int player)
	{
		if (!BySkeleton.TryGetValue(skeleton, out Engine_FirstPersonHead? hider) ||
			!GodotObject.IsInstanceValid(hider))
		{
			hider = skeleton.GetNodeOrNull<Engine_FirstPersonHead>(NodeNamePath);
			if (hider is not null)
			{
				BySkeleton[skeleton] = hider;
			}
		}

		if (hider is not null)
		{
			hider._player = player;
			hider._skeletonId = skeleton.GetInstanceId();
			Claim(hider, player);
			hider._parts = Engine_HiddenPartModifier.Ensure(skeleton);
			return true;
		}

		int head = HeadBone(skeleton);
		if (head < 0)
		{
			return false;
		}

		// The back of the head and the neck are skinned to the neck bone: shrinking only the head
		// left them stretched up under the camera.
		int bone = head;
		int parent = skeleton.GetBoneParent(head);
		if (parent >= 0 && (skeleton.GetBoneName(parent).ToLowerInvariant().EndsWith("neck") ||
			Refii.Core.Engine_TitleGame.Active.Rig.Is(skeleton.GetBoneName(parent), Refii.Animations.Engine_TitleRig.RigRole.Neck)))
		{
			bone = parent;
		}

		var made = new Engine_FirstPersonHead { Name = NodeName, _bone = bone, _head = head, _player = player };
		made._skeletonId = skeleton.GetInstanceId();
		Claim(made, player);
		skeleton.AddChild(made);
		BySkeleton[skeleton] = made;
		made._parts = Engine_HiddenPartModifier.Ensure(skeleton);
		return true;
	}

	/// <summary>The latest hero rig stated for a player is the one whose head the eye follows.</summary>
	private static void Claim(Engine_FirstPersonHead hider, int player)
	{
		if (player is 1 or 2)
		{
			CurrentFor[player] = hider;
		}
	}

	public override void _ExitTree()
	{
		if (GetParent() is Skeleton3D skeleton &&
			BySkeleton.TryGetValue(skeleton, out Engine_FirstPersonHead? current) &&
			ReferenceEquals(current, this))
		{
			BySkeleton.Remove(skeleton);
		}

		if (_player is 1 or 2 && ReferenceEquals(CurrentFor[_player], this))
		{
			CurrentFor[_player] = null;
		}
	}

	public override void _ProcessModificationWithDelta(double delta)
	{
		Skeleton3D? skeleton = GetSkeleton();
		if (skeleton is null || _bone < 0 || _parts is not { } parts || !IsInstanceValid(parts))
		{
			return;
		}

		int mode = _player is 1 or 2 && Refii.Mods.ModGodot.Host is { } host ? host.camera_mode(_player) : -1;
		bool hidden = !Refii.Game.GameWorld.WorldBuildHeld &&
			Refii.Camera.Engine_CameraTransition.HidesHead(_player, Engine_FirstPersonView.HeadHidden(_player, mode));
		parts.StateHead(hidden ? _player : 0, _bone);

		// The animated head's place, as posed so far (the hidden-part modifier is kept the last child, so
		// it shrinks the neck after this reads it): the first-person eye follows it. Only while the player
		// is in first person or the eye is still easing out; two interop calls (the head's pose and the
		// skeleton's transform), nothing allocated. Only the latest hero rig stated for the player records.
		if (_head >= 0 && _player is 1 or 2 && ReferenceEquals(CurrentFor[_player], this) &&
			(mode == Engine_FirstPersonView.FirstPersonMode || Refii.Camera.Engine_FirstPersonEye.Active(_player)))
		{
			Transform3D skeletonTransform = skeleton.GlobalTransform;
			Refii.Camera.Engine_FirstPersonEye.Record(_player, skeleton.GetBoneGlobalPose(_head).Origin,
				skeletonTransform.Basis, _skeletonId, skeletonTransform.Origin);
		}
	}

	/// <summary>
	/// The head bone the face, jaw, eyes, hair and hat hang off: the topmost bone named for the
	/// head, else the title's head (<see cref="Refii.Animations.Engine_TitleRig.RigRole.Head"/>) on
	/// a skeleton whose bones are named by hash.
	/// </summary>
	private static int HeadBone(Skeleton3D skeleton)
	{
		for (int b = 0; b < skeleton.GetBoneCount(); b++)
		{
			if (!skeleton.GetBoneName(b).ToLowerInvariant().EndsWith("head"))
			{
				continue;
			}

			int parent = skeleton.GetBoneParent(b);
			if (parent < 0 || !skeleton.GetBoneName(parent).ToLowerInvariant().EndsWith("head"))
			{
				return b;
			}
		}

		return Refii.Core.Engine_TitleGame.Active.Rig.Bone(skeleton, Refii.Animations.Engine_TitleRig.RigRole.Head);
	}
}
