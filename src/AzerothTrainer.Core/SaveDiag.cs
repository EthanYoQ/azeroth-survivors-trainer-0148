using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace AzerothTrainer.Core;

public static class SaveDiag
{
	public static readonly string[] KnownKeys = new string[20]
	{
		"pick", "open", "items", "equip", "look", "talent", "seen", "ach", "achat", "stat",
		"beat", "perk", "hero", "pets", "marks", "hbeat", "stars", "tabard", "races", "resets"
	};

	public static string DefaultSavePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "wenilla-rogue", "characters.txt");

	public static string Summary(string savePath, string? exePath)
	{
		StringBuilder stringBuilder = new StringBuilder();
		try
		{
			FileInfo fileInfo = new FileInfo(savePath);
			stringBuilder.Append(fileInfo.Exists ? $"存档 {fileInfo.Length:N0}B · {fileInfo.LastWriteTime:MM-dd HH:mm}" : "存档不存在");
			stringBuilder.Append(" · 职业表 ").Append(ItemCatalog.Source);
			var (num, num2) = BackupCounts(savePath);
			if (num2 > 0 || num > 0)
			{
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(15, 2, stringBuilder2);
				handler.AppendLiteral(" · 备份 sav ");
				handler.AppendFormatted(num2);
				handler.AppendLiteral("/bak ");
				handler.AppendFormatted(num);
				stringBuilder2.Append(ref handler);
			}
		}
		catch (Exception ex)
		{
			stringBuilder.Append("诊断失败: ").Append(ex.Message);
		}
		return stringBuilder.ToString();
	}

	private static (int bak, int sav) BackupCounts(string savePath)
	{
		int item = 0;
		int item2 = 0;
		try
		{
			string directoryName = Path.GetDirectoryName(savePath);
			string fileName = Path.GetFileName(savePath);
			if (Directory.Exists(directoryName))
			{
				item = Directory.GetFiles(directoryName, fileName + ".bak-*").Length;
			}
			string path = Path.Combine(directoryName, "Saves");
			if (Directory.Exists(path))
			{
				item2 = Directory.GetFiles(path, "*.sav").Length;
			}
		}
		catch
		{
		}
		return (bak: item, sav: item2);
	}

	public static string Build(string savePath, string? exePath)
	{
		StringBuilder sb = new StringBuilder();
		L("=========== 艾泽拉斯幸存者 · 存档诊断 ===========");
		L("时间: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
		L();
		L("[1] 游戏 exe");
		L("  路径: " + (string.IsNullOrWhiteSpace(exePath) ? "(未设置)" : exePath));
		try
		{
			if (!string.IsNullOrWhiteSpace(exePath) && File.Exists(exePath))
			{
				FileInfo fileInfo = new FileInfo(exePath);
				L($"  大小: {fileInfo.Length:N0} 字节 · 修改 {fileInfo.LastWriteTime:yyyy-MM-dd HH:mm}");
				L("  (exe 内没有可靠的版本串, 版本请以游戏标题为准; 上面的 大小+时间 就是版本指纹)");
			}
			else
			{
				L("  ⚠ 文件不存在 —— 存档编辑不依赖它, 但职业表会退回内置表");
			}
		}
		catch (Exception ex)
		{
			L("  读取失败: " + ex.Message);
		}
		ItemCatalog.Reload(exePath);
		L("  职业表: " + ItemCatalog.Source);
		L("    " + string.Join("  ", ItemCatalog.Classes.Select((ItemCatalog.Cls c) => $"{c.Id}={c.En}")));
		if (ItemCatalog.SourceDetail.Length > 0)
		{
			L("    " + ItemCatalog.SourceDetail);
		}
		L("    注意: 游戏没有 6 号职业, 萨满=7 法师=8 术士=9 (旧版修改器写错成 6/7/8)");
		List<ItemCatalog.Cls> list = ItemCatalog.Classes.Where((ItemCatalog.Cls c) => c.HasOffhand).ToList();
		L("  副手职业: " + ((list.Count == 0) ? "无" : string.Join(" ", list.Select((ItemCatalog.Cls c) => $"{c.Id}({c.Zh} {c.SlotCount}行)"))));
		if (ItemCatalog.OffhandSource.Length > 0)
		{
			L("    " + ItemCatalog.OffhandSource);
		}
		L();
		L("[2] 存档文件");
		L("  路径: " + savePath);
		SaveCrypto.SaveBlob saveBlob = null;
		try
		{
			FileInfo fileInfo2 = new FileInfo(savePath);
			if (!fileInfo2.Exists)
			{
				L("  ⚠ 文件不存在 —— 请先启动游戏进一次主菜单, 让它生成存档");
				L();
				L("  已找到的同类文件:");
				string directoryName = Path.GetDirectoryName(savePath);
				if (Directory.Exists(directoryName))
				{
					foreach (string item in Directory.GetFiles(directoryName, "characters*").Take(10))
					{
						L("    " + Path.GetFileName(item) + $"  {new FileInfo(item).Length:N0}B");
					}
				}
				return sb.ToString();
			}
			L($"  大小: {fileInfo2.Length:N0} 字节 · 修改 {fileInfo2.LastWriteTime:yyyy-MM-dd HH:mm:ss}");
		}
		catch (Exception ex2)
		{
			L("  读取失败: " + ex2.Message);
			return sb.ToString();
		}
		try
		{
			saveBlob = SaveCrypto.Load(savePath);
			string plaintext = saveBlob.Plaintext;
			L($"  解密: ✓ tag 校验通过 · 明文 {Encoding.UTF8.GetByteCount(plaintext):N0} 字节 / {plaintext.Split('\n').Length} 行");
			L("  首行: " + FirstLine(plaintext, 90));
		}
		catch (Exception ex3)
		{
			L("  解密: ✗ " + ex3.Message);
			L("  → 若是「tag 校验失败」, 说明密钥变了; 若是「不是 RSE1 格式」, 说明存档位置/格式改了。");
			return sb.ToString();
		}
		L();
		SaveDocument saveDocument = SaveDocument.Parse(saveBlob.Plaintext);
		List<string> lines = saveDocument.Lines;
		L("[3] 行类型统计");
		List<(string key, int n)> list2 = new List<(string key, int n)>();
		foreach (string item2 in lines)
		{
			string key = item2.Split('|')[0];
			if (key.Length != 0)
			{
				int num = list2.FindIndex(((string key, int n) x) => x.key == key);
				if (num < 0)
				{
					list2.Add((key, 1));
				}
				else
				{
					list2[num] = (key, list2[num].Item2 + 1);
				}
			}
		}
		L("  " + string.Join("  ", list2.Select<(string, int), string>(((string key, int n) c) => $"{c.key}×{c.n}")));
		List<string> list3 = (from c in list2
			where !((ReadOnlySpan<string>)KnownKeys).Contains(c.key)
			select c.key).ToList();
		L("  未识别行类型: " + ((list3.Count == 0) ? "无" : (string.Join(", ", list3) + "  (会原样保留, 不会被改)")));
		L();
		L("[4] 职业相关");
		List<int> list4 = (from t in saveDocument.GetTalents()
			select t.classId).ToList();
		L("  天赋行职业: " + ((list4.Count == 0) ? "无" : string.Join(" ", list4.Select((int id) => $"{id}({ItemCatalog.ZhOf(id)})"))));
		int result;
		List<int> list5 = (from l in lines
			where l.StartsWith("hero|")
			select l.Split('|') into p
			where p.Length >= 2 && int.TryParse(p[1], out result)
			select int.Parse(p[1])).ToList();
		L("  hero 行职业: " + ((list5.Count == 0) ? "无" : string.Join(" ", list5.Select((int id) => $"{id}({ItemCatalog.ZhOf(id)})"))));
		List<int> list6 = (from id in list4.Concat(list5).Distinct()
			where ItemCatalog.Find(id) == null
			select id).ToList();
		if (list6.Count > 0)
		{
			L("  ⚠ 未识别职业 ID: " + string.Join(", ", list6) + " —— 旧版修改器会在这里抛");
			L("    \"Sequence contains no matching element\", 新版会跳过并在界面提示。");
		}
		else
		{
			L("  ✓ 存档里所有职业 ID 都能识别");
		}
		L();
		L("[5] 装备收藏");
		HashSet<int> items = saveDocument.GetItems();
		List<int> list7 = items.Where(ItemCatalog.IsKnownId).ToList();
		List<int> list8 = (from x in items
			where !ItemCatalog.IsKnownId(x)
			orderby x
			select x).ToList();
		L($"  总数 {items.Count} 件 · 可识别 {list7.Count} · 未识别 {list8.Count}");
		int classId;
		int slot;
		int tierDigit;
		IOrderedEnumerable<IGrouping<int, int>> source = from id in list7
			group id by ItemCatalog.TryParseId(id, out classId, out slot, out tierDigit) ? classId : 0 into g
			orderby g.Key
			select g;
		L("  按职业: " + string.Join(" / ", source.Select((IGrouping<int, int> g) => $"{ItemCatalog.ZhOf(g.Key)} {g.Count()}")));
		if (list8.Count > 0)
		{
			L("  ⚠ 未识别 ID (新版写回时会原样保留, 不会被删):");
			L("    " + string.Join(",", list8.Take(40)) + ((list8.Count > 40) ? " …" : ""));
		}
		int num2 = lines.Count((string l) => l.StartsWith("equip|"));
		int value = lines.Count((string l) => l.StartsWith("look|"));
		int value2 = num2;
		L($"  equip 行 {value2} · look 行 {value}");
		List<int> list9 = (from x in list7
			where ItemCatalog.TryParseId(x, out classId, out slot, out tierDigit) && slot == 9
			orderby x
			select x).ToList();
		L($"  副手武器 {list9.Count} 件" + ((list9.Count > 0) ? ("  " + string.Join(",", list9)) : "  (没有副手装备, 或该存档没练双持职业)"));
		List<string> list10 = (from kv in lines.Where((string l) => l.StartsWith("equip|")).SelectMany((string l) => l.Split('|').Skip(2)).SelectMany((string f) => f.Split(',', StringSplitOptions.RemoveEmptyEntries))
			where kv.StartsWith("16:")
			select kv).ToList();
		if (list10.Count > 0)
		{
			L("  已穿戴副手(equip 键 16): " + string.Join(" ", list10));
		}
		L();
		L("[5b] 特权（perk 行 · 放逐/三思 = 每次冒险的次数）");
		Dictionary<string, int> perks = saveDocument.GetPerks();
		if (perks.Count == 0)
		{
			L("  存档里没有 perk 行 —— 一个特权都没开通。");
			L("  修改器可以直接在「特权」区填数字, 写回时会自动新建这一行。");
		}
		else
		{
			foreach (Perk item3 in PerkCatalog.Ordered)
			{
				int valueOrDefault = perks.GetValueOrDefault(item3.Id);
				string value3 = ((valueOrDefault <= 0) ? "未开通" : PerkCatalog.LevelText(item3, valueOrDefault));
				L($"    {item3.Zh,-6}({item3.Id,-14}) {value3}{((valueOrDefault > item3.OfficialMax) ? "  ⚠ 超官方上限" : "")}");
			}
			List<string> list11 = PerkCatalog.UnknownIn(perks);
			if (list11.Count > 0)
			{
				L("  ⚠ 未识别特权键: " + string.Join(",", list11) + "  (会原样保留)");
			}
			L("  原始行: " + Clip(saveDocument.GetRaw("perk"), 160));
		}
		L();
		string text = CompanionRules.Validate(perks);
		if (text.Length > 0)
		{
			L("  ⚠ " + text);
			L();
		}
		L("[6] 成就 / 统计");
		L("  ach: " + Clip(saveDocument.GetRaw("ach"), 120));
		L("  stat: " + Clip(saveDocument.GetRaw("stat"), 120));
		L();
		L("[7] 备份");
		var (value4, value5) = BackupCounts(savePath);
		L($"  修改器 .bak: {value4} 个 · 游戏自动备份 Saves\\*.sav: {value5} 个");
		try
		{
			string path = Path.Combine(Path.GetDirectoryName(savePath), "Saves");
			if (Directory.Exists(path))
			{
				FileInfo fileInfo3 = (from f in new DirectoryInfo(path).GetFiles("*.sav")
					orderby f.LastWriteTime descending
					select f).FirstOrDefault();
				if (fileInfo3 != null)
				{
					L("  最新游戏备份: " + fileInfo3.Name + $"  ({fileInfo3.Length:N0}B)");
				}
			}
		}
		catch
		{
		}
		L();
		L("[8] 结论");
		if (list6.Count > 0)
		{
			L("  ✗ 发现未识别职业 → 这就是读档报错的直接原因, 请升级修改器");
		}
		if (list8.Count > 0)
		{
			L("  ! 有未识别装备 ID (游戏新版本新增?) → 写回时会被保留, 但界面里看不到/勾不上");
		}
		if (list3.Count > 0)
		{
			L("  ! 有未识别行类型 → 原样保留; 若含新玩法数据请反馈");
		}
		if (list6.Count == 0 && list8.Count == 0)
		{
			L("  ✓ 存档结构与本版修改器完全对得上, 可正常编辑");
		}
		L("===============================================");
		return sb.ToString();
		void L(string s = "")
		{
			sb.AppendLine(s);
		}
	}

	private static string Clip(string s, int n)
	{
		if (s.Length > n)
		{
			return s.Substring(0, n) + "…";
		}
		return s;
	}

	private static string FirstLine(string plain, int n)
	{
		int num = plain.IndexOf('\n');
		string text = ((num < 0) ? plain : plain.Substring(0, num));
		if (text.Length > n)
		{
			return text.Substring(0, n) + "…";
		}
		return text;
	}
}
