using System;
using System.Collections.Generic;
using System.Linq;

namespace AzerothTrainer.Core;

public static class PerkCatalog
{
	public const string LineKey = "perk";

	public static readonly Perk[] All = new Perk[13]
	{
		new Perk
		{
			Id = "banish",
			En = "Banish",
			Zh = "放逐",
			Unlock = "zone:elwynn",
			OfficialMax = 3,
			IsCounter = true,
			Desc = "每次冒险可放逐卡牌 N 次（放逐后该牌本局不再出现，并重新发牌）"
		},
		new Perk
		{
			Id = "rerolls",
			En = "Second Thoughts",
			Zh = "三思",
			Unlock = "count:runs10",
			OfficialMax = 3,
			IsCounter = true,
			Desc = "每次冒险多 N 次免费重抽"
		},
		new Perk
		{
			Id = "skip",
			En = "Skip",
			Zh = "跳过",
			Unlock = "zone:duskwood",
			OfficialMax = 1,
			Desc = "放弃任意一手牌，改为获得一些金币"
		},
		new Perk
		{
			Id = "opening",
			En = "Opening Hand",
			Zh = "开局手牌",
			Unlock = "feat:kills2500",
			OfficialMax = 1,
			Desc = "每次冒险的第一次升级会发四张卡牌"
		},
		new Perk
		{
			Id = "veteran",
			En = "Veteran's Lessons",
			Zh = "老兵的教诲",
			Unlock = "zone:wsg",
			OfficialMax = 2,
			Desc = "天赋经验少于你最高职业的职业，天赋经验 +20% / +40%"
		},
		new Perk
		{
			Id = "keen",
			En = "Keen Eye",
			Zh = "锐眼",
			Unlock = "pieces:25",
			OfficialMax = 2,
			Desc = "首领掉落每件装备的几率 +5% / +10%"
		},
		new Perk
		{
			Id = "companion",
			En = "Companion",
			Zh = "伙伴",
			Unlock = "count:gold5k",
			OfficialMax = 1,
			Desc = "一个伙伴跟随每次冒险，帮你捡金币和经验光球"
		},
		new Perk
		{
			Id = "leash",
			En = "Long Leash",
			Zh = "长绳",
			Unlock = "count:gold5k",
			OfficialMax = 3,
			Desc = "伙伴拾取半径 +35 / +45 / +55 码"
		},
		new Perk
		{
			Id = "paws",
			En = "Quick Paws",
			Zh = "快爪",
			Unlock = "count:gold5k",
			OfficialMax = 3,
			Desc = "伙伴跑速 +20% / +40% / +60%"
		},
		new Perk
		{
			Id = "instinct_gold",
			En = "Gold-sniffer",
			Zh = "寻金者",
			Unlock = "count:gold5k",
			OfficialMax = 1,
			Desc = "本能：伙伴优先捡金币，捡到的金币价值 +10%"
		},
		new Perk
		{
			Id = "instinct_wisps",
			En = "Wisp-herder",
			Zh = "光球牧者",
			Unlock = "count:gold5k",
			OfficialMax = 1,
			Desc = "本能：伙伴优先捡经验光球，且拾取距离翻倍"
		},
		new Perk
		{
			Id = "instinct_runes",
			En = "Rune-hound",
			Zh = "符文猎犬",
			Unlock = "count:gold5k",
			OfficialMax = 1,
			Desc = "本能：伙伴也会捡战场符文，且优先去捡"
		},
		new Perk
		{
			Id = "second",
			En = "Second Companion",
			Zh = "第二个伙伴",
			Unlock = "count:gold50k",
			OfficialMax = 1,
			Desc = "第二个伙伴与第一个一起出战，有自己独立的本能"
		}
	};

	private static readonly Dictionary<string, Perk> _byId = All.ToDictionary<Perk, string, Perk>((Perk p) => p.Id, (Perk p) => p, StringComparer.Ordinal);

	public static IEnumerable<Perk> Ordered => All;

	public static Perk? Find(string id)
	{
		return _byId.GetValueOrDefault(id);
	}

	public static bool IsKnown(string id)
	{
		return _byId.ContainsKey(id);
	}

	public static Dictionary<string, int> Merge(Dictionary<string, int> fromSave)
	{
		Dictionary<string, int> dictionary = new Dictionary<string, int>(StringComparer.Ordinal);
		Perk[] all = All;
		foreach (Perk perk in all)
		{
			dictionary[perk.Id] = (fromSave.TryGetValue(perk.Id, out var value) ? value : 0);
		}
		return dictionary;
	}

	public static List<string> UnknownIn(Dictionary<string, int> fromSave)
	{
		return fromSave.Keys.Where((string k) => !_byId.ContainsKey(k)).OrderBy<string, string>((string k) => k, StringComparer.Ordinal).ToList();
	}

	public static string LevelText(Perk p, int level)
	{
		if (level <= 0)
		{
			return "未开通";
		}
		if (p.IsCounter)
		{
			return $"{level} 次 / 次冒险";
		}
		return $"{level} / {p.OfficialMax} 级" + ((level > p.OfficialMax) ? "（超过官方上限）" : "");
	}
}
