namespace Refii.Ui;

/// <summary>What the first-person centre dot shows about a charging spell.</summary>
public enum FirstPersonSpellCueKind
{
	/// <summary>Nothing: no spell is charging, or a gate is off.</summary>
	None,

	/// <summary>A spell cast around the hero: a wide ring at the centre.</summary>
	Area,

	/// <summary>A targeted cast: a ring on the enemy the release will hit.</summary>
	Target,
}

/// <summary>
/// THE FIRST-PERSON SPELL CUE, pure: what the centre dot adds while a spell charges, from the words the game states
/// (<c>HostBridge.StatedValue.FirstPersonSpellOne</c> and the target words, Fable2/src/vfs/src/hooks/fp_spell_aim.cpp).
/// Bit 0 of the bits is "a spell is charging in first person", bit 1 "it is a targeted cast".
/// </summary>
public static class FirstPersonSpellCue
{
	public const uint ChargingBit = 1u;
	public const uint TargetedBit = 2u;

	/// <summary>Bits 2-4: the charge level, 1..5.</summary>
	public const int LevelShift = 2;

	/// <summary>Bits 5-7: the segments to draw, 1..5.</summary>
	public const int SegmentsShift = 5;

	/// <summary>Bit 8: every tier of the charge is reached.</summary>
	public const uint FullBit = 0x100u;

	public const int MaxSegments = 5;

	/// <summary>What the dot shows: the kind, the charge as drawn, and the target's address (the release's entity).</summary>
	public readonly record struct Reading(FirstPersonSpellCueKind Kind, int Level, int Segments, bool Full, uint Target)
	{
		public static readonly Reading None = new(FirstPersonSpellCueKind.None, 0, 0, false, 0u);
	}

	/// <summary>The charge level in <paramref name="bits"/>, held to 1..5 (0 and 6..7 are out of range).</summary>
	public static int LevelOf(uint bits) => System.Math.Clamp((int)((bits >> LevelShift) & 7u), 1, MaxSegments);

	/// <summary>The segments in <paramref name="bits"/>, held to 1..5 (0 is one; 6..7 are five).</summary>
	public static int SegmentsOf(uint bits) => System.Math.Clamp((int)((bits >> SegmentsShift) & 7u), 1, MaxSegments);

	/// <summary>Whether <paramref name="bits"/> state a full charge.</summary>
	public static bool FullOf(uint bits) => (bits & FullBit) != 0u;

	/// <summary>The cue and the charge it draws: the level never exceeds the segments. None carries no charge.</summary>
	public static Reading Read(bool settingOn, bool inFirstPerson, bool hudShown, uint bits, uint target)
	{
		FirstPersonSpellCueKind kind = Cue(settingOn, inFirstPerson, hudShown, bits, target);
		if (kind == FirstPersonSpellCueKind.None)
		{
			return Reading.None;
		}

		int segments = SegmentsOf(bits);
		return new Reading(kind, System.Math.Min(LevelOf(bits), segments), segments, FullOf(bits), target);
	}

	/// <summary>
	/// None when any gate is off (the dot's setting, first person, the HUD) or the charging bit is clear; Target when the
	/// targeted bit is set and the release has a target; Area otherwise.
	/// </summary>
	public static FirstPersonSpellCueKind Cue(bool settingOn, bool inFirstPerson, bool hudShown, uint bits, uint target)
	{
		if (!settingOn || !inFirstPerson || !hudShown || (bits & ChargingBit) == 0u)
		{
			return FirstPersonSpellCueKind.None;
		}

		return (bits & TargetedBit) != 0u && target != 0u ? FirstPersonSpellCueKind.Target : FirstPersonSpellCueKind.Area;
	}
}
