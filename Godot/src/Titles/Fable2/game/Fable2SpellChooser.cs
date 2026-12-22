using System.Collections.Generic;

namespace Refii.Titles.Fable2;

/// <summary>
/// THE ABILITIES BOOK'S WHEEL CHOOSER, with no game or engine behind it: the spell highlighted in the book is put
/// on a wedge of the spell wheel (<see cref="Fable2SpellWheel"/>). The cursor steps round the seven wedges, A
/// places (a spell already on another wedge swaps), X empties the wedge, B closes.
/// </summary>
public sealed class Fable2SpellChooser
{
	/// <summary>The abilities book's Type of the first Will ability: Types 7..14 are the wheel's spells 0..7.</summary>
	public const int FirstWillAbility = 7;

	/// <summary>Whether the chooser stands.</summary>
	public bool Open { get; private set; }

	/// <summary>The player (1 or 2) whose layout it changes.</summary>
	public int Player { get; private set; }

	/// <summary>The spell type being placed.</summary>
	public int Spell { get; private set; }

	/// <summary>The wedge the cursor stands on, a sector 1..7.</summary>
	public int Cursor { get; private set; }

	/// <summary>The spells the hero knows (bit 1 &lt;&lt; type).</summary>
	public int Known { get; private set; }

	private readonly int[] _layout = new int[Fable2SpellWheel.Sectors];

	/// <summary>The layout shown, by sector.</summary>
	public IReadOnlyList<int> Layout => _layout;

	/// <summary>
	/// Opens on <paramref name="spell"/> over the stored layout (<paramref name="saved"/> null for none). The
	/// cursor starts on the spell's own wedge, else the top one.
	/// </summary>
	public void Start(int player, int spell, IReadOnlyList<int>? saved, int seen, int known)
	{
		Open = true;
		Player = player;
		Spell = spell;
		Known = known;
		Fable2SpellWheel.Reconcile(saved, seen, known, _layout);
		Cursor = Fable2SpellWheel.Clockwise[0];
		for (int sector = 1; sector < Fable2SpellWheel.Sectors; ++sector)
		{
			if (_layout[sector] == spell)
			{
				Cursor = sector;
			}
		}
	}

	/// <summary>Moves the cursor <paramref name="delta"/> wedges clockwise, wrapping.</summary>
	public void Step(int delta)
	{
		int count = Fable2SpellWheel.Clockwise.Count;
		int at = 0;
		for (int i = 0; i < count; ++i)
		{
			if (Fable2SpellWheel.Clockwise[i] == Cursor)
			{
				at = i;
			}
		}

		Cursor = Fable2SpellWheel.Clockwise[(((at + delta) % count) + count) % count];
	}

	/// <summary>Puts the cursor on <paramref name="sector"/> (the pointer's hover).</summary>
	public void Point(int sector)
	{
		if (sector >= 1 && sector < Fable2SpellWheel.Sectors)
		{
			Cursor = sector;
		}
	}

	/// <summary>Places the spell on the cursor's wedge. True when the layout changed and is to be saved.</summary>
	public bool Place() => Open && Fable2SpellWheel.Place(_layout, Cursor, Spell);

	/// <summary>Empties the cursor's wedge. True when the layout changed and is to be saved.</summary>
	public bool Clear() => Open && Fable2SpellWheel.Clear(_layout, Cursor);

	/// <summary>Takes the chooser down.</summary>
	public void Close() => Open = false;

	/// <summary>
	/// The spell type of an abilities-book row, when the acting player has learned it:
	/// <paramref name="abilityType"/> is the row's ability Type, <paramref name="known"/> their spells
	/// (bit 1 &lt;&lt; spell). -1 for any other row.
	/// </summary>
	public static int LearnedSpell(int abilityType, int known)
	{
		int spell = abilityType - FirstWillAbility;
		return spell >= 0 && spell < Fable2SpellWheel.Types && (known & (1 << spell)) != 0 ? spell : Fable2SpellWheel.Empty;
	}
}
