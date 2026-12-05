using System.Collections.Generic;
using System.Linq;

namespace AzerothTrainer.Core;

public static class CompanionRules
{
	public static readonly string[] Instincts = new string[3] { "instinct_gold", "instinct_wisps", "instinct_runes" };

	public static int Capacity(IReadOnlyDictionary<string, int> perks)
	{
		if (perks.GetValueOrDefault("companion") <= 0)
		{
			return 0;
		}
		return 1 + ((perks.GetValueOrDefault("second") > 0) ? 1 : 0);
	}

	public static string[] Excess(IReadOnlyDictionary<string, int> perks)
	{
		return Instincts.Where((string id) => perks.GetValueOrDefault(id) > 0).Skip(Capacity(perks)).ToArray();
	}

	public static string Validate(IReadOnlyDictionary<string, int> perks)
	{
		int num = Instincts.Count((string id) => perks.GetValueOrDefault(id) > 0);
		int num2 = Capacity(perks);
		if (num > num2)
		{
			return $"本能超额：已开 {num} 项，最多支持 {num2} 项。\n会导致奖励无法确认；请关闭多余本能或点右侧修复。";
		}
		return "";
	}
}
