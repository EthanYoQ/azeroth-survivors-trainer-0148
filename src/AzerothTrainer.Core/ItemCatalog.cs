using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace AzerothTrainer.Core;

public static class ItemCatalog
{
	public sealed class Cls
	{
		public string Zh = "";

		public string En = "";

		public int Id;

		public string[] Sets = Array.Empty<string>();

		public string[] Weapons = Array.Empty<string>();

		public bool HasOffhand;

		public string[] OffWeapons = Array.Empty<string>();

		public int SlotCount
		{
			get
			{
				if (!HasOffhand)
				{
					return 9;
				}
				return 10;
			}
		}

		public override string ToString()
		{
			return Zh;
		}
	}

	public static readonly string KeyHex = "617a65726f74682d7375727669766f72732f736176652f76312f9c4e27d16af013b85de2710ca936c48f";

	public static readonly string[] Slots = new string[10] { "头部", "肩部", "胸部", "腰部", "腿部", "脚部", "手腕", "手部", "主手武器", "副手武器" };

	public const int MainhandSlot = 8;

	public const int OffhandSlot = 9;

	public const int BaseSlotCount = 9;

	public static readonly string[] Tiers = new string[7] { "普通", "优秀", "精良", "史诗", "PvP", "传说", "T0.5" };

	public const int PvpTierIdx = 4;

	public const int LegendaryTierIdx = 5;

	public static readonly int[] TierDigits = new int[7] { 0, 1, 2, 3, 5, 4, 7 };

	private static Cls[] _classes = Defaults();

	public static Cls[] Classes => _classes;

	public static string Source { get; private set; } = "内置表";

	public static string SourceDetail { get; private set; } = "";

	public static bool LoadedFromExe { get; private set; }

	public static string OffhandSource { get; private set; } = "";

	private static Cls[] Defaults()
	{
		return new Cls[9]
		{
			new Cls
			{
				Zh = "战士",
				En = "warrior",
				Id = 1,
				Sets = new string[5] { "新兵", "勇气", "力量", "愤怒", "无畏" },
				Weapons = new string[5] { "破旧的阔剑", "勇气重剑", "黑手末日锯", "掠夺者巨刃", "萨弗拉斯，炎魔拉格纳罗斯之手" }
			},
			new Cls
			{
				Zh = "圣骑士",
				En = "paladin",
				Id = 2,
				Sets = new string[5] { "侍从", "光铸", "秩序之源", "审判", "救赎" },
				Weapons = new string[5] { "木槌", "侍从之锤", "光铸之锤", "光铸战锤", "灰烬使者" }
			},
			new Cls
			{
				Zh = "猎人",
				En = "hunter",
				Id = 3,
				Sets = new string[5] { "追踪者", "野兽追猎者", "巨人追猎者", "巨龙追猎者", "地穴追猎者" },
				Weapons = new string[5] { "短弓", "荒野猎弓", "龙群之弓", "安其拉步枪", "伦克达尔，上古守护者的长弓" }
			},
			new Cls
			{
				Zh = "盗贼",
				En = "rogue",
				Id = 4,
				Sets = new string[5] { "拦路贼", "迅影", "夜幕杀手", "血牙", "骨镰" },
				Weapons = new string[5] { "破旧的匕首", "刺客之刃", "迅影短刀", "黑翼短刀", "雷霆之怒，逐风者的祝福之剑" },
				HasOffhand = true,
				OffWeapons = new string[5] { "生锈的短刀", "窃贼之刃", "夜幕杀手波刃刀", "无面者之牙", "诸王之陨" }
			},
			new Cls
			{
				Zh = "牧师",
				En = "priest",
				Id = 5,
				Sets = new string[5] { "侍僧", "虔诚", "预言", "卓越", "信仰" },
				Weapons = new string[5] { "侍僧法杖", "虔诚法杖", "预言法杖", "祈福", "诅咒" }
			},
			new Cls
			{
				Zh = "萨满祭司",
				En = "shaman",
				Id = 7,
				Sets = new string[5] { "原始", "元素", "大地之怒", "无尽风暴", "碎地者" },
				Weapons = new string[5] { "尖刺棍棒", "元素之锤", "大地之怒战锤", "黑翼之锤", "毁灭之锤" },
				HasOffhand = true,
				OffWeapons = new string[5] { "圆形小盾", "饰徽盾牌", "图腾之盾", "无尽风暴之盾", "碎地者之盾" }
			},
			new Cls
			{
				Zh = "法师",
				En = "mage",
				Id = 8,
				Sets = new string[5] { "学徒", "博学者", "奥术师", "灵风", "霜火" },
				Weapons = new string[5] { "学徒法杖", "博学者法杖", "奥术师法杖", "统御法杖", "埃提耶什，守护者的传说之杖" }
			},
			new Cls
			{
				Zh = "术士",
				En = "warlock",
				Id = 9,
				Sets = new string[5] { "新手", "恐怖之雾", "恶魔之心", "复仇", "瘟疫之心" },
				Weapons = new string[5] { "新手法杖", "恐怖之雾法杖", "恶魔之心法杖", "暗影烈焰法杖", "埃提耶什，守护者的传说之杖" }
			},
			new Cls
			{
				Zh = "德鲁伊",
				En = "druid",
				Id = 11,
				Sets = new string[5] { "灌木", "野性之心", "塞纳里奥", "怒风", "梦游者" },
				Weapons = new string[5] { "多节法杖", "野性之心法杖", "塞纳里奥法杖", "月亮法杖", "埃提耶什，守护者的传说之杖" }
			}
		};
	}

	public static void Reload(string? exePath)
	{
		LoadedFromExe = false;
		Source = "内置表";
		SourceDetail = "";
		OffhandSource = "";
		if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
		{
			SourceDetail = "未指定游戏 exe";
			_classes = Defaults();
			OffhandSource = "内置表";
			return;
		}
		try
		{
			PeImage pe = new PeImage(exePath);
			uint tableRva;
			List<ClassTable.Entry> list = ClassTable.Read(pe, out tableRva);
			if (list.Count < 8)
			{
				SourceDetail = $"exe 里未认出职业表 (命中 {list.Count} 条), 用内置表";
				_classes = Defaults();
				OffhandSource = "内置表";
				return;
			}
			Cls[] array = Defaults();
			Dictionary<string, string[]> dictionary = ProbeOffhand(pe);
			List<Cls> list2 = new List<Cls>();
			using (List<ClassTable.Entry>.Enumerator enumerator = list.GetEnumerator())
			{
				Cls cls2;
				for (; enumerator.MoveNext(); list2.Add(cls2))
				{
					ClassTable.Entry e = enumerator.Current;
					Cls cls = Array.Find(array, (Cls x) => x.En == e.Token);
					string zh = cls?.Zh ?? ClassTable.ZhOf(e.Token);
					cls2 = new Cls
					{
						Zh = zh,
						En = e.Token,
						Id = e.Id,
						Sets = (cls?.Sets ?? (from i in Enumerable.Range(1, 5)
							select $"{zh}套装{i}").ToArray()),
						Weapons = (cls?.Weapons ?? (from i in Enumerable.Range(1, 5)
							select $"{zh}武器{i}").ToArray())
					};
					bool num;
					if (dictionary.Count <= 0)
					{
						if (cls == null)
						{
							continue;
						}
						num = cls.HasOffhand;
					}
					else
					{
						num = dictionary.ContainsKey(e.Token);
					}
					if (num)
					{
						cls2.HasOffhand = true;
						cls2.OffWeapons = MergeOffNames(dictionary.GetValueOrDefault(e.Token), cls?.OffWeapons, zh);
					}
				}
			}
			_classes = list2.OrderBy((Cls c) => c.Id).ToArray();
			Source = $"游戏 exe · {_classes.Length} 职业";
			SourceDetail = $"表 @RVA 0x{tableRva:X}";
			LoadedFromExe = true;
			List<Cls> list3 = _classes.Where((Cls c) => c.HasOffhand).ToList();
			OffhandSource = ((dictionary.Count > 0) ? ($"exe i18n · {list3.Count} 个双持职业: " + string.Join("/", list3.Select((Cls c) => c.Zh))) : "内置表 (exe 里没认出 weapon.*.1.*)");
		}
		catch (Exception ex)
		{
			Source = "内置表";
			SourceDetail = "exe 读取失败: " + ex.Message;
			OffhandSource = "内置表";
			_classes = Defaults();
		}
	}

	private static string[] MergeOffNames(string?[]? fromExe, string[]? builtin, string zh)
	{
		string[] array = new string[5];
		for (int i = 0; i < 5; i++)
		{
			if (fromExe != null && i < fromExe.Length && !string.IsNullOrWhiteSpace(fromExe[i]))
			{
				array[i] = fromExe[i];
				continue;
			}
			if (builtin != null && i < builtin.Length && !string.IsNullOrWhiteSpace(builtin[i]))
			{
				array[i] = builtin[i];
				continue;
			}
			array[i] = $"{zh}副手{i}";
		}
		return array;
	}

	private static Dictionary<string, string?[]> ProbeOffhand(PeImage pe)
	{
		Dictionary<string, string[]> dictionary = new Dictionary<string, string[]>();
		byte[] data = pe.Data;
		byte[] bytes = Encoding.ASCII.GetBytes("\"weapon.");
		Span<byte> span = data.AsSpan();
		int num = 0;
		while (num < data.Length)
		{
			int num2 = ((ReadOnlySpan<byte>)span.Slice(num)).IndexOf((ReadOnlySpan<byte>)bytes);
			if (num2 < 0)
			{
				break;
			}
			int i = num + num2 + bytes.Length;
			num = i;
			int num3 = i;
			for (; i < data.Length; i++)
			{
				byte b = data[i];
				if (b < 97 || b > 122)
				{
					break;
				}
			}
			if (i == num3)
			{
				continue;
			}
			string key = Encoding.ASCII.GetString(data, num3, i - num3);
			if (i + 3 > data.Length || data[i] != 46 || data[i + 1] != 49 || data[i + 2] != 46)
			{
				continue;
			}
			i += 3;
			int num4 = i;
			for (; i < data.Length; i++)
			{
				byte b = data[i];
				if (b < 48 || b > 57)
				{
					break;
				}
			}
			if (i - num4 != 1)
			{
				continue;
			}
			int num5 = data[num4] - 48;
			if (num5 > 4 || i >= data.Length || data[i] != 34)
			{
				continue;
			}
			i++;
			SkipWs(data, ref i);
			if (i >= data.Length || data[i] != 58)
			{
				continue;
			}
			i++;
			SkipWs(data, ref i);
			if (i >= data.Length || data[i] != 34)
			{
				continue;
			}
			i++;
			int num6;
			for (num6 = i; i < data.Length && data[i] != 34 && data[i] != 10 && i - num6 < 160; i++)
			{
			}
			if (i >= data.Length || data[i] != 34)
			{
				continue;
			}
			string text = Encoding.UTF8.GetString(data, num6, i - num6);
			bool flag = false;
			bool flag2 = false;
			string text2 = text;
			foreach (char c in text2)
			{
				if (c >= '一' && c <= '鿿')
				{
					flag = true;
				}
				else if (c >= '\u3040' && c <= 'ヿ')
				{
					flag2 = true;
					break;
				}
			}
			if (!(!flag || flag2) && (!dictionary.TryGetValue(key, out var value) || value[num5] == null))
			{
				if (!dictionary.TryGetValue(key, out var value2))
				{
					value2 = (dictionary[key] = new string[5]);
				}
				value2[num5] = text;
			}
		}
		return dictionary;
	}

	private static void SkipWs(byte[] d, ref int p)
	{
		while (true)
		{
			bool flag = p < d.Length;
			if (flag)
			{
				byte b = d[p];
				bool flag2 = ((b == 9 || b == 32) ? true : false);
				flag = flag2;
			}
			if (flag)
			{
				p++;
				continue;
			}
			break;
		}
	}

	public static Cls? Find(int classId)
	{
		return Array.Find(_classes, (Cls x) => x.Id == classId);
	}

	public static string ZhOf(int classId)
	{
		return Find(classId)?.Zh ?? $"未知职业({classId})";
	}

	public static int SlotCount(int classId)
	{
		return Find(classId)?.SlotCount ?? 9;
	}

	public static bool HasOffhand(int classId)
	{
		return Find(classId)?.HasOffhand ?? false;
	}

	public static int ItemId(int classId, int slot, int tierIdx)
	{
		return 100000 + classId * 1000 + slot * 100 + TierDigits[tierIdx] * 10;
	}

	public static bool TryParseId(int id, out int classId, out int slot, out int tierDigit)
	{
		classId = (slot = (tierDigit = 0));
		int num = id - 100000;
		if (num < 0 || num >= 100000 || num % 10 != 0)
		{
			return false;
		}
		classId = num / 1000;
		slot = num % 1000 / 100;
		tierDigit = num % 100 / 10;
		if (slot > 9 || (tierDigit > 5 && tierDigit != 7))
		{
			return false;
		}
		Cls cls = Find(classId);
		if (cls == null)
		{
			return false;
		}
		if (slot == 9 && !cls.HasOffhand)
		{
			return false;
		}
		return true;
	}

	public static bool IsKnownId(int id)
	{
		int classId;
		int slot;
		int tierDigit;
		return TryParseId(id, out classId, out slot, out tierDigit);
	}

	public static string DisplayName(int classId, int slot, int tierIdx)
	{
		Cls cls = Find(classId);
		if (cls == null)
		{
			return "未知装备";
		}
		if (tierIdx < 0 || tierIdx >= TierDigits.Length)
		{
			return "未知档位";
		}
		bool flag = (uint)(slot - 8) <= 1u;
		bool flag2 = flag;
		if (tierIdx == 4)
		{
			if (slot != 9)
			{
				if (!flag2)
				{
					return "PvP" + Slots[slot];
				}
				return "PvP职业武器";
			}
			return "PvP副手武器";
		}
		int num = TierDigits[tierIdx];
		if (flag2)
		{
			string[] array = ((slot == 9) ? cls.OffWeapons : cls.Weapons);
			if (num >= array.Length)
			{
				return $"{cls.Zh}装备{num}";
			}
			return array[num];
		}
		if (num >= cls.Sets.Length)
		{
			return $"{cls.Zh}装备{num}";
		}
		return cls.Sets[num] + Slots[slot];
	}
}
