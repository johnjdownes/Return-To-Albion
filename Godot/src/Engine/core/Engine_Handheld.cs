using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace Refii.Core;

/// <summary>The PC handhelds Refii recognises by name (9B-2b AAA-37).</summary>
public enum HandheldKind
{
	None,
	SteamDeck,
	RogAlly,
	LegionGo,
	MsiClaw,

	/// <summary>A handheld session that names no model: gamescope's own desktop (SteamOS on other hardware).</summary>
	Gamescope,
}

/// <summary>One battery reading: <see cref="Known"/> is false on a machine with no battery.</summary>
public readonly record struct BatteryReading(bool Known, int Percent, bool Charging)
{
	public static readonly BatteryReading None = new(false, 0, false);

	/// <summary>Whether the badge warns: a known battery at 20% or below that is not charging.</summary>
	public bool Low => Known && !Charging && Percent <= 20;
}

/// <summary>
/// PC HANDHELDS (9B-2b AAA-37): which handheld this is, from the environment Steam and gamescope set
/// (<c>SteamDeck=1</c>, <c>XDG_CURRENT_DESKTOP=gamescope</c>) and the firmware's maker and model names
/// (Linux <c>/sys/class/dmi/id</c>, Windows the BIOS keys in the registry), and the battery's charge.
/// The first run uses it to pick the handheld's screen and frame cap; the battery badge shows the charge.
/// Every title on PC; <see cref="Classify"/>, <see cref="ScreenFor"/> and <see cref="ParseLinuxBattery"/>
/// are pure.
/// </summary>
public static class Engine_Handheld
{
	/// <summary>The battery badge's setting.</summary>
	public const string BatteryBadgeKey = "handheld_battery_badge";

	/// <summary>
	/// The handheld named by <paramref name="environment"/> and the firmware's <paramref name="vendor"/> and
	/// <paramref name="product"/>. A named model wins over the environment, so SteamOS on an Ally reads as an Ally.
	/// </summary>
	public static HandheldKind Classify(IReadOnlyDictionary<string, string?> environment, string? vendor, string? product)
	{
		string make = (vendor ?? string.Empty).Trim();
		string model = (product ?? string.Empty).Trim();
		if (Has(make, "valve") && (Has(model, "jupiter") || Has(model, "galileo")))
		{
			return HandheldKind.SteamDeck;
		}

		if (Has(make, "asus") && (Has(model, "rc71l") || Has(model, "rc72l") || Has(model, "rog ally")))
		{
			return HandheldKind.RogAlly;
		}

		if (Has(make, "lenovo") && (Has(model, "83e1") || Has(model, "83n0") || Has(model, "83n1") || Has(model, "legion go")))
		{
			return HandheldKind.LegionGo;
		}

		if (Has(make, "micro-star") || Has(make, "msi"))
		{
			if (Has(model, "claw"))
			{
				return HandheldKind.MsiClaw;
			}
		}

		if (environment.TryGetValue("SteamDeck", out string? deck) && deck?.Trim() == "1")
		{
			return HandheldKind.SteamDeck;
		}

		if (environment.TryGetValue("XDG_CURRENT_DESKTOP", out string? desktop) && Has(desktop ?? string.Empty, "gamescope"))
		{
			return HandheldKind.Gamescope;
		}

		return HandheldKind.None;
	}

	/// <summary>
	/// The screen a handheld's first run sets up for: 1280x800 on a 16:10 panel (Steam Deck, Legion Go),
	/// 1280x720 on any other (the 16:9 Ally and Claw), so a 1080p handheld runs at a resolution it scales evenly.
	/// </summary>
	public static (int Width, int Height) ScreenFor(int width, int height) =>
		width > 0 && height > 0 && width * 10 == height * 16 ? (1280, 800) : (1280, 720);

	/// <summary>A readable name for <paramref name="kind"/>, for the launcher's notes and the log.</summary>
	public static string Name(HandheldKind kind) => kind switch
	{
		HandheldKind.SteamDeck => "Steam Deck",
		HandheldKind.RogAlly => "ROG Ally",
		HandheldKind.LegionGo => "Legion Go",
		HandheldKind.MsiClaw => "MSI Claw",
		HandheldKind.Gamescope => "a gamescope handheld",
		_ => "not a handheld",
	};

	private static HandheldKind? _detected;

	/// <summary>This machine's handheld, read once.</summary>
	public static HandheldKind Detected => _detected ??= Detect();

	/// <summary>Reads the environment and the firmware's names and classifies them; never throws.</summary>
	public static HandheldKind Detect()
	{
		try
		{
			var environment = new Dictionary<string, string?>(StringComparer.Ordinal)
			{
				["SteamDeck"] = Environment.GetEnvironmentVariable("SteamDeck"),
				["XDG_CURRENT_DESKTOP"] = Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP"),
			};
			(string? vendor, string? product) = FirmwareNames();
			return Classify(environment, vendor, product);
		}
		catch (Exception)
		{
			return HandheldKind.None;
		}
	}

	private static (string? Vendor, string? Product) FirmwareNames()
	{
		if (OperatingSystem.IsLinux())
		{
			return (ReadSmall("/sys/class/dmi/id/sys_vendor"),
				ReadSmall("/sys/class/dmi/id/product_name") + " " + ReadSmall("/sys/class/dmi/id/board_name"));
		}

		if (OperatingSystem.IsWindows())
		{
			const string Bios = @"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS";
			return (Microsoft.Win32.Registry.GetValue(Bios, "SystemManufacturer", null) as string,
				(Microsoft.Win32.Registry.GetValue(Bios, "SystemProductName", null) as string) + " "
				+ (Microsoft.Win32.Registry.GetValue(Bios, "BaseBoardProduct", null) as string));
		}

		return (null, null);
	}

	/// <summary>
	/// A Linux battery from its <c>capacity</c> and <c>status</c> files' text: unknown when the capacity is
	/// not a number. "Charging" and "Full" count as on the charger.
	/// </summary>
	public static BatteryReading ParseLinuxBattery(string? capacity, string? status)
	{
		if (!int.TryParse((capacity ?? string.Empty).Trim(), System.Globalization.NumberStyles.Integer,
			System.Globalization.CultureInfo.InvariantCulture, out int percent))
		{
			return BatteryReading.None;
		}

		string state = (status ?? string.Empty).Trim();
		bool charging = state.Equals("Charging", StringComparison.OrdinalIgnoreCase)
			|| state.Equals("Full", StringComparison.OrdinalIgnoreCase);
		return new BatteryReading(true, Math.Clamp(percent, 0, 100), charging);
	}

	/// <summary>
	/// A Windows battery from <c>GetSystemPowerStatus</c>'s fields: unknown when there is no system battery
	/// (flag 128) or the percent is unknown (255).
	/// </summary>
	public static BatteryReading ParseWindowsBattery(byte acLineStatus, byte batteryFlag, byte lifePercent)
	{
		if ((batteryFlag & 128) != 0 || batteryFlag == 255 || lifePercent > 100)
		{
			return BatteryReading.None;
		}

		return new BatteryReading(true, lifePercent, acLineStatus == 1 || (batteryFlag & 8) != 0);
	}

	/// <summary>The battery's charge now; <see cref="BatteryReading.None"/> on a machine without one. Never throws.</summary>
	public static BatteryReading ReadBattery()
	{
		try
		{
			if (OperatingSystem.IsLinux())
			{
				const string Supplies = "/sys/class/power_supply";
				if (!Directory.Exists(Supplies))
				{
					return BatteryReading.None;
				}

				foreach (string supply in Directory.GetDirectories(Supplies))
				{
					if (!string.Equals(ReadSmall(Path.Combine(supply, "type")), "Battery", StringComparison.OrdinalIgnoreCase)
						|| string.Equals(ReadSmall(Path.Combine(supply, "scope")), "Device", StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}

					BatteryReading reading = ParseLinuxBattery(ReadSmall(Path.Combine(supply, "capacity")),
						ReadSmall(Path.Combine(supply, "status")));
					if (reading.Known)
					{
						return reading;
					}
				}

				return BatteryReading.None;
			}

			if (OperatingSystem.IsWindows() && GetSystemPowerStatus(out SystemPowerStatus status))
			{
				return ParseWindowsBattery(status.AcLineStatus, status.BatteryFlag, status.BatteryLifePercent);
			}
		}
		catch (Exception)
		{
		}

		return BatteryReading.None;
	}

	private static bool Has(string text, string part) => text.Contains(part, StringComparison.OrdinalIgnoreCase);

	private static string? ReadSmall(string path)
	{
		try
		{
			return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
		}
		catch (Exception)
		{
			return null;
		}
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct SystemPowerStatus
	{
		public byte AcLineStatus;
		public byte BatteryFlag;
		public byte BatteryLifePercent;
		public byte SystemStatusFlag;
		public int BatteryLifeTime;
		public int BatteryFullLifeTime;
	}

	[DllImport("kernel32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool GetSystemPowerStatus(out SystemPowerStatus status);
}
