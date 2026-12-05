using System.Collections.Generic;

namespace AzerothTrainer.Core;

public sealed class ScholomanceCatalog
{
	private static readonly Dictionary<string, int[]> NamesByClass = new Dictionary<string, int[]>
	{
		["warrior"] = new int[9] { 21999, 22001, 21997, 21994, 22000, 21995, 21996, 21998, 13348 },
		["paladin"] = new int[9] { 22091, 22093, 22089, 22086, 22092, 22087, 22088, 22090, 18717 },
		["hunter"] = new int[9] { 22013, 22016, 22060, 22010, 22017, 22061, 22011, 22015, 18680 },
		["rogue"] = new int[10] { 22005, 22008, 22009, 22002, 22007, 22003, 22004, 22006, 15806, 13368 },
		["priest"] = new int[9] { 22080, 22082, 22083, 22078, 22085, 22084, 22079, 22081, 22394 },
		["shaman"] = new int[10] { 22097, 22101, 22102, 22098, 22100, 22096, 22095, 22099, 2243, 13375 },
		["mage"] = new int[9] { 22065, 22068, 22069, 22062, 22067, 22064, 22063, 22066, 18534 },
		["warlock"] = new int[9] { 22074, 22073, 22075, 22070, 22072, 22076, 22071, 22077, 13937 },
		["druid"] = new int[9] { 22109, 22112, 22113, 22106, 22111, 22107, 22108, 22110, 943 }
	};

	private readonly Dictionary<(string Class, int Slot), string> names = new Dictionary<(string, int), string>();

	public string? Name(string token, int slot)
	{
		return names.GetValueOrDefault((token, slot));
	}

	public static ScholomanceCatalog? FromLocale(Dictionary<string, string> locale)
	{
		if (locale.GetValueOrDefault("zone.scholomance.name") != "通灵学院" || locale.GetValueOrDefault("rarity.7") != "T0.5")
		{
			return null;
		}
		ScholomanceCatalog scholomanceCatalog = new ScholomanceCatalog();
		foreach (var (text2, array2) in NamesByClass)
		{
			if (!locale.ContainsKey("set." + text2 + ".7"))
			{
				return null;
			}
			for (int i = 0; i < array2.Length; i++)
			{
				if (!locale.TryGetValue($"t05.{array2[i]}", out string value) || string.IsNullOrWhiteSpace(value))
				{
					return null;
				}
				scholomanceCatalog.names.Add((text2, i), value);
			}
		}
		return scholomanceCatalog;
	}
}
