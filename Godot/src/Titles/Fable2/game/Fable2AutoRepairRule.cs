using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Refii.Host;

namespace Refii.Titles.Fable2;

/// <summary>
/// WHEN AUTO-REPAIR RUNS (9B-6a AAA-39, auto_repair_properties, Fable II only): the world map's own Repair
/// All (<c>Property:repairall:&lt;player&gt;</c>: every worn building, cheapest first, while the gold lasts,
/// with its one notice) run for the player when one of their buildings is worn. Not again for the same worn
/// set, so a purse too light for the bill does not bring the notice back every minute: only once a building's
/// bill has changed (it wore further, or was repaired and wore again), and never within
/// <see cref="MinSeconds"/> of the last run. Off, in a menu, or as an online joiner (the host's world decides
/// the joiner's buildings), it does nothing.
/// </summary>
public sealed class Fable2AutoRepairRule
{
	public const string Key = Refii.Ui.Engine_UiGameplayOptions.AutoRepairKey;

	/// <summary>The least time between two runs for one player, in seconds.</summary>
	public const double MinSeconds = 120.0;

	private string _lastWorn = string.Empty;
	private double _lastAt = double.NegativeInfinity;

	/// <summary>The worn buildings as a key: each worn one's UID and bill, in UID order; empty when none is worn.</summary>
	public static string Worn(IEnumerable<HostBridge.Property> properties)
	{
		var worn = new SortedDictionary<ulong, int>();
		foreach (HostBridge.Property property in properties)
		{
			if (property.Condition < 1f && property.RepairCost > 0)
			{
				worn[property.Uid] = property.RepairCost;
			}
		}

		var key = new StringBuilder();
		foreach ((ulong uid, int cost) in worn)
		{
			key.Append(uid.ToString("X16", CultureInfo.InvariantCulture)).Append(':')
				.Append(cost.ToString(CultureInfo.InvariantCulture)).Append(';');
		}

		return key.ToString();
	}

	/// <summary>Whether to run Repair All now for this player, given their buildings at <paramref name="now"/> seconds.</summary>
	public bool Due(IEnumerable<HostBridge.Property> properties, double now, bool enabled, bool inPlay, bool onlineClient)
	{
		if (!enabled || !inPlay || onlineClient)
		{
			return false;
		}

		string worn = Worn(properties);
		if (worn.Length == 0)
		{
			_lastWorn = string.Empty;
			return false;
		}

		if (worn == _lastWorn || now - _lastAt < MinSeconds)
		{
			return false;
		}

		_lastWorn = worn;
		_lastAt = now;
		return true;
	}
}
