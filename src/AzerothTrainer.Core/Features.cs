using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace AzerothTrainer.Core;

public static class Features
{
	public static readonly string SettingsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AzerothTrainer");

	private const int SettingsVersion = 2;

	private static readonly string[] SafeKeys = new string[8] { "speed", "luck", "crit", "armor", "xp", "talxp", "drop", "rgold" };

	public static bool Migrated { get; private set; }

	public static bool IsSafePreset(string key)
	{
		return Array.IndexOf(SafeKeys, key) >= 0;
	}

	internal static IReadOnlyList<string> SafeKeysForTest()
	{
		return SafeKeys;
	}

	public static List<Feature> Defaults()
	{
		return new List<Feature>
		{
			new Feature
			{
				Key = "speed",
				Name = "移速增强",
				Hotkey = "Ctrl+1",
				Kind = FeatureKind.FloatAdd,
				OnValue = 0.3f,
				OffValue = 0f,
				Min = 0f,
				Max = 1.2f,
				Unit = "+%",
				Hint = "面板速度加成, 上限受移速上限约束",
				DefaultOn = IsSafePreset("speed")
			},
			new Feature
			{
				Key = "haste",
				Name = "急速(冷却)",
				Hotkey = "Ctrl+U",
				Kind = FeatureKind.Haste,
				OnValue = 0.15f,
				OffValue = 0f,
				Min = 0f,
				Max = 0.9f,
				Unit = "+%",
				Hint = "把冷却时间乘 (1 − 设定值): 0.15 = 冷却变成原来的 85%。\n乘在游戏算好的倍率上, 与装备叠加: 饰品 11% 时未开约 10%, 给 0.10 显示 19%, 给 0.15 显示 23%, 给 0.50 显示 55% (均实测)。\n作用于所有技能的冷却计算, 已到最低冷却的技能不会更短",
				DefaultOn = false
			},
			new Feature
			{
				Key = "luck",
				Name = "幸运增强",
				Hotkey = "Ctrl+2",
				Kind = FeatureKind.FloatAdd,
				OnValue = 0.5f,
				OffValue = 0f,
				Min = 0f,
				Max = 3f,
				Unit = "+%",
				Hint = "掉落品质判定加权",
				DefaultOn = IsSafePreset("luck")
			},
			new Feature
			{
				Key = "crit",
				Name = "暴击基础",
				Hotkey = "Ctrl+3",
				Kind = FeatureKind.CritBase,
				OnValue = 0.15f,
				OffValue = 0.05f,
				Min = 0.05f,
				Max = 1f,
				Unit = "",
				Hint = "绝对值: 0.15=基础15%, 关=官方5%",
				DefaultOn = IsSafePreset("crit")
			},
			new Feature
			{
				Key = "armor",
				Name = "护甲增强",
				Hotkey = "Ctrl+4",
				Kind = FeatureKind.FloatAdd,
				OnValue = 0.2f,
				OffValue = 0f,
				Min = 0f,
				Max = 0.8f,
				Unit = "+%",
				Hint = "减伤加成, 0.8≈伪无敌",
				DefaultOn = IsSafePreset("armor")
			},
			new Feature
			{
				Key = "dmg",
				Name = "伤害增强",
				Hotkey = "Ctrl+5",
				Kind = FeatureKind.FloatAdd,
				OnValue = 1f,
				OffValue = 0f,
				Min = 0f,
				Max = 20f,
				Unit = "+%",
				Hint = "伤害乘区加成, 拉满≈一击必杀",
				DefaultOn = IsSafePreset("dmg")
			},
			new Feature
			{
				Key = "maxhp",
				Name = "最大生命",
				Hotkey = "Ctrl+6",
				Kind = FeatureKind.FloatAdd,
				OnValue = 100f,
				OffValue = 0f,
				Min = 0f,
				Max = 10000f,
				Unit = "HP",
				Hint = "绝对生命值加成, 加上限自动回差值",
				DefaultOn = IsSafePreset("maxhp")
			},
			new Feature
			{
				Key = "xp",
				Name = "经验倍率",
				Hotkey = "Ctrl+7",
				Kind = FeatureKind.FloatAdd,
				OnValue = 0.15f,
				OffValue = 0f,
				Min = 0f,
				Max = 9f,
				Unit = "+%",
				Hint = "结算真用它; 面板经验行也会显示",
				DefaultOn = IsSafePreset("xp")
			},
			new Feature
			{
				Key = "talxp",
				Name = "天赋经验",
				Hotkey = "Ctrl+8",
				Kind = FeatureKind.TalxpMult,
				OnValue = 1.2f,
				OffValue = 1f,
				Min = 1f,
				Max = 10f,
				Unit = "×",
				Hint = "局末天赋经验倍率",
				DefaultOn = IsSafePreset("talxp")
			},
			new Feature
			{
				Key = "targets",
				Name = "目标数",
				Hotkey = "Ctrl+9",
				Kind = FeatureKind.IntAdd,
				OnValue = 1f,
				OffValue = 0f,
				Min = 0f,
				Max = 100f,
				Unit = "+",
				Hint = "额外目标数(整数)",
				DefaultOn = IsSafePreset("targets")
			},
			new Feature
			{
				Key = "pickup",
				Name = "拾取范围",
				Hotkey = "Ctrl+0",
				Kind = FeatureKind.FloatAdd,
				OnValue = 5f,
				OffValue = 0f,
				Min = 0f,
				Max = 60f,
				Unit = "码",
				Hint = "拾取半径绝对加值 (基数9码)",
				DefaultOn = IsSafePreset("pickup")
			},
			new Feature
			{
				Key = "echo",
				Name = "回响",
				Hotkey = "Ctrl+Q",
				Kind = FeatureKind.FloatAdd,
				OnValue = 0.2f,
				OffValue = 0f,
				Min = 0f,
				Max = 2f,
				Unit = "+%",
				Hint = "技能二次施放概率",
				DefaultOn = IsSafePreset("echo")
			},
			new Feature
			{
				Key = "regen",
				Name = "回复增强",
				Hotkey = "Ctrl+W",
				Kind = FeatureKind.FloatAdd,
				OnValue = 1f,
				OffValue = 0f,
				Min = 0f,
				Max = 50f,
				Unit = "",
				Hint = "生命回复加成",
				DefaultOn = IsSafePreset("regen")
			},
			new Feature
			{
				Key = "area",
				Name = "范围增强",
				Hotkey = "Ctrl+E",
				Kind = FeatureKind.FloatAdd,
				OnValue = 0.2f,
				OffValue = 0f,
				Min = 0f,
				Max = 3f,
				Unit = "+%",
				Hint = "效果范围加成",
				DefaultOn = IsSafePreset("area")
			},
			new Feature
			{
				Key = "drop",
				Name = "掉落必掉",
				Hotkey = "Ctrl+R",
				Kind = FeatureKind.DropTable,
				OnValue = 1f,
				OffValue = 0f,
				Min = 0.2f,
				Max = 1f,
				Unit = "",
				Hint = "6 个掉率档位全部拉满",
				DefaultOn = IsSafePreset("drop")
			},
			new Feature
			{
				Key = "speedcap",
				Name = "移速上限解锁",
				Hotkey = "Ctrl+T",
				Kind = FeatureKind.SpeedCap,
				OnValue = 3f,
				OffValue = 2.2f,
				Min = 2.2f,
				Max = 6f,
				Unit = "",
				Hint = "移速倍率上限 2.2→3.0",
				DefaultOn = IsSafePreset("speedcap")
			},
			new Feature
			{
				Key = "leech",
				Name = "全职业吸血",
				Hotkey = "Ctrl+Y",
				Kind = FeatureKind.LeechTable,
				OnValue = 0.05f,
				OffValue = 0f,
				Min = 0f,
				Max = 1f,
				Unit = "",
				Hint = "职业表生命偷取统一改为设定值，0.05 = 5%；下局生效，关闭恢复当前版本各职业原值",
				DefaultOn = IsSafePreset("leech")
			},
			new Feature
			{
				Key = "rgold",
				Name = "金币加成(种族)",
				Hotkey = "Ctrl+I",
				Kind = FeatureKind.RacialGold,
				OnValue = 0.2f,
				OffValue = 0f,
				Min = 0f,
				Max = 5f,
				Unit = "+%",
				Hint = "所有种族被动额外追加金币加成(原被动保留); 开局/下一局生效, 悬停面板可见",
				DefaultOn = IsSafePreset("rgold")
			},
			new Feature
			{
				Key = "gold",
				Name = "金币锁定",
				Hotkey = "Ctrl+J",
				Kind = FeatureKind.PlayerGold,
				OnValue = 999999f,
				OffValue = 0f,
				Min = 0f,
				Max = 9999999f,
				Decimals = 0,
				Step = 100f,
				Unit = "枚",
				Hint = "把金币锁在设定值 (每 0.4 秒重写一次)。进入冒险、拿到玩家结构后生效;\n用在商店/重铸上不会掉下去。取消勾选 = 停止锁定, 金币保持当前值",
				DefaultOn = IsSafePreset("gold")
			},
			new Feature
			{
				Key = "reroll",
				Name = "无限重抽",
				Hotkey = "Ctrl+K",
				Kind = FeatureKind.PlayerReroll,
				OnValue = 99f,
				OffValue = 0f,
				Min = 0f,
				Max = 9999f,
				Decimals = 0,
				Step = 1f,
				Unit = "次",
				Hint = "把「重抽」剩余次数锁在设定值 (每 0.4 秒重写一次, 可填 0~9999)。\n进入冒险后生效 —— 每次升级弹出选牌界面都会重新填满",
				DefaultOn = IsSafePreset("reroll")
			},
			new Feature
			{
				Key = "banish",
				Name = "无限放逐",
				Hotkey = "Ctrl+B",
				Kind = FeatureKind.PlayerBanish,
				OnValue = 99f,
				OffValue = 0f,
				Min = 0f,
				Max = 9999f,
				Decimals = 0,
				Step = 1f,
				Unit = "次",
				Hint = "把「放逐」剩余次数锁在设定值 (每 0.4 秒重写一次, 可填 0~9999)。\n放逐按钮只在升级选牌界面出现; 改完要点一张牌离开界面, 下次进来就能看到新数字",
				DefaultOn = IsSafePreset("banish")
			}
		};
	}

	public static string SafeSummary()
	{
		List<string> list = new List<string>();
		foreach (Feature item2 in Defaults())
		{
			if (IsSafePreset(item2.Key))
			{
				List<string> list2 = list;
				string key = item2.Key;
				string item = ((key == "drop") ? "掉落必掉" : ((!(key == "talxp")) ? ((!(item2.Unit == "+%")) ? $"{item2.Name} {item2.OnValue * 100f:0.##}%" : $"{item2.Name} +{item2.OnValue * 100f:0.##}%") : $"天赋经验 ×{item2.OnValue:0.##}"));
				list2.Add(item);
			}
		}
		return string.Join(" / ", list) + "，其余关闭";
	}

	public static void Load(List<Feature> feats)
	{
		Migrated = false;
		try
		{
			string path = Path.Combine(SettingsDir, "settings.json");
			if (!File.Exists(path))
			{
				return;
			}
			using JsonDocument jsonDocument = JsonDocument.Parse(File.ReadAllText(path));
			foreach (Feature feat in feats)
			{
				if (jsonDocument.RootElement.TryGetProperty(feat.Key, out var value))
				{
					feat.Enabled = value.GetProperty("on").GetBoolean();
					feat.Value = value.GetProperty("val").GetSingle();
				}
			}
			if (((!jsonDocument.RootElement.TryGetProperty("ver", out var value2) || !value2.TryGetInt32(out var value3)) ? 1 : value3) >= 2)
			{
				return;
			}
			Dictionary<string, Feature> dictionary = Defaults().ToDictionary((Feature x) => x.Key);
			foreach (Feature feat2 in feats)
			{
				string key = feat2.Key;
				float num = ((key == "crit") ? 0.2f : ((!(key == "armor")) ? float.NaN : 0.25f));
				float num2 = num;
				if (!float.IsNaN(num2) && Math.Abs(feat2.Value - num2) < 0.0001f)
				{
					feat2.Value = dictionary[feat2.Key].OnValue;
					Migrated = true;
				}
			}
		}
		catch
		{
		}
	}

	public static void Save(List<Feature> feats, string exePath)
	{
		Directory.CreateDirectory(SettingsDir);
		string path = Path.Combine(SettingsDir, "settings.json");
		Dictionary<string, object> dictionary = new Dictionary<string, object>
		{
			["ver"] = 2,
			["exe"] = exePath
		};
		foreach (Feature feat in feats)
		{
			dictionary[feat.Key] = new Dictionary<string, object>
			{
				["on"] = feat.Enabled,
				["val"] = feat.Value
			};
		}
		File.WriteAllText(path, JsonSerializer.Serialize(dictionary, new JsonSerializerOptions
		{
			WriteIndented = true
		}));
	}
}
