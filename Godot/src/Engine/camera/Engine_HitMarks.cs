using System;
using Godot;

namespace Refii.Camera;

/// <summary>
/// The live hit-direction marks of one player's view: up to <see cref="MaxMarks"/>, each fading over
/// <see cref="LifeSeconds"/>. A new hit from an attacker who already has a mark refreshes that mark; when
/// the table is full the oldest is replaced. Pure state; the arcs are drawn by <see cref="Refii.Ui.Engine_FirstPersonHitMarker"/>.
/// </summary>
public sealed class Engine_HitMarks
{
	public const int MaxMarks = 4;
	public const float LifeSeconds = 1.2f;
	public const float PeakAlpha = 0.9f;

	private readonly uint[] _attacker = new uint[MaxMarks];
	private readonly Vector3[] _where = new Vector3[MaxMarks];
	private readonly float[] _age = new float[MaxMarks];

	/// <summary>How many marks are live.</summary>
	public int Count { get; private set; }

	/// <summary>The attacker's place when it hit, Godot world.</summary>
	public Vector3 WhereAt(int index) => _where[index];

	/// <summary>The mark's alpha: <see cref="PeakAlpha"/> fading to 0 over <see cref="LifeSeconds"/>.</summary>
	public float AlphaAt(int index) => PeakAlpha * Math.Clamp(1f - (_age[index] / LifeSeconds), 0f, 1f);

	public uint AttackerAt(int index) => _attacker[index];

	/// <summary>A hit from <paramref name="attacker"/> standing at <paramref name="where"/>.</summary>
	public void Add(uint attacker, Vector3 where)
	{
		int slot = -1;
		if (attacker != 0u)
		{
			for (int i = 0; i < Count; ++i)
			{
				if (_attacker[i] == attacker)
				{
					slot = i;
					break;
				}
			}
		}

		if (slot < 0)
		{
			if (Count < MaxMarks)
			{
				slot = Count++;
			}
			else
			{
				slot = 0;
				for (int i = 1; i < Count; ++i)
				{
					if (_age[i] > _age[slot])
					{
						slot = i;
					}
				}
			}
		}

		_attacker[slot] = attacker;
		_where[slot] = where;
		_age[slot] = 0f;
	}

	/// <summary>Ages every mark and drops the expired ones.</summary>
	public void Advance(float seconds)
	{
		if (!(seconds > 0f) || !float.IsFinite(seconds))
		{
			return;
		}

		int kept = 0;
		for (int i = 0; i < Count; ++i)
		{
			_age[i] += seconds;
			if (_age[i] >= LifeSeconds)
			{
				continue;
			}

			if (kept != i)
			{
				_attacker[kept] = _attacker[i];
				_where[kept] = _where[i];
				_age[kept] = _age[i];
			}

			++kept;
		}

		Count = kept;
	}

	public void Clear() => Count = 0;
}
