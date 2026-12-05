using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using AzerothTrainer.Core;
using AzerothTrainer.Ui;

namespace AzerothTrainer;

internal static class Program
{
	[STAThread]
	private static int Main(string[] args)
	{
		if (args.Length == 2 && args[0] == "--compat")
		{
			Console.OutputEncoding = Encoding.UTF8;
			try
			{
				GameSession gameSession = new GameSession(Features.Defaults(), args[1]);
				gameSession.Prepare();
				Console.WriteLine(gameSession.CompatibilityReport());
				return 0;
			}
			catch (Exception ex)
			{
				Console.Error.WriteLine(ex.Message);
				return 1;
			}
		}
		if (args.Length != 0 && args[0] == "--repair-companions")
		{
			Console.OutputEncoding = Encoding.UTF8;
			try
			{
				if (args.Length != 3)
				{
					throw new ArgumentException("用法: --repair-companions <原存档路径> <新副本路径>");
				}
				string fullPath = Path.GetFullPath(args[1]);
				string fullPath2 = Path.GetFullPath(args[2]);
				if (string.Equals(fullPath, fullPath2, StringComparison.OrdinalIgnoreCase) || File.Exists(fullPath2))
				{
					throw new IOException("必须指定尚不存在的新文件；不会覆盖原存档或已有副本。");
				}
				SaveDocument saveDocument = SaveDocument.Parse(SaveCrypto.Load(fullPath).Plaintext);
				string[] array = saveDocument.RepairExcessCompanionInstincts();
				SaveCrypto.Save(fullPath2, saveDocument.Serialize(), backup: false);
				Console.WriteLine("已生成并回读校验: " + fullPath2);
				Console.WriteLine((array.Length == 0) ? "无需修复，数据原样保留。" : ("仅关闭多余本能: " + string.Join(", ", array.Select((string text14) => PerkCatalog.Find(text14)?.Zh ?? text14))));
				return 0;
			}
			catch (Exception ex2)
			{
				Console.Error.WriteLine(ex2.Message);
				return 1;
			}
		}
		if (args.Length != 0 && args[0] == "--saveedit")
		{
			Console.OutputEncoding = Encoding.UTF8;
			string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "wenilla-rogue", "characters.txt");
			SaveDocument saveDocument2 = SaveDocument.Parse(SaveCrypto.Load(path).Plaintext);
			foreach (string item14 in args.Skip(1))
			{
				string[] array2 = item14.Split('=', 2);
				if (array2[0] == "add")
				{
					HashSet<int> items = saveDocument2.GetItems();
					string[] array3 = array2[1].Split(',');
					foreach (string text in array3)
					{
						items.Add(int.Parse(text.Trim()));
					}
					saveDocument2.SetItems(items);
					Console.WriteLine("items -> " + items.Count + " 件");
				}
				else if (array2[0] == "achadd")
				{
					string raw = saveDocument2.GetRaw("ach");
					if (raw.Length > 0)
					{
						saveDocument2.SetRaw("ach", raw + "," + array2[1]);
						Console.WriteLine("ach += " + array2[1]);
					}
				}
				else if (array2[0] == "talent")
				{
					string[] array4 = array2[1].Split(':');
					saveDocument2.SetTalentXp(int.Parse(array4[0]), long.Parse(array4[1]));
					Console.WriteLine("talent " + array4[0] + " -> " + array4[1]);
				}
			}
			string text2 = SaveCrypto.Save(path, saveDocument2.Serialize());
			Console.WriteLine("已写回, 备份: " + text2);
			return 0;
		}
		if (args.Length != 0 && args[0] == "--mark-verified")
		{
			Console.OutputEncoding = Encoding.UTF8;
			string text3 = ((args.Length > 1) ? args[1] : "K:\\AzerothSurvivors\\AzerothSurvivors.exe");
			if (!File.Exists(text3))
			{
				Console.WriteLine("找不到 exe: " + text3);
				return 1;
			}
			Console.WriteLine(Profiles.MarkVerified(new PeImage(text3), (args.Length > 2) ? args[2] : ""));
			return 0;
		}
		if (args.Length != 0 && args[0] == "--dumpnames")
		{
			Console.OutputEncoding = Encoding.UTF8;
			PeImage pe = new PeImage(args[1]);
			RealtimeNames.Result names = RealtimeNames.Read(pe);
			Console.WriteLine("NAME_REASON: " + names.Reason);
			foreach (KeyValuePair<string, RealtimeNames.Member> kv in names.Members)
			{
				Console.WriteLine($"NAME {kv.Key} offset=0x{kv.Value.Offset:X} integer={kv.Value.Integer}");
			}
			PlayerCodeLocator.Result players = PlayerCodeLocator.Locate(pe, 0x6BC);
			Console.WriteLine("PLAYER_DIAG: " + string.Join(" | ", players.Diagnostics));
			foreach (KeyValuePair<string, PlayerCodeLocator.Field> kv2 in players.Fields)
			{
				Console.WriteLine($"PLAYER {kv2.Key} offset=0x{kv2.Value.Offset:X} reason={kv2.Value.Reason}");
			}
			return 0;
		}
		if (args.Length != 0 && args[0] == "--version")
		{
			Console.OutputEncoding = Encoding.UTF8;
			Console.WriteLine("AzerothTrainer v4.2.1  (2026-11-07)");
			Console.WriteLine("适配游戏 v0.148.0（临时模式：金币/重抽/放逐 + 存档编辑）。");
			Console.WriteLine("档案: " + Profiles.FilePath);
			return 0;
		}
		if (args.Length != 0 && args[0] == "--profiles")
		{
			Console.OutputEncoding = Encoding.UTF8;
			List<Profiles.Entry> list = Profiles.Load();
			Console.WriteLine("版本档案: " + Profiles.FilePath);
			if (list.Count == 0)
			{
				Console.WriteLine("  (空, 跑一次 --plan 或启动游戏会自动登记)");
			}
			foreach (Profiles.Entry item15 in list.OrderBy((Profiles.Entry x) => x.LastSeen))
			{
				Console.WriteLine($"  {item15.Label,-10} sha={item15.Sha} size={item15.Size,12:N0} shape={item15.Shape} speedoff={item15.SpeedDisp:X} cap={item15.SpeedCapOfficial:0.##} crit={item15.CritMode} verified={(item15.Verified ? "Y" : "N")} last={item15.LastSeen}  {item15.Note}");
			}
			return 0;
		}
		if (args.Length != 0 && args[0] == "--diag")
		{
			Console.OutputEncoding = Encoding.UTF8;
			string exePath = ((args.Length > 1) ? args[1] : "K:\\AzerothSurvivors\\AzerothSurvivors.exe");
			Console.WriteLine(SaveDiag.Build(SaveDiag.DefaultSavePath, exePath));
			return 0;
		}
		int fail;
		if (args.Length != 0 && args[0] == "--savetest")
		{
			Console.OutputEncoding = Encoding.UTF8;
			string exePath2 = ((args.Length > 1) ? args[1] : "K:\\AzerothSurvivors\\AzerothSurvivors.exe");
			string defaultSavePath = SaveDiag.DefaultSavePath;
			fail = 0;
			Console.WriteLine("[1] 职业表");
			ItemCatalog.Reload(exePath2);
			Console.WriteLine("  来源: " + ItemCatalog.Source);
			Console.WriteLine("  " + string.Join("  ", ItemCatalog.Classes.Select((ItemCatalog.Cls cls3) => $"{cls3.Id}={cls3.En}")));
			Chk("职业数与游戏一致(9)", ItemCatalog.Classes.Length >= 9);
			Chk("不含幽灵职业 6 号", ItemCatalog.Find(6) == null);
			Chk("术士=9 可识别", ItemCatalog.Find(9)?.En == "warlock");
			Chk("萨满=7 可识别", ItemCatalog.Find(7)?.En == "shaman");
			Chk("幽灵 6 号装备(106000) 不再被当成有效", !ItemCatalog.IsKnownId(106000));
			Chk("术士装备(109000) 现在可识别", ItemCatalog.IsKnownId(109000));
			Console.WriteLine("[2] 解密");
			Console.WriteLine("  存档: " + defaultSavePath);
			SaveCrypto.SaveBlob saveBlob;
			try
			{
				saveBlob = SaveCrypto.Load(defaultSavePath);
			}
			catch (Exception ex3)
			{
				Chk("解密存档", ok: false, ex3.Message);
				return 1;
			}
			Console.WriteLine($"  ✓ 解密成功  {Encoding.UTF8.GetByteCount(saveBlob.Plaintext)} 字节 / {saveBlob.Plaintext.Split('\n').Length} 行");
			Console.WriteLine("  首行: " + saveBlob.Plaintext.Split('\n')[0]);
			Console.WriteLine("[3] 加解密回环");
			string tempFileName = Path.GetTempFileName();
			SaveCrypto.Save(tempFileName, saveBlob.Plaintext, backup: false);
			Chk("新种子重加密后明文一致", SaveCrypto.Load(tempFileName).Plaintext == saveBlob.Plaintext);
			Console.WriteLine("[4] 中文角色名写回");
			string text4 = saveBlob.Plaintext.Replace("|Vorak|", "|测试角色甲|");
			if (text4 == saveBlob.Plaintext)
			{
				text4 = saveBlob.Plaintext;
			}
			SaveCrypto.Save(tempFileName, text4, backup: false);
			Chk("含中文的明文可写回并回读一致", SaveCrypto.Load(tempFileName).Plaintext == text4);
			Console.WriteLine("[5] 未识别装备 ID 保留");
			SaveDocument saveDocument3 = SaveDocument.Parse(saveBlob.Plaintext);
			HashSet<int> items2 = saveDocument3.GetItems();
			Console.WriteLine($"  当前收藏 {items2.Count} 件");
			int num2 = 109999;
			items2.Add(num2);
			saveDocument3.SetItems(items2);
			SaveCrypto.Save(tempFileName, saveDocument3.Serialize(), backup: false);
			SaveDocument doc2 = SaveDocument.Parse(SaveCrypto.Load(tempFileName).Plaintext);
			Chk($"未知 ID {num2} 写回后仍在", doc2.GetItems().Contains(num2));
			Chk("原有 ID 一个都没丢", items2.All((int i) => doc2.GetItems().Contains(i)));
			Console.WriteLine("[6] 注入回读");
			int num3 = ItemCatalog.ItemId(11, 8, 2);
			Console.WriteLine($"  注入 {num3} ({ItemCatalog.DisplayName(11, 8, 2)})");
			HashSet<int> items3 = doc2.GetItems();
			items3.Add(num3);
			doc2.SetItems(items3);
			SaveCrypto.Save(tempFileName, doc2.Serialize(), backup: false);
			SaveDocument saveDocument4 = SaveDocument.Parse(SaveCrypto.Load(tempFileName).Plaintext);
			Chk("注入 ID 回读存在", saveDocument4.GetItems().Contains(num3));
			Console.WriteLine("[7] 装备目录自检");
			int num4 = 0;
			int num5 = 0;
			ItemCatalog.Cls[] classes = ItemCatalog.Classes;
			foreach (ItemCatalog.Cls cls in classes)
			{
				for (int num6 = 0; num6 < cls.SlotCount; num6++)
				{
					for (int num7 = 0; num7 < 6; num7++)
					{
						if (!ItemCatalog.IsKnownId(ItemCatalog.ItemId(cls.Id, num6, num7)))
						{
							num5++;
						}
						try
						{
							if (ItemCatalog.DisplayName(cls.Id, num6, num7).Length > 0)
							{
								num4++;
							}
							else
							{
								num5++;
							}
						}
						catch
						{
							num5++;
						}
					}
				}
			}
			Chk($"{num4} 项装备名可生成且 ID 均可识别", num5 == 0, (num5 > 0) ? $"异常 {num5} 项" : "");
			Console.WriteLine("[8] 副手武器（槽位 9 · 仅盗贼/萨满）");
			List<ItemCatalog.Cls> list2 = ItemCatalog.Classes.Where((ItemCatalog.Cls cls3) => cls3.HasOffhand).ToList();
			Console.WriteLine("  副手职业: " + ((list2.Count == 0) ? "无" : string.Join(" ", list2.Select((ItemCatalog.Cls cls3) => $"{cls3.Id}({cls3.Zh}) {cls3.SlotCount}行"))) + "  ← " + ItemCatalog.OffhandSource);
			Chk("盗贼有副手槽", ItemCatalog.HasOffhand(4));
			Chk("萨满有副手槽", ItemCatalog.HasOffhand(7));
			Chk("战士无副手槽", !ItemCatalog.HasOffhand(1));
			Chk("盗贼副手 104900 可识别", ItemCatalog.IsKnownId(104900));
			Chk("萨满副手 107900 可识别", ItemCatalog.IsKnownId(107900));
			Chk("副手 PvP 档 104950 可识别", ItemCatalog.IsKnownId(104950));
			Chk("无副手职业的 101900 判为非法", !ItemCatalog.IsKnownId(101900));
			Chk("主手 104800 仍可识别", ItemCatalog.IsKnownId(104800));
			if (list2.Count > 0)
			{
				foreach (ItemCatalog.Cls c in list2)
				{
					Console.WriteLine("  " + c.Zh + " 副手: " + string.Join(" / ", from t in Enumerable.Range(0, 6)
						select ItemCatalog.Tiers[t] + "=" + ItemCatalog.DisplayName(c.Id, 9, t)));
				}
			}
			else
			{
				Console.WriteLine("  提示: exe 里没探到副手名, 用的是内置表");
			}
			Console.WriteLine("[8.5] 档位命名（传说 / PvP 错位高发区）");
			int tierIdx = 4;
			int tierIdx2 = 5;
			Chk("PvP 档 ID 十位 = 5", ItemCatalog.ItemId(1, 0, tierIdx) % 100 == 50);
			Chk("传说档 ID 十位 = 4", ItemCatalog.ItemId(1, 0, tierIdx2) % 100 == 40);
			List<string> list3 = new List<string>();
			classes = ItemCatalog.Classes;
			foreach (ItemCatalog.Cls cls2 in classes)
			{
				for (int num8 = 0; num8 < cls2.SlotCount; num8++)
				{
					string text5 = ItemCatalog.DisplayName(cls2.Id, num8, tierIdx);
					string text6 = ItemCatalog.DisplayName(cls2.Id, num8, tierIdx2);
					if (text5 == text6)
					{
						list3.Add($"{cls2.Zh}/{ItemCatalog.Slots[num8]} 同名「{text6}」");
					}
					else if (text6.Contains("PvP"))
					{
						list3.Add($"{cls2.Zh}/{ItemCatalog.Slots[num8]} 传说显示成 PvP「{text6}」");
					}
				}
			}
			Chk($"传说档与 PvP 档名字全部区分开 (查了 {ItemCatalog.Classes.Sum((ItemCatalog.Cls cls3) => cls3.SlotCount)} 个槽位)", list3.Count == 0, string.Join("; ", list3.Take(3)));
			Chk("战士传说防具 = 无畏头部", ItemCatalog.DisplayName(1, 0, tierIdx2) == "无畏头部");
			Chk("德鲁伊传说主手 = 埃提耶什", ItemCatalog.DisplayName(11, 8, tierIdx2).StartsWith("埃提耶什"));
			Chk("PvP 防具 = PvP头部", ItemCatalog.DisplayName(1, 0, tierIdx) == "PvP头部");
			if (ItemCatalog.HasOffhand(4))
			{
				Chk("盗贼传说副手 = 诸王之陨", ItemCatalog.DisplayName(4, 9, tierIdx2) == "诸王之陨");
			}
			Console.WriteLine("[9] 副手解锁写回（临时文件, 不碰真实存档）");
			SaveDocument saveDocument5 = SaveDocument.Parse(saveBlob.Plaintext);
			HashSet<int> items4 = saveDocument5.GetItems();
			int count = items4.Count;
			int[] array5 = new int[10] { 104900, 104910, 104920, 104930, 104940, 107900, 107910, 107920, 107930, 107940 };
			int[] array6 = array5;
			foreach (int item in array6)
			{
				items4.Add(item);
			}
			saveDocument5.SetItems(items4);
			SaveCrypto.Save(tempFileName, saveDocument5.Serialize(), backup: false);
			HashSet<int> items5 = SaveDocument.Parse(SaveCrypto.Load(tempFileName).Plaintext).GetItems();
			Chk($"10 件副手全写进去了 (原 {count} → {items5.Count})", array5.All(items5.Contains));
			Chk("副手 ID 不进「未识别」分支", array5.All(ItemCatalog.IsKnownId));
			Chk("原有装备一件没丢", (from l in saveBlob.Plaintext.Split('\n')
				where l.StartsWith("items|")
				select l).SelectMany((string l) => l.Substring(6).Split(',', StringSplitOptions.RemoveEmptyEntries)).Select(int.Parse).All(items5.Contains));
			Console.WriteLine("[10] 特权（放逐 / 三思 = 每次冒险次数）");
			Chk("特权目录 13 条齐全", PerkCatalog.All.Length == 13);
			Chk("放逐 / 三思 是计次型(显示成次数)", PerkCatalog.Find("banish").IsCounter && PerkCatalog.Find("rerolls").IsCounter);
			Chk("放逐可填上限 = 官方 3", PerkCatalog.Find("banish").MaxEdit == 3);
			Chk("三思可填上限 = 官方 3", PerkCatalog.Find("rerolls").MaxEdit == 3);
			Chk("非计次型上限也等于官方值", PerkCatalog.Find("opening").MaxEdit == PerkCatalog.Find("opening").OfficialMax);
			SaveDocument saveDocument6 = SaveDocument.Parse(saveBlob.Plaintext);
			Dictionary<string, int> pk = saveDocument6.GetPerks();
			Console.WriteLine("  本档特权: " + ((pk.Count == 0) ? "(没有 perk 行)" : string.Join(" ", from k in pk
				orderby k.Key
				select $"{k.Key}:{k.Value}")));
			Dictionary<string, int> dictionary = new Dictionary<string, int>(StringComparer.Ordinal);
			Perk[] all = PerkCatalog.All;
			foreach (Perk perk in all)
			{
				Dictionary<string, int> dictionary2 = dictionary;
				string id = perk.Id;
				string id2 = perk.Id;
				bool flag = ((id2 == "banish" || id2 == "rerolls") ? true : false);
				dictionary2[id] = (flag ? 3 : pk.GetValueOrDefault(perk.Id));
			}
			saveDocument6.SetPerks(dictionary);
			SaveCrypto.Save(tempFileName, saveDocument6.Serialize(), backup: false);
			Dictionary<string, int> pb = SaveDocument.Parse(SaveCrypto.Load(tempFileName).Plaintext).GetPerks();
			Chk($"放逐写到 3, 回读 = {pb.GetValueOrDefault("banish")}", pb.GetValueOrDefault("banish") == 3);
			Chk($"三思写到 3, 回读 = {pb.GetValueOrDefault("rerolls")}", pb.GetValueOrDefault("rerolls") == 3);
			Chk("其余特权等级一个没动", PerkCatalog.All.Where(delegate(Perk p)
			{
				string id3 = p.Id;
				bool flag5 = ((id3 == "banish" || id3 == "rerolls") ? true : false);
				return !flag5;
			}).All((Perk p) => pb.GetValueOrDefault(p.Id) == pk.GetValueOrDefault(p.Id)));
			string text7 = string.Join("\n", from l in saveBlob.Plaintext.Split('\n')
				where !l.StartsWith("perk|")
				select l);
			Chk("样本已去掉 perk 行", !text7.Contains("perk|"));
			SaveDocument saveDocument7 = SaveDocument.Parse(text7);
			Chk("没有 perk 行时读出空字典(不抛)", saveDocument7.GetPerks().Count == 0);
			saveDocument7.SetPerks(new Dictionary<string, int>(StringComparer.Ordinal)
			{
				["banish"] = 3,
				["rerolls"] = 2
			});
			SaveCrypto.Save(tempFileName, saveDocument7.Serialize(), backup: false);
			Dictionary<string, int> perks = SaveDocument.Parse(SaveCrypto.Load(tempFileName).Plaintext).GetPerks();
			Chk("没有 perk 行的存档也能新建并生效 (放逐 3 / 三思 2)", perks.GetValueOrDefault("banish") == 3 && perks.GetValueOrDefault("rerolls") == 2);
			SaveDocument saveDocument8 = SaveDocument.Parse(text7.TrimEnd('\n', '\r') + "\nperk|newperk:5\n");
			Dictionary<string, int> perks2 = saveDocument8.GetPerks();
			Chk("外来键 newperk 已读入", perks2.GetValueOrDefault("newperk") == 5);
			Dictionary<string, int> dictionary3 = new Dictionary<string, int>(StringComparer.Ordinal);
			all = PerkCatalog.All;
			foreach (Perk perk2 in all)
			{
				dictionary3[perk2.Id] = 0;
			}
			saveDocument8.SetPerks(dictionary3);
			SaveCrypto.Save(tempFileName, saveDocument8.Serialize(), backup: false);
			Dictionary<string, int> perks3 = SaveDocument.Parse(SaveCrypto.Load(tempFileName).Plaintext).GetPerks();
			Chk("未知键 newperk:5 原样保留", perks3.GetValueOrDefault("newperk") == 5);
			Chk("0 级不写进存档 (没有 banish:0 这种脏数据)", !perks3.ContainsKey("banish"));
			SaveCrypto.Save(tempFileName, text7, backup: false);
			Chk("去掉 perk 行的明文能正常加解密", SaveCrypto.Load(tempFileName).Plaintext == text7);
			File.Delete(tempFileName);
			Console.WriteLine((fail == 0) ? "全部通过 ✓" : $"{fail} 项失败 ✗");
			return (fail != 0) ? 1 : 0;
		}
		if (args.Length > 1 && args[0] == "--scan")
		{
			return MemScanner.Cli(args[1..]);
		}
		if (args.Length != 0 && args[0] == "--findplayer")
		{
			Console.OutputEncoding = Encoding.UTF8;
			float wantHp = ((args.Length > 1) ? float.Parse(args[1], CultureInfo.InvariantCulture) : 165f);
			Process[] ps = Process.GetProcessesByName("AzerothSurvivors");
			if (ps.Length == 0) { Console.WriteLine("NO_GAME"); return 1; }
			using MemScanner scan = MemScanner.Open(ps[0].Id);
			List<ulong> hits = scan.ScanAll("f32", (long)wantHp, wantHp, 100000, true);
			Console.WriteLine("HP_HITS " + hits.Count);
			int found = 0;
			bool head = ((ReadOnlySpan<string>)args).Contains("head");
			foreach (ulong hpAddr in hits)
			{
				byte[] b;
				try { b = scan.Read(hpAddr - (head ? 0x238u : 0x298u), 0x400); } catch { continue; }
				float F(int off) => BitConverter.ToSingle(b, off);
				int I(int off) => BitConverter.ToInt32(b, off);
				float hp=(head ? F(0x238) : F(0x298));
				float dmg=F(0x29C), cd=F(0x2A0), crit=F(0x2A4), cm=F(0x2A8), spd=F(0x2AC), pick=F(0x2B0), xp=F(0x2B4), arm=F(0x2B8), reg=F(0x2C0), area=F(0x2C4), luck=F(0x2C8), goldfind=F(0x2CC), echo=F(0x2D4);
				float maxhp=F(0x298);
				int cnt=I(0x2D0);
				bool loose = ((ReadOnlySpan<string>)args).Contains("loose");
				if (Math.Abs(hp-wantHp)>1f) continue;
				if (spd < 0.5f || spd > 2f || pick < 5f || pick > 15f || xp < 0.5f || xp > 3f) continue;
				ulong baseAddr = hpAddr - (head ? 0x238u : 0x298u);
				int gold = I(0x248), reroll = I(0x2FC);
				int banish = 0; try { banish = BitConverter.ToInt32(scan.Read(baseAddr + 0x124C, 4),0); } catch { }
				found++;
				Console.WriteLine($"BASE {baseAddr:X} hp={hp:0.##} dmg={dmg:0.###} cd={cd:0.###} crit={crit:0.###} cm={cm:0.##} spd={spd:0.###} pick={pick:0.##} xp={xp:0.###} arm={arm:0.###} reg={reg:0.###} area={area:0.###} luck={luck:0.###} goldfind={goldfind:0.###} cnt={cnt} echo={echo:0.###} gold={gold} reroll={reroll} banish={banish}");
				if (found >= 30) break;
			}
			Console.WriteLine("FOUND " + found);
			return 0;
		}
		if (args.Length >= 3 && args[0] == "--findat")
		{
			Console.OutputEncoding = Encoding.UTF8;
			int off = Convert.ToInt32(args[1].Replace("0x", ""), 16);
			int want = int.Parse(args[2]);
			Process[] ps2 = Process.GetProcessesByName("AzerothSurvivors");
			if (ps2.Length == 0) { Console.WriteLine("NO_GAME"); return 1; }
			using MemScanner scan2 = MemScanner.Open(ps2[0].Id);
			List<ulong> hits2 = scan2.ScanAll("i32", want, want, 100000, true);
			Console.WriteLine($"I32_HITS {hits2.Count} for {want}");
			int found2 = 0;
			foreach (ulong hit in hits2)
			{
				ulong baseAddr = hit - (uint)off;
				byte[] b;
				try { b = scan2.Read(baseAddr, 0x1300); } catch { continue; }
				float F(int o) => BitConverter.ToSingle(b, o);
				int I(int o) => BitConverter.ToInt32(b, o);
				float hp=F(0x298), maxhp=F(0x238), dmg=F(0x29C), cd=F(0x2A0), crit=F(0x2A4), cm=F(0x2A8), spd=F(0x2AC), pick=F(0x2B0), xp=F(0x2B4), arm=F(0x2B8), reg=F(0x2C0), area=F(0x2C4), luck=F(0x2C8), goldfind=F(0x2CC), echo=F(0x2D4);
				int cnt=I(0x2D0);
				if (!(hp > 1f && hp < 100000f)) continue;
				if (!(cd >= 0.5f && cd <= 2f && crit >= 0f && crit <= 1f && cm >= 1f && cm <= 5f && spd >= 0.1f && spd <= 5f && pick >= 1f && pick <= 100f && xp >= 0.1f && xp <= 10f)) continue;
				found2++;
				Console.WriteLine($"BASE {baseAddr:X} hp={hp:0.##} maxhp={maxhp:0.##} dmg={dmg:0.###} cd={cd:0.###} crit={crit:0.###} cm={cm:0.##} spd={spd:0.###} pick={pick:0.##} xp={xp:0.###} arm={arm:0.###} reg={reg:0.###} area={area:0.###} luck={luck:0.###} goldfind={goldfind:0.###} cnt={cnt} echo={echo:0.###} gold={I(0x248)} reroll={I(0x2FC)} banish={I(0x124C)}");
				if (found2 >= 20) break;
			}
			Console.WriteLine("FOUND " + found2);
			return 0;
		}
		if (args.Length >= 4 && args[0] == "--findpair")
		{
			Console.OutputEncoding = Encoding.UTF8;
			int delta = Convert.ToInt32(args[1].Replace("0x", ""), 16);
			int offA = Convert.ToInt32(args[2].Replace("0x", ""), 16);
			int offB = Convert.ToInt32(args[3].Replace("0x", ""), 16);
			Process[] ps3 = Process.GetProcessesByName("AzerothSurvivors");
			if (ps3.Length == 0) { Console.WriteLine("NO_GAME"); return 1; }
			using MemScanner scan3 = MemScanner.Open(ps3[0].Id);
			HashSet<ulong> bases = new HashSet<ulong>();
			foreach ((ulong rbase, long rsize) in scan3.Regions(true, true))
			{
				for (long p = 0; p + delta + 8 < rsize; p += 8 * 1024 * 1024)
				{
					int n = (int)Math.Min(8 * 1024 * 1024 + delta + 8, rsize - p);
					byte[] buf;
					try { buf = scan3.Read(rbase + (ulong)p, n); } catch { break; }
					for (int i = 0; i + delta + 4 <= buf.Length; i += 4)
					{
						int a = BitConverter.ToInt32(buf, i);
						int b = BitConverter.ToInt32(buf, i + delta);
						if (a < 0 || a > 50000000 || b < 0 || b > 99999) continue;
						ulong baseAddr = rbase + (ulong)p + (ulong)i - (uint)offA;
						if (bases.Count < 4096) bases.Add(baseAddr);
					}
				}
			}
			Console.WriteLine("BASES " + bases.Count);
			int found3 = 0;
			foreach (ulong baseAddr in bases)
			{
				byte[] b;
				try { b = scan3.Read(baseAddr, 0x1300); } catch { continue; }
				float F(int o) => BitConverter.ToSingle(b, o);
				int I(int o) => BitConverter.ToInt32(b, o);
				float hp=F(0x298), maxhp=F(0x238), dmg=F(0x29C), cd=F(0x2A0), crit=F(0x2A4), cm=F(0x2A8), spd=F(0x2AC), pick=F(0x2B0), xp=F(0x2B4), arm=F(0x2B8), reg=F(0x2C0), area=F(0x2C4), luck=F(0x2C8), goldfind=F(0x2CC), echo=F(0x2D4);
				if (!(hp > 1f && hp < 100000f && spd >= 0.1f && spd <= 5f && pick >= 1f && pick <= 100f && xp >= 0.1f && xp <= 10f && crit >= 0f && crit <= 1f && cm >= 1f && cm <= 5f && cd >= 0.5f && cd <= 2f)) continue;
				found3++;
				Console.WriteLine($"BASE {baseAddr:X} hp={hp:0.##} maxhp={maxhp:0.##} dmg={dmg:0.###} cd={cd:0.###} crit={crit:0.###} cm={cm:0.##} spd={spd:0.###} pick={pick:0.##} xp={xp:0.###} arm={arm:0.###} reg={reg:0.###} area={area:0.###} luck={luck:0.###} goldfind={goldfind:0.###} cnt={I(0x2D0)} echo={echo:0.###} gold={I(0x248)} reroll={I(0x2FC)} banish={I(0x124C)}");
				if (found3 >= 20) break;
			}
			Console.WriteLine("FOUND " + found3);
			return 0;
		}
		if (args.Length >= 2 && args[0] == "--findptr")
		{
			Console.OutputEncoding = Encoding.UTF8;
			ulong want = Convert.ToUInt64(args[1].Replace("0x", ""), 16);
			Process[] ps4 = Process.GetProcessesByName("AzerothSurvivors");
			if (ps4.Length == 0) { Console.WriteLine("NO_GAME"); return 1; }
			using MemScanner scan4 = MemScanner.Open(ps4[0].Id);
			List<ulong> hits4 = scan4.ScanAll("u64", (long)want, want, 10000, true);
			Console.WriteLine($"PTR_HITS {hits4.Count}");
			foreach (ulong a in hits4) Console.WriteLine($"  {a:X}");
			return 0;
		}
		if (args.Length >= 3 && args[0] == "--attach")
		{
			Console.OutputEncoding = Encoding.UTF8;
			int pid6 = int.Parse(args[1]);
			GameSession session6 = new GameSession(Features.Defaults(), args[2]);
			session6.Attach(pid6);
			Console.WriteLine("ATTACHED degraded=" + session6.DegradedMode);
			for (int i6 = 0; i6 < 40; i6++)
			{
				Thread.Sleep(1000);
				Console.WriteLine("--- " + i6 + " ---");
				Console.WriteLine(session6.PlayerReport());
				try { session6.RefreshLocks(); } catch (Exception ex6) { Console.WriteLine("LOCK_ERR " + ex6.Message); }
			}
			session6.Shutdown();
			return 0;
		}
		if (args.Length != 0 && args[0] == "--launch")
		{
			string exePath3 = ((args.Length > 1) ? args[1] : "K:\\AzerothSurvivors\\AzerothSurvivors.exe");
			GameSession gameSession2 = new GameSession(Features.Defaults(), exePath3);
			int value = gameSession2.Launch();
			Console.WriteLine($"launched pid={value} base={gameSession2.Base:X}");
			return 0;
		}
		if (args.Length != 0 && args[0] == "--smoke")
		{
			Console.OutputEncoding = Encoding.UTF8;
			string exePath4 = ((args.Length > 1) ? args[1] : "K:\\AzerothSurvivors\\AzerothSurvivors.exe");
			List<Feature> list4 = Features.Defaults();
			list4.First((Feature f) => f.Key == "luck").Enabled = true;
			list4.First((Feature f) => f.Key == "speed").Enabled = true;
			GameSession gameSession3 = new GameSession(list4, exePath4);
			int value2 = gameSession3.Launch();
			Console.WriteLine($"launched pid={value2} base={gameSession3.Base:X}");
			Thread.Sleep(25000);
			Feature feature = list4.First((Feature f) => f.Key == "luck");
			feature.Value = 0.95f;
			gameSession3.Apply(feature);
			foreach (Feature item16 in list4.Where((Feature f) => ((ReadOnlySpan<string>)CaveGen.CbNames).Contains(f.Key)))
			{
				Console.WriteLine($"  {item16.Key,-9} = {gameSession3.ReadFeature(item16.Key)}");
			}
			Console.WriteLine("SMOKE OK — 游戏保持运行, 可手动进副本验证");
			return 0;
		}
		if (args.Length != 0 && args[0] == "--hotfix")
		{
			Console.OutputEncoding = Encoding.UTF8;
			int result;
			int num9 = ((args.Length > 1 && int.TryParse(args[1], out result)) ? result : (Process.GetProcessesByName("AzerothSurvivors").FirstOrDefault()?.Id ?? 0));
			if (num9 == 0)
			{
				Console.WriteLine("HOTFIX FAIL — 没找到游戏进程");
				return 1;
			}
			GameSession gameSession4 = new GameSession(Features.Defaults(), "K:\\AzerothSurvivors\\AzerothSurvivors.exe");
			gameSession4.Pe = new PeImage(gameSession4.ExePath);
			gameSession4.Anch = Profiles.TryRestore(gameSession4.Pe) ?? Anchors.Locate(gameSession4.Pe);
			if (gameSession4.Anch.PlayerGoldDisp == 0)
			{
				Anchors.LocatePlayerHook(gameSession4.Pe, gameSession4.Anch);
			}
			gameSession4.Plan = CaveGen.Build(gameSession4.Anch, new float[15]);
			using ProcMem procMem = ProcMem.Open(num9);
			gameSession4.Proc = procMem;
			gameSession4.Base = ProcMem.GetModuleBase(num9);
			ulong num10 = 0uL;
			for (int num11 = 0; num11 < 1024; num11++)
			{
				if (num10 != 0L)
				{
					break;
				}
				ulong num12 = gameSession4.Base + gameSession4.Plan.CaveRva + (ulong)((long)num11 * 4096L);
				try
				{
					if (((ReadOnlySpan<byte>)procMem.Read(num12 + 384, CaveGen.MagicBytes.Length)).SequenceEqual((ReadOnlySpan<byte>)CaveGen.MagicBytes))
					{
						num10 = num12;
					}
				}
				catch
				{
				}
			}
			if (num10 == 0L)
			{
				Console.WriteLine("HOTFIX FAIL — 没找到代码洞");
				return 1;
			}
			Console.WriteLine($"洞 0x{num10:X}  maxhp_disp=0x{gameSession4.Anch.MaxHpDisp:x} gold=0x{gameSession4.Anch.PlayerGoldDisp:x} reroll=0x{gameSession4.Anch.PlayerRerollDisp:x} banish=0x{gameSession4.Anch.PlayerBanishDisp:x}");
			int num13 = 416;
			List<byte> list5 = new List<byte> { 72, 137, 53 };
			list5.AddRange(BitConverter.GetBytes(400 - num13 - 7));
			long num14 = (long)num10 + (long)num13 + 12;
			list5.Add(233);
			list5.AddRange(BitConverter.GetBytes((int)((long)(num10 + 128) - num14)));
			int maxHpHookLen = gameSession4.Anch.MaxHpHookLen;
			if (maxHpHookLen < 5)
			{
				Console.WriteLine($"HOTFIX FAIL — 生命钩只有 {maxHpHookLen} 字节, 放不下 jmp");
				return 1;
			}
			byte[] array7 = new byte[maxHpHookLen];
			for (int num15 = 0; num15 < maxHpHookLen; num15++)
			{
				array7[num15] = 204;
			}
			long num16 = (long)(gameSession4.Base + gameSession4.Anch.MaxHpHook);
			array7[0] = 233;
			BitConverter.GetBytes((int)((long)num10 + (long)num13 - (num16 + 5))).CopyTo(array7, 1);
			int num17 = 0;
			for (int num18 = 0; num18 + 7 <= gameSession4.Pe.Data.Length; num18++)
			{
				if (gameSession4.Pe.Data[num18] != 65 || gameSession4.Pe.Data[num18 + 1] != 139 || gameSession4.Pe.Data[num18 + 2] != 134 || BitConverter.ToInt32(gameSession4.Pe.Data, num18 + 3) != gameSession4.Anch.PlayerGoldDisp)
				{
					continue;
				}
				uint? num19 = gameSession4.Pe.Off2Rva(num18);
				if (num19.HasValue)
				{
					ulong addr = gameSession4.Base + num19.Value;
					byte[] array8;
					try
					{
						array8 = procMem.Read(addr, 1);
					}
					catch
					{
						continue;
					}
					if (array8[0] == 233)
					{
						procMem.Write(addr, gameSession4.Pe.Data.Skip(num18).Take(7).ToArray());
						num17++;
					}
				}
			}
			if (num17 > 0)
			{
				Console.WriteLine($"已还原 {num17} 处旧的 r14 玩家钩");
			}
			procMem.SuspendAll();
			try
			{
				procMem.Write(num10 + (uint)num13, list5.ToArray(), keepRwx: true);
				procMem.Write(num10 + 400, new byte[8], keepRwx: true);
				procMem.Write((ulong)num16, array7, keepRwx: true);
			}
			finally
			{
				procMem.ResumeAll();
			}
			Console.WriteLine($"已换钩: 生命钩 @0x{num16:X} → 捕获块 @0x{(long)num10 + (long)num13:X} (覆盖 {maxHpHookLen} 字节)");
			Stopwatch stopwatch = Stopwatch.StartNew();
			ulong num20 = 0uL;
			while (stopwatch.Elapsed.TotalSeconds < 12.0)
			{
				Thread.Sleep(400);
				num20 = BitConverter.ToUInt64(procMem.Read(num10 + 400, 8), 0);
				if (num20 != 0L)
				{
					break;
				}
			}
			if (num20 == 0L)
			{
				Console.WriteLine("槽位仍是 0 —— 生命钩没被执行 (游戏在暂停? 先取消暂停/动一下角色再看)");
				Console.WriteLine("HOTFIX — 已写入, 待验证");
				return 2;
			}
			Console.WriteLine($"抓到玩家结构 0x{num20:X}  (用时 {stopwatch.Elapsed.TotalSeconds:0.0}s)");
			Console.WriteLine($"  maxhp  +0x{gameSession4.Anch.MaxHpDisp:x4} = {procMem.ReadFloat(num20 + (uint)gameSession4.Anch.MaxHpDisp):0.##} (f32, 应是个合理生命值)");
			Console.WriteLine($"  金币   +0x{gameSession4.Anch.PlayerGoldDisp:x4} = {procMem.ReadInt(num20 + (uint)gameSession4.Anch.PlayerGoldDisp)}");
			Console.WriteLine($"  重抽   +0x{gameSession4.Anch.PlayerRerollDisp:x4} = {procMem.ReadInt(num20 + (uint)gameSession4.Anch.PlayerRerollDisp)}");
			Console.WriteLine("结构 dump (+0x480 .. +0x580, i32 / f32):");
			byte[] value3 = procMem.Read(num20 + 1152, 256);
			for (int num21 = 0; num21 < 256; num21 += 16)
			{
				int value4 = BitConverter.ToInt32(value3, num21);
				int value5 = BitConverter.ToInt32(value3, num21 + 4);
				int value6 = BitConverter.ToInt32(value3, num21 + 8);
				int value7 = BitConverter.ToInt32(value3, num21 + 12);
				Console.WriteLine($"  +0x{1152 + num21:x3}  {value4,12} {value5,12} {value6,12} {value7,12}   | {BitConverter.ToSingle(value3, num21),8:0.##} {BitConverter.ToSingle(value3, num21 + 4),8:0.##} {BitConverter.ToSingle(value3, num21 + 8),8:0.##} {BitConverter.ToSingle(value3, num21 + 12),8:0.##}");
			}
			Console.WriteLine("HOTFIX OK");
			return 0;
		}
		if (args.Length != 0 && args[0] == "--poke")
		{
			Console.OutputEncoding = Encoding.UTF8;
			if (args.Length < 3)
			{
				Console.WriteLine("用法: --poke <hex addr> <value>");
				return 1;
			}
			ulong num22 = Convert.ToUInt64(args[1].Replace("0x", ""), 16);
			int num23 = int.Parse(args[2]);
			using ProcMem procMem2 = ProcMem.Open(Process.GetProcessesByName("AzerothSurvivors").FirstOrDefault()?.Id ?? 0);
			int value8 = procMem2.ReadInt(num22);
			procMem2.WriteInt(num22, num23);
			Thread.Sleep(120);
			Console.WriteLine($"0x{num22:X}: {value8} → {procMem2.ReadInt(num22)} (写入 {num23})");
			return 0;
		}
		if (args.Length != 0 && args[0] == "--memscan")
		{
			Console.OutputEncoding = Encoding.UTF8;
			string text8 = ((args.Length > 1) ? args[1] : "mem.txt");
			int num24 = ((args.Length > 2) ? int.Parse(args[2]) : 30);
			int num25 = ((args.Length <= 3) ? 1 : int.Parse(args[3]));
			if (!TryPlayerBase(out ulong pbase, out int _, out ProcMem mem))
			{
				Console.WriteLine("MEMSCAN FAIL — 抓不到玩家结构");
				return 1;
			}
			Console.WriteLine($"玩家结构 0x{pbase:X}, 扫全内存 i32 ∈ [{num25},{num24}] ...");
			Stopwatch stopwatch2 = Stopwatch.StartNew();
			File.WriteAllText(text8, "");
			StringBuilder stringBuilder = new StringBuilder(1048576);
			int num26 = 0;
			int num27 = 0;
			byte[] array9 = new byte[8388608];
			foreach (ProcMem.Region item17 in mem.ReadableRegions())
			{
				if (item17.Size == 0L)
				{
					continue;
				}
				num27++;
				for (ulong num28 = 0uL; num28 < item17.Size; num28 += (ulong)array9.Length)
				{
					int n = (int)Math.Min((ulong)array9.Length, item17.Size - num28);
					int num29;
					try
					{
						num29 = mem.ReadInto(item17.Base + num28, array9, n);
					}
					catch
					{
						break;
					}
					if (num29 < 4)
					{
						break;
					}
					for (int num30 = 0; num30 + 4 <= num29; num30 += 4)
					{
						int num31 = BitConverter.ToInt32(array9, num30);
						if (num31 >= num25 && num31 <= num24)
						{
							stringBuilder.Append((item17.Base + num28 + (ulong)num30).ToString("x")).Append('\t').Append(num31)
								.Append('\n');
							num26++;
							if (stringBuilder.Length > 4194304)
							{
								File.AppendAllText(text8, stringBuilder.ToString());
								stringBuilder.Clear();
							}
						}
					}
				}
			}
			File.AppendAllText(text8, stringBuilder.ToString());
			stringBuilder.Clear();
			Console.WriteLine($"扫了 {num27} 个区域, 记下 {num26} 个候选, 用时 {stopwatch2.ElapsedMilliseconds} ms → {text8}");
			Console.WriteLine("现在去游戏里**用掉一次放逐**, 回来跑 --memdiff " + text8);
			Console.WriteLine("MEMSCAN OK");
			return 0;
		}
		if (args.Length != 0 && args[0] == "--memdiff")
		{
			Console.OutputEncoding = Encoding.UTF8;
			if (args.Length < 2 || !File.Exists(args[1]))
			{
				Console.WriteLine("用法: --memdiff <memscan 文件>");
				return 1;
			}
			int num32 = Process.GetProcessesByName("AzerothSurvivors").FirstOrDefault()?.Id ?? 0;
			if (num32 == 0)
			{
				Console.WriteLine("MEMDIFF FAIL — 没找到游戏");
				return 1;
			}
			using ProcMem procMem3 = ProcMem.Open(num32);
			bool flag2 = ((ReadOnlySpan<string>)args).Contains("--dec");
			string text9 = null;
			int num33 = Array.IndexOf(args, "--save");
			if (num33 > 0 && num33 + 1 < args.Length)
			{
				text9 = args[num33 + 1];
			}
			StreamWriter streamWriter = ((text9 != null) ? new StreamWriter(text9) : null);
			int num34 = 0;
			int num35 = 0;
			int num36 = 0;
			ulong num37 = ulong.MaxValue;
			byte[] array10 = null;
			foreach (string item18 in File.ReadLines(args[1]))
			{
				int num38 = item18.IndexOf('\t');
				if (num38 <= 0 || !ulong.TryParse(item18.AsSpan(0, num38), NumberStyles.HexNumber, null, out var result2))
				{
					continue;
				}
				int num39 = int.Parse(item18.AsSpan(num38 + 1));
				if (array10 == null || result2 < num37 || result2 >= num37 + 65536)
				{
					num37 = result2 & 0xFFFFFFFFFFFF0000uL;
					try
					{
						array10 = procMem3.Read(num37, 65536);
					}
					catch
					{
						array10 = null;
						num35++;
						continue;
					}
					if (array10.Length < 4)
					{
						array10 = null;
						num35++;
						continue;
					}
				}
				int num40 = (int)(result2 - num37);
				if (num40 + 4 > array10.Length)
				{
					continue;
				}
				int num41 = BitConverter.ToInt32(array10, num40);
				if (num41 != num39 && (!flag2 || num41 == num39 - 1))
				{
					num34++;
					streamWriter?.WriteLine($"{result2:x}");
					if (num36++ < 200)
					{
						Console.WriteLine($"  0x{result2:X}   {num39} → {num41}   (Δ {num41 - num39})");
					}
				}
			}
			streamWriter?.Dispose();
			Console.WriteLine($"共 {num34} 处变化{((num36 >= 200) ? " (只显示前 200)" : "")}{((num35 > 0) ? $", {num35} 块读不到" : "")}" + ((text9 != null) ? ("; 地址已写入 " + text9) : ""));
			Console.WriteLine("MEMDIFF OK");
			return 0;
		}
		if (args.Length != 0 && args[0] == "--filtervals")
		{
			Console.OutputEncoding = Encoding.UTF8;
			if (args.Length < 3)
			{
				Console.WriteLine("用法: --filtervals <地址文件> <目标值>");
				return 1;
			}
			int num42 = Process.GetProcessesByName("AzerothSurvivors").FirstOrDefault()?.Id ?? 0;
			if (num42 == 0)
			{
				Console.WriteLine("FILTERVAL FAIL — 没找到游戏");
				return 1;
			}
			using ProcMem procMem4 = ProcMem.Open(num42);
			int num43 = int.Parse(args[2]);
			string text10 = ((args.Length > 3 && !args[3].StartsWith("--")) ? args[3] : null);
			Dictionary<int, int> dictionary4 = new Dictionary<int, int>();
			List<ulong> list6 = new List<ulong>();
			ulong num44 = ulong.MaxValue;
			byte[] array11 = null;
			int num45 = 0;
			foreach (string item19 in File.ReadLines(args[1]))
			{
				string text11 = item19.Trim();
				if (text11.Length == 0 || !ulong.TryParse(text11, NumberStyles.HexNumber, null, out var result3))
				{
					continue;
				}
				if (array11 == null || result3 < num44 || result3 >= num44 + 65536)
				{
					num44 = result3 & 0xFFFFFFFFFFFF0000uL;
					try
					{
						array11 = procMem4.Read(num44, 65536);
					}
					catch
					{
						array11 = null;
						continue;
					}
				}
				int num46 = (int)(result3 - num44);
				if (num46 + 4 <= array11.Length)
				{
					int num47 = BitConverter.ToInt32(array11, num46);
					num45++;
					dictionary4[num47] = ((!dictionary4.TryGetValue(num47, out var value9)) ? 1 : (value9 + 1));
					if (num47 == num43)
					{
						list6.Add(result3);
					}
				}
			}
			Console.WriteLine($"读 {num45} 个地址, 值分布:");
			foreach (KeyValuePair<int, int> item20 in dictionary4.OrderByDescending((KeyValuePair<int, int> x) => x.Value).Take(12))
			{
				Console.WriteLine($"   = {item20.Key,-6} {item20.Value} 个");
			}
			Console.WriteLine($"\n== {num43} 的地址 ({list6.Count} 个):");
			foreach (ulong item21 in list6.Take(80))
			{
				Console.WriteLine($"  0x{item21:X}");
			}
			if (text10 != null)
			{
				File.WriteAllLines(text10, list6.Select((ulong a) => a.ToString("x")));
				Console.WriteLine("  (已写入 " + text10 + ")");
			}
			Console.WriteLine("FILTERVALS OK");
			return 0;
		}
		int num;
		if (args.Length != 0 && args[0] == "--childscan")
		{
			Console.OutputEncoding = Encoding.UTF8;
			if (args.Length < 2)
			{
				Console.WriteLine("用法: --childscan <值> [neighbors]");
				return 1;
			}
			int num48 = int.Parse(args[1]);
			int num49 = ((args.Length > 2) ? int.Parse(args[2]) : 6);
			if (!TryPlayerBase(out ulong pbase2, out num, out ProcMem mem2))
			{
				Console.WriteLine("CHILDSCAN FAIL — 抓不到玩家结构");
				return 1;
			}
			Console.WriteLine($"玩家结构 0x{pbase2:X}, 找 i32 == {num48} 的子字段");
			byte[] value10 = mem2.Read(pbase2, 2048);
			HashSet<ulong> hashSet = new HashSet<ulong>();
			int num50 = 0;
			int num51 = 0;
			for (int num52 = 0; num52 < 2048; num52 += 8)
			{
				ulong num53 = BitConverter.ToUInt64(value10, num52);
				if (num53 < 17592186044416L || num53 > 140737488355327L || !hashSet.Add(num53))
				{
					continue;
				}
				num51++;
				byte[] value11;
				try
				{
					value11 = mem2.Read(num53, 1024);
				}
				catch
				{
					continue;
				}
				for (int num54 = 0; num54 < 1024; num54 += 4)
				{
					if (BitConverter.ToInt32(value11, num54) != num48)
					{
						continue;
					}
					int num55 = 0;
					for (int num56 = Math.Max(0, num54 - 64); num56 + 4 <= Math.Min(1024, num54 + 64); num56 += 4)
					{
						int num57 = BitConverter.ToInt32(value11, num56);
						if (num57 >= 0 && num57 <= 10)
						{
							num55++;
						}
					}
					if (num55 >= num49)
					{
						Console.WriteLine($"  struct+0x{num52:x3} → 0x{num53:X} +0x{num54:x3} = {num48}   (邻域小整数 {num55})");
						num50++;
					}
				}
			}
			Console.WriteLine($"解引用 {num51} 个指针, 命中 {num50} 处");
			Console.WriteLine("CHILDSCAN OK");
			return 0;
		}
		if (args.Length != 0 && args[0] == "--snap")
		{
			Console.OutputEncoding = Encoding.UTF8;
			string text12 = ((args.Length > 1) ? args[1] : "snap.txt");
			int num58 = ((args.Length > 2) ? Convert.ToInt32(args[2].Replace("0x", ""), 16) : 1024);
			int num59 = ((args.Length > 3) ? Convert.ToInt32(args[3].Replace("0x", ""), 16) : 1024);
			if (!TryPlayerBase(out ulong pbase3, out num, out ProcMem mem3))
			{
				Console.WriteLine("SNAP FAIL — 抓不到玩家结构 (先进一局, 让生命钩跑一次)");
				return 1;
			}
			byte[] value12 = mem3.Read(pbase3 + (ulong)num58, num59);
			StringBuilder stringBuilder2 = new StringBuilder();
			StringBuilder stringBuilder3 = stringBuilder2;
			StringBuilder stringBuilder4 = stringBuilder3;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(2, 3, stringBuilder3);
			handler.AppendFormatted(pbase3, "x");
			handler.AppendLiteral(" ");
			handler.AppendFormatted(num58, "x");
			handler.AppendLiteral(" ");
			handler.AppendFormatted(num59, "x");
			stringBuilder4.AppendLine(ref handler);
			for (int num60 = 0; num60 < num59; num60 += 4)
			{
				stringBuilder3 = stringBuilder2;
				StringBuilder stringBuilder5 = stringBuilder3;
				handler = new StringBuilder.AppendInterpolatedStringHandler(1, 2, stringBuilder3);
				handler.AppendFormatted(num60, "x");
				handler.AppendLiteral("\t");
				handler.AppendFormatted(BitConverter.ToInt32(value12, num60));
				stringBuilder5.AppendLine(ref handler);
			}
			File.WriteAllText(text12, stringBuilder2.ToString());
			Console.WriteLine($"快照: 结构 0x{pbase3:X} [+0x{num58:x} .. +0x{num58 + num59:x}) → {text12}");
			Console.WriteLine("现在去游戏里**用一次放逐**, 回来跑 --diff " + text12);
			Console.WriteLine("SNAP OK");
			return 0;
		}
		if (args.Length != 0 && args[0] == "--diff")
		{
			Console.OutputEncoding = Encoding.UTF8;
			if (args.Length < 2 || !File.Exists(args[1]))
			{
				Console.WriteLine("用法: --diff <snap 文件>");
				return 1;
			}
			string[] array12 = File.ReadAllLines(args[1]);
			string[] array13 = array12[0].Split(' ');
			ulong num61 = ulong.Parse(array13[0], NumberStyles.HexNumber);
			int num62 = Convert.ToInt32(array13[1], 16);
			int num63 = Convert.ToInt32(array13[2], 16);
			if (!TryPlayerBase(out ulong pbase4, out num, out ProcMem mem4))
			{
				Console.WriteLine("DIFF FAIL — 抓不到玩家结构 (结构可能已重建, 重新 --snap)");
				return 1;
			}
			Console.WriteLine($"旧结构 0x{num61:X} → 现结构 0x{pbase4:X}{((num61 != pbase4) ? "  (已重建, 偏移仍可比)" : "")}");
			byte[] value13 = mem4.Read(pbase4 + (ulong)num62, num63);
			Dictionary<int, int> dictionary5 = new Dictionary<int, int>();
			foreach (string item22 in array12.Skip(1))
			{
				string[] array14 = item22.Split('\t');
				if (array14.Length == 2 && int.TryParse(array14[0], NumberStyles.HexNumber, null, out var result4) && int.TryParse(array14[1], out var result5))
				{
					dictionary5[result4] = result5;
				}
			}
			int num64 = 0;
			for (int num65 = 0; num65 < num63; num65 += 4)
			{
				if (dictionary5.TryGetValue(num65, out var value14))
				{
					int num66 = BitConverter.ToInt32(value13, num65);
					if (value14 != num66)
					{
						Console.WriteLine($"  +0x{num62 + num65:x3}   {value14,12} → {num66,12}   (Δ {num66 - value14,4})");
						num64++;
					}
				}
			}
			Console.WriteLine((num64 == 0) ? "  没有字段变化" : $"  共 {num64} 处变化");
			Console.WriteLine("DIFF OK");
			return 0;
		}
		List<Feature> feats;
		int num77;
		object value15;
		if (args.Length != 0 && args[0] == "--locktest")
		{
			Console.OutputEncoding = Encoding.UTF8;
			int num67 = Process.GetProcessesByName("AzerothSurvivors").FirstOrDefault()?.Id ?? 0;
			if (num67 == 0)
			{
				Console.WriteLine("LOCKTEST FAIL — 没找到游戏");
				return 1;
			}
			int num68 = ((args.Length > 1) ? int.Parse(args[1]) : 123456);
			int num69 = ((args.Length > 2) ? int.Parse(args[2]) : 77);
			int num70 = ((args.Length > 3) ? int.Parse(args[3]) : 66);
			feats = Features.Defaults();
			GameSession gameSession5 = new GameSession(feats, Process.GetProcessById(num67).MainModule.FileName);
			gameSession5.Attach(num67);
			ulong num71 = gameSession5.PlayerPtr();
			Console.WriteLine($"player=0x{num71:X}  gold=+0x{gameSession5.Anch.PlayerGoldDisp:x} reroll=+0x{gameSession5.Anch.PlayerRerollDisp:x} banish=+0x{gameSession5.Anch.PlayerBanishDisp:x}");
			if (num71 == 0L)
			{
				Console.WriteLine("LOCKTEST FAIL — 拿不到玩家结构 (先进一局冒险)");
				return 1;
			}
			Console.WriteLine($"写入前: 金币={gameSession5.ReadPlayerInt(gameSession5.Anch.PlayerGoldDisp)} 重抽={gameSession5.ReadPlayerInt(gameSession5.Anch.PlayerRerollDisp)} 放逐={gameSession5.ReadPlayerInt(gameSession5.Anch.PlayerBanishDisp)}");
			Set("gold", num68);
			Set("reroll", num69);
			Set("banish", num70);
			gameSession5.RefreshLocks();
			int num72 = ((args.Length > 4) ? Math.Clamp(int.Parse(args[4]), 0, 120) : 0);
			for (int num73 = 0; num73 < num72 * 5 / 2; num73++)
			{
				Thread.Sleep(400);
				gameSession5.RefreshLocks();
			}
			int num74 = gameSession5.ReadPlayerInt(gameSession5.Anch.PlayerGoldDisp) ?? (-1);
			int num75 = gameSession5.ReadPlayerInt(gameSession5.Anch.PlayerRerollDisp) ?? (-1);
			int num76 = gameSession5.ReadPlayerInt(gameSession5.Anch.PlayerBanishDisp) ?? (-1);
			Console.WriteLine($"写入后: 金币={num74} 重抽={num75} 放逐={num76}   (期望 {num68} / {num69} / {num70})");
			Feature feature2 = feats.First((Feature x) => x.Key == "gold");
			Feature feature3 = feats.First((Feature x) => x.Key == "reroll");
			Feature feature4 = feats.First((Feature x) => x.Key == "banish");
			Console.WriteLine($"实时读数标签: 金币=\"{feature2.LiveText}\" 重抽=\"{feature3.LiveText}\" 放逐=\"{feature4.LiveText}\"");
			if (num74 == num68 && num75 == num69)
			{
				num77 = ((num76 == num70) ? 1 : 0);
				if (num77 != 0)
				{
					value15 = "LOCKTEST OK";
					goto IL_3cdd;
				}
			}
			else
			{
				num77 = 0;
			}
			value15 = "LOCKTEST FAIL — 三处没全部写上";
			goto IL_3cdd;
		}
		if (args.Length != 0 && args[0] == "--dumpmem")
		{
			Console.OutputEncoding = Encoding.UTF8;
			if (args.Length < 2)
			{
				Console.WriteLine("用法: --dumpmem <hex addr> [len]");
				return 1;
			}
			ulong addr2 = Convert.ToUInt64(args[1].Replace("0x", ""), 16);
			int num78 = ((args.Length > 2) ? Convert.ToInt32(args[2].Replace("0x", ""), 16) : 1024);
			int num79 = Process.GetProcessesByName("AzerothSurvivors").FirstOrDefault()?.Id ?? 0;
			if (num79 == 0)
			{
				Console.WriteLine("DUMP FAIL — 没找到游戏进程");
				return 1;
			}
			using ProcMem procMem5 = ProcMem.Open(num79);
			byte[] buf = procMem5.Read(addr2, num78);
			int off;
			for (off = 0; off < num78; off += 16)
			{
				string value16 = string.Join(" ", from j in Enumerable.Range(0, 4)
					select BitConverter.ToInt32(buf, off + j * 4).ToString().PadLeft(11));
				string value17 = string.Join(" ", Enumerable.Range(0, 4).Select(delegate(int j)
				{
					float num113 = BitConverter.ToSingle(buf, off + j * 4);
					return (!float.IsFinite(num113) || !(Math.Abs(num113) < 1000000f) || !(Math.Abs(num113) > 1E-06f)) ? "        -" : num113.ToString("0.###").PadLeft(9);
				}));
				Console.WriteLine($"  +0x{off:x4}  {value16}  | {value17}");
			}
			Console.WriteLine("\n--- 值在 0..500 的 i32 (可能是金币/次数类) ---");
			for (int num80 = 0; num80 < num78; num80 += 4)
			{
				int num81 = BitConverter.ToInt32(buf, num80);
				if (num81 >= 0 && num81 <= 500)
				{
					Console.WriteLine($"  +0x{num80:x4} = {num81}");
				}
			}
			Console.WriteLine("DUMP OK");
			return 0;
		}
		if (args.Length != 0 && args[0] == "--watchplayer")
		{
			Console.OutputEncoding = Encoding.UTF8;
			int result6;
			int num82 = ((args.Length > 1 && int.TryParse(args[1], out result6)) ? result6 : 40);
			int num83 = Process.GetProcessesByName("AzerothSurvivors").FirstOrDefault()?.Id ?? 0;
			if (num83 == 0)
			{
				Console.WriteLine("WATCH FAIL — 没找到游戏进程");
				return 1;
			}
			GameSession gameSession6 = new GameSession(Features.Defaults(), "K:\\AzerothSurvivors\\AzerothSurvivors.exe");
			gameSession6.Pe = new PeImage(gameSession6.ExePath);
			gameSession6.Anch = Profiles.TryRestore(gameSession6.Pe) ?? Anchors.Locate(gameSession6.Pe);
			if (gameSession6.Anch.PlayerGoldDisp == 0)
			{
				Anchors.LocatePlayerHook(gameSession6.Pe, gameSession6.Anch);
			}
			gameSession6.Plan = CaveGen.Build(gameSession6.Anch, new float[15]);
			using ProcMem procMem6 = ProcMem.Open(num83);
			gameSession6.Proc = procMem6;
			gameSession6.Base = ProcMem.GetModuleBase(num83);
			ulong num84 = 0uL;
			for (int num85 = 0; num85 < 1024; num85++)
			{
				if (num84 != 0L)
				{
					break;
				}
				ulong num86 = gameSession6.Base + gameSession6.Plan.CaveRva + (ulong)((long)num85 * 4096L);
				try
				{
					if (((ReadOnlySpan<byte>)procMem6.Read(num86 + 384, CaveGen.MagicBytes.Length)).SequenceEqual((ReadOnlySpan<byte>)CaveGen.MagicBytes))
					{
						num84 = num86;
					}
				}
				catch
				{
				}
			}
			if (num84 == 0L)
			{
				Console.WriteLine("WATCH FAIL — 没找到代码洞");
				return 1;
			}
			Console.WriteLine($"等待生命钩执行… (最多 {num82} 秒, 请恢复游戏)");
			Stopwatch stopwatch3 = Stopwatch.StartNew();
			ulong num87 = 0uL;
			while (stopwatch3.Elapsed.TotalSeconds < (double)num82)
			{
				Thread.Sleep(500);
				try
				{
					num87 = BitConverter.ToUInt64(procMem6.Read(num84 + 400, 8), 0);
				}
				catch
				{
				}
				if (num87 > 65536)
				{
					break;
				}
			}
			if (num87 <= 65536)
			{
				Console.WriteLine($"WATCH — {num82}s 内没抓到 (槽位 0x{num87:X})");
				return 2;
			}
			Console.WriteLine($"抓到玩家结构 0x{num87:X}  ({stopwatch3.Elapsed.TotalSeconds:0.0}s)");
			Console.WriteLine($"  maxhp +0x{gameSession6.Anch.MaxHpDisp:x4} = {procMem6.ReadFloat(num87 + (uint)gameSession6.Anch.MaxHpDisp):0.##}");
			Console.WriteLine($"  金币  +0x{gameSession6.Anch.PlayerGoldDisp:x4} = {procMem6.ReadInt(num87 + (uint)gameSession6.Anch.PlayerGoldDisp)}");
			Console.WriteLine($"  重抽  +0x{gameSession6.Anch.PlayerRerollDisp:x4} = {procMem6.ReadInt(num87 + (uint)gameSession6.Anch.PlayerRerollDisp)}");
			Console.WriteLine("结构 dump (+0x400 .. +0x600):");
			byte[] value18 = procMem6.Read(num87 + 1024, 512);
			for (int num88 = 0; num88 < 512; num88 += 16)
			{
				Console.WriteLine($"  +0x{1024 + num88:x3}  {BitConverter.ToInt32(value18, num88),11} {BitConverter.ToInt32(value18, num88 + 4),11} {BitConverter.ToInt32(value18, num88 + 8),11} {BitConverter.ToInt32(value18, num88 + 12),11}  | {BitConverter.ToSingle(value18, num88),8:0.##} {BitConverter.ToSingle(value18, num88 + 4),8:0.##} {BitConverter.ToSingle(value18, num88 + 8),8:0.##} {BitConverter.ToSingle(value18, num88 + 12),8:0.##}");
			}
			Console.WriteLine("WATCH OK");
			return 0;
		}
		if (args.Length != 0 && args[0] == "--structscan")
		{
			Console.OutputEncoding = Encoding.UTF8;
			int num89 = Process.GetProcessesByName("AzerothSurvivors").FirstOrDefault()?.Id ?? 0;
			if (num89 == 0)
			{
				Console.WriteLine("STRUCT FAIL — 没找到游戏进程");
				return 1;
			}
			int result7;
			int? num90 = ((args.Length > 1 && int.TryParse(args[1], out result7)) ? new int?(result7) : ((int?)null));
			PeImage pe = new PeImage("K:\\AzerothSurvivors\\AzerothSurvivors.exe");
			Anchors.AnchorResult anchorResult = Profiles.TryRestore(pe) ?? Anchors.Locate(pe);
			if (anchorResult.PlayerGoldDisp == 0)
			{
				Anchors.LocatePlayerHook(pe, anchorResult);
			}
			int num91 = anchorResult.PlayerGoldDisp - anchorResult.MaxHpDisp;
			int num92 = anchorResult.PlayerRerollDisp - anchorResult.MaxHpDisp;
			Console.WriteLine($"pid={num89} maxhp_disp=0x{anchorResult.MaxHpDisp:x} 金币=+{num91:x} 重抽=+{num92:x} 金币提示={num90?.ToString() ?? "无"}");
			using ProcMem procMem7 = ProcMem.Open(num89);
			Stopwatch stopwatch4 = Stopwatch.StartNew();
			List<(ulong, float, int, int)> list7 = PlayerScan.ScanByMaxHp(procMem7, num91, num92, num90);
			stopwatch4.Stop();
			Console.WriteLine($"命中 {list7.Count} 处, {stopwatch4.ElapsedMilliseconds} ms");
			foreach (var item23 in list7.Take(10))
			{
				ulong item2 = item23.Item1;
				float item3 = item23.Item2;
				int item4 = item23.Item3;
				int item5 = item23.Item4;
				ulong value19 = item2 - (ulong)anchorResult.MaxHpDisp;
				Console.WriteLine($"  maxhp@{item2:X} hp={item3:0.##} 金币={item4} 重抽={item5}  → 结构基址 0x{value19:X}");
			}
			if (list7.Count > 0)
			{
				foreach (var item24 in list7.Take(3))
				{
					ulong item6 = item24.Item1;
					float item7 = item24.Item2;
					int item8 = item24.Item3;
					int item9 = item24.Item4;
					ulong num93 = item6 - (ulong)anchorResult.MaxHpDisp;
					Console.WriteLine($"\n=== 候选结构 0x{num93:X}  maxhp={item7:0.##} 金币={item8} 重抽={item9} ===");
					byte[] value20 = procMem7.Read(num93 + 1024, 544);
					for (int num94 = 0; num94 < 544; num94 += 16)
					{
						Console.WriteLine($"  +0x{1024 + num94:x3}  {BitConverter.ToInt32(value20, num94),11} {BitConverter.ToInt32(value20, num94 + 4),11} {BitConverter.ToInt32(value20, num94 + 8),11} {BitConverter.ToInt32(value20, num94 + 12),11}  | {BitConverter.ToSingle(value20, num94),8:0.##} {BitConverter.ToSingle(value20, num94 + 4),8:0.##} {BitConverter.ToSingle(value20, num94 + 8),8:0.##} {BitConverter.ToSingle(value20, num94 + 12),8:0.##}");
					}
				}
			}
			Console.WriteLine((list7.Count == 0) ? "STRUCT — 没命中" : "STRUCT OK");
			return (list7.Count == 0) ? 2 : 0;
		}
		if (args.Length != 0 && args[0] == "--pairscan")
		{
			Console.OutputEncoding = Encoding.UTF8;
			int num95 = Process.GetProcessesByName("AzerothSurvivors").FirstOrDefault()?.Id ?? 0;
			if (num95 == 0)
			{
				Console.WriteLine("PAIR FAIL — 没找到游戏进程");
				return 1;
			}
			if (args.Length < 3 || !int.TryParse(args[1], out var result8) || !int.TryParse(args[2], out var result9))
			{
				Console.WriteLine("用法: --pairscan <金币> <重抽> [间距]");
				return 1;
			}
			int result10;
			int num96 = ((args.Length > 3 && int.TryParse(args[3], out result10)) ? result10 : 88);
			using ProcMem procMem8 = ProcMem.Open(num95);
			Stopwatch stopwatch5 = Stopwatch.StartNew();
			List<(ulong, int, int, ulong)> list8 = PlayerScan.ScanPair(procMem8, num96, result8, result9);
			stopwatch5.Stop();
			Console.WriteLine($"pid={num95} 金币={result8} 重抽={result9} 间距=0x{num96:x}  →  命中 {list8.Count} 处, {stopwatch5.ElapsedMilliseconds} ms");
			foreach (var item25 in list8.Take(20))
			{
				ulong item10 = item25.Item1;
				ulong item11 = item25.Item4;
				string value21 = "";
				try
				{
					byte[] b = procMem8.Read(item10 - 32, 128);
					value21 = string.Join(" ", from j in Enumerable.Range(0, 8)
						select BitConverter.ToInt32(b, j * 4));
				}
				catch
				{
				}
				Console.WriteLine($"  {item10:X}  (区域 {item11:X})  周边i32: {value21}");
			}
			Console.WriteLine((list8.Count == 0) ? "PAIR — 没命中" : "PAIR OK");
			return (list8.Count == 0) ? 2 : 0;
		}
		if (args.Length != 0 && args[0] == "--scanplayer")
		{
			Console.OutputEncoding = Encoding.UTF8;
			int num97 = Process.GetProcessesByName("AzerothSurvivors").FirstOrDefault()?.Id ?? 0;
			if (num97 == 0)
			{
				Console.WriteLine("SCAN FAIL — 没找到游戏进程");
				return 1;
			}
			int result11;
			int? num98 = ((args.Length > 1 && int.TryParse(args[1], out result11)) ? new int?(result11) : ((int?)null));
			int result12;
			int rerollHint = ((args.Length > 2 && int.TryParse(args[2], out result12)) ? result12 : (-1));
			PeImage pe2 = new PeImage("K:\\AzerothSurvivors\\AzerothSurvivors.exe");
			Anchors.AnchorResult anchorResult2 = Profiles.TryRestore(pe2) ?? Anchors.Locate(pe2);
			if (anchorResult2.Ok && anchorResult2.PlayerGoldDisp == 0)
			{
				Anchors.LocatePlayerHook(pe2, anchorResult2);
			}
			Console.WriteLine($"pid={num97} gold_disp=0x{anchorResult2.PlayerGoldDisp:x} reroll_disp=0x{anchorResult2.PlayerRerollDisp:x} lucky_disp=0x{anchorResult2.PlayerGoldDisp - 68:x}  金币提示={num98?.ToString() ?? "无"}");
			using ProcMem mem5 = ProcMem.Open(num97);
			(ulong Base, uint Size) moduleInfo = ProcMem.GetModuleInfo(num97);
			ulong item12 = moduleInfo.Base;
			uint item13 = moduleInfo.Size;
			Stopwatch stopwatch6 = Stopwatch.StartNew();
			List<PlayerScan.Hit> list9 = PlayerScan.Scan(mem5, item12, item13, anchorResult2.PlayerGoldDisp, anchorResult2.PlayerRerollDisp, anchorResult2.PlayerGoldDisp - 68, num98);
			stopwatch6.Stop();
			int count2 = list9.Count;
			if (rerollHint >= 0)
			{
				list9 = list9.Where((PlayerScan.Hit h) => h.Reroll == rerollHint).ToList();
				Console.WriteLine($"再按重抽={rerollHint} 过滤");
			}
			Console.WriteLine($"耗时 {stopwatch6.ElapsedMilliseconds} ms, 候选 {count2} 个" + ((rerollHint >= 0) ? $", 过滤后 {list9.Count}" : ""));
			foreach (PlayerScan.Hit item26 in list9.Take(30))
			{
				Console.WriteLine("  " + item26);
			}
			PlayerScan.Hit hit = (from h in list9
				where h.FirstQwordIsCodePtr
				orderby h.Score descending
				select h).FirstOrDefault();
			if (hit != null)
			{
				Console.WriteLine($"最像的: {hit}");
			}
			Console.WriteLine((list9.Count == 0) ? "SCAN — 没有候选" : "SCAN OK");
			return (list9.Count == 0) ? 2 : 0;
		}
		if (args.Length != 0 && args[0] == "--probe")
		{
			Console.OutputEncoding = Encoding.UTF8;
			int result13;
			int num99 = ((args.Length > 1 && int.TryParse(args[1], out result13)) ? result13 : (Process.GetProcessesByName("AzerothSurvivors").FirstOrDefault()?.Id ?? 0));
			if (num99 == 0)
			{
				Console.WriteLine("PROBE FAIL — 没找到 AzerothSurvivors.exe 进程");
				return 1;
			}
			Console.WriteLine($"pid={num99}");
			List<Feature> list10 = Features.Defaults();
			foreach (Feature item27 in list10)
			{
				item27.Enabled = item27.DefaultOn;
				item27.Value = item27.OnValue;
			}
			GameSession gameSession7 = new GameSession(list10, "K:\\AzerothSurvivors\\AzerothSurvivors.exe");
			gameSession7.Pe = new PeImage(gameSession7.ExePath);
			gameSession7.Anch = Profiles.TryRestore(gameSession7.Pe) ?? Anchors.Locate(gameSession7.Pe);
			if (gameSession7.Anch.Ok && gameSession7.Anch.PlayerGoldDisp == 0 && Anchors.LocatePlayerHook(gameSession7.Pe, gameSession7.Anch))
			{
				Profiles.Record(gameSession7.Pe, gameSession7.Anch);
			}
			gameSession7.Plan = CaveGen.Build(gameSession7.Anch, new float[15]);
			using ProcMem procMem9 = ProcMem.Open(num99);
			gameSession7.Proc = procMem9;
			gameSession7.Base = ProcMem.GetModuleBase(num99);
			Console.WriteLine($"base=0x{gameSession7.Base:X}  profile={(gameSession7.Anch.FromProfile ? "命中" : "现场扫描")}");
			Console.WriteLine($"cave_rva=0x{gameSession7.Plan.CaveRva:x}  maxhp_disp=0x{gameSession7.Anch.MaxHpDisp:x}  gold_disp=0x{gameSession7.Anch.PlayerGoldDisp:x}  reroll_disp=0x{gameSession7.Anch.PlayerRerollDisp:x}  slot_off=0x{gameSession7.Anch.PlayerSlotOff:x}");
			ulong num100 = 0uL;
			for (int num101 = 0; num101 < 1024; num101++)
			{
				if (num100 != 0L)
				{
					break;
				}
				ulong num102 = gameSession7.Base + gameSession7.Plan.CaveRva + (ulong)((long)num101 * 4096L);
				try
				{
					if (((ReadOnlySpan<byte>)procMem9.Read(num102 + 384, CaveGen.MagicBytes.Length)).SequenceEqual((ReadOnlySpan<byte>)CaveGen.MagicBytes))
					{
						num100 = num102;
					}
				}
				catch
				{
				}
			}
			if (num100 == 0L)
			{
				Console.WriteLine("洞: 没找到 (游戏不是这个修改器启动的?)");
				Console.WriteLine("PROBE FAIL");
				return 1;
			}
			Console.WriteLine($"洞: 0x{num100:X}  (相对 base +0x{num100 - gameSession7.Base:x})");
			if (num100 != gameSession7.Base + gameSession7.Plan.CaveRva)
			{
				Console.WriteLine($"  (与计划 +0x{gameSession7.Plan.CaveRva:x} 不同, 按实际地址重建计划)");
				gameSession7.Anch.CaveRva = (uint)(num100 - gameSession7.Base);
				gameSession7.Plan = CaveGen.Build(gameSession7.Anch, new float[15]);
			}
			int num103 = 0;
			int num104 = 0;
			foreach (var (num105, array15, text13) in gameSession7.Plan.Patches)
			{
				if (text13.Contains("代码洞"))
				{
					continue;
				}
				int num106 = Math.Min(array15.Length, 16);
				if (num106 != 0)
				{
					bool flag3;
					try
					{
						flag3 = procMem9.Read(gameSession7.Base + num105, num106).SequenceEqual(array15.Take(num106));
					}
					catch
					{
						flag3 = false;
					}
					if (flag3)
					{
						num103++;
						continue;
					}
					num104++;
					Console.WriteLine($"  ✗ {text13} @0x{num105:x} 内存字节与计划不符");
				}
			}
			Console.WriteLine($"补丁: {num103} 处在位 / {num104} 处不符");
			if (gameSession7.Anch.PlayerSlotOff == 0)
			{
				Console.WriteLine("槽位: 这个版本的锚点里没有玩家钩");
				Console.WriteLine("PROBE FAIL");
				return 1;
			}
			ulong num107 = BitConverter.ToUInt64(procMem9.Read(num100 + (uint)gameSession7.Anch.PlayerSlotOff, 8), 0);
			Console.WriteLine($"槽位: 0x{num107:X}  {((num107 == 0L) ? "← 钩子还没触发过 (没进冒险 / 暂停中)" : "")}");
			if (num107 == 0L)
			{
				Console.WriteLine("PROBE SKIP — 槽位空, 进去开一局再看");
				return 2;
			}
			Console.WriteLine($"玩家结构 0x{num107:X}");
			(string, int)[] array16 = new(string, int)[4]
			{
				("金币", gameSession7.Anch.PlayerGoldDisp),
				("重抽", gameSession7.Anch.PlayerRerollDisp),
				("金币-0x10", gameSession7.Anch.PlayerGoldDisp - 16),
				("重抽+8", gameSession7.Anch.PlayerRerollDisp + 8)
			};
			for (num = 0; num < array16.Length; num++)
			{
				var (value22, num108) = array16[num];
				try
				{
					Console.WriteLine($"  +0x{num108:x4}  {value22,-10} = {procMem9.ReadInt(num107 + (uint)num108)}");
				}
				catch
				{
					Console.WriteLine($"  +0x{num108:x4}  {value22,-10} = <读失败>");
				}
			}
			int num109 = procMem9.ReadInt(num107 + (uint)gameSession7.Anch.PlayerGoldDisp);
			Console.WriteLine($"合理性校验: 金币={num109} → {((num109 >= 0 && num109 <= 1000000000) ? "通过" : "不通过 (PlayerPtr 会返回 0)")}");
			Console.WriteLine("PROBE OK");
			return 0;
		}
		if (args.Length != 0 && args[0] == "--playertest")
		{
			Console.OutputEncoding = Encoding.UTF8;
			string exePath5 = ((args.Length > 1) ? args[1] : "K:\\AzerothSurvivors\\AzerothSurvivors.exe");
			int result14;
			int num110 = ((args.Length > 2 && int.TryParse(args[2], out result14)) ? result14 : 180);
			List<Feature> list11 = Features.Defaults();
			Feature feature5 = list11.First((Feature f) => f.Key == "gold");
			Feature feature6 = list11.First((Feature f) => f.Key == "reroll");
			feature5.Value = 123456f;
			feature6.Value = 42f;
			GameSession gameSession8 = new GameSession(list11, exePath5);
			int value23 = gameSession8.Launch();
			Console.WriteLine($"launched pid={value23} base={gameSession8.Base:X}");
			Console.WriteLine($"maxhp_disp=0x{gameSession8.Anch.MaxHpDisp:x} gold_disp=0x{gameSession8.Anch.PlayerGoldDisp:x} reroll_disp=0x{gameSession8.Anch.PlayerRerollDisp:x} slot=0x{gameSession8.Anch.PlayerSlotOff:x}");
			if (gameSession8.Anch.PlayerSlotOff == 0)
			{
				Console.WriteLine("PLAYERTEST FAIL — 这个版本没定位到玩家钩槽位");
				return 1;
			}
			bool flag4 = false;
			for (int num111 = 0; num111 < num110; num111++)
			{
				Thread.Sleep(1000);
				if (gameSession8.PlayerPtr() == 0L)
				{
					if (num111 % 10 == 0)
					{
						Console.WriteLine($"[{num111,3}s] 等待进入冒险… (槽位还没有玩家结构)");
					}
				}
				else if (!flag4)
				{
					flag4 = true;
					Console.WriteLine($"[{num111,3}s] 抓到玩家结构 0x{gameSession8.PlayerPtr():x}  金币={gameSession8.ReadPlayerInt(gameSession8.Anch.PlayerGoldDisp)}  重抽={gameSession8.ReadPlayerInt(gameSession8.Anch.PlayerRerollDisp)}");
					feature5.Enabled = true;
					feature6.Enabled = true;
					gameSession8.Apply(feature5);
					gameSession8.Apply(feature6);
					Thread.Sleep(250);
					Console.WriteLine($"        写入后  金币={gameSession8.ReadPlayerInt(gameSession8.Anch.PlayerGoldDisp)}  重抽={gameSession8.ReadPlayerInt(gameSession8.Anch.PlayerRerollDisp)}  (期望 {feature5.Value:0} / {feature6.Value:0})");
					gameSession8.RefreshLocks();
					Console.WriteLine("        锁定中  金币=" + feature5.LiveText + "  重抽=" + feature6.LiveText);
				}
				else
				{
					gameSession8.RefreshLocks();
					Console.WriteLine($"[{num111,3}s] 金币={feature5.LiveText,-9} 重抽={feature6.LiveText}");
				}
			}
			Console.WriteLine(flag4 ? "PLAYERTEST OK" : "PLAYERTEST SKIP — 没进冒险, 槽位一直是 0");
			if (!flag4)
			{
				return 2;
			}
			return 0;
		}
		if (args.Length != 0 && args[0] == "--plan")
		{
			string exePath6 = ((args.Length > 1) ? args[1] : "K:\\AzerothSurvivors\\AzerothSurvivors.exe");
			List<Feature> list12 = Features.Defaults();
			foreach (Feature item28 in list12)
			{
				item28.Enabled = item28.DefaultOn;
				item28.Value = item28.OnValue;
			}
			Dictionary<string, float> dictionary6 = new Dictionary<string, float>
			{
				["speed"] = 0.1f,
				["speedcap"] = 2.2f,
				["luck"] = 0.11f,
				["armor"] = 0.12f,
				["xp"] = 0.13f,
				["echo"] = 0.14f,
				["pickup"] = 0.9f,
				["regen"] = 0.17f,
				["area"] = 0.18f,
				["dmg"] = 0.19f,
				["targets"] = 20f,
				["crit"] = 0.3f,
				["talxp"] = 1.2f,
				["maxhp"] = 50f,
				["haste"] = 0.15f
			};
			foreach (Feature item29 in list12)
			{
				if (dictionary6.TryGetValue(item29.Key, out var value24))
				{
					item29.Value = value24;
					item29.Enabled = true;
				}
			}
			GameSession gameSession9 = new GameSession(list12, exePath6);
			gameSession9.Prepare();
			Anchors.AnchorResult anch = gameSession9.Anch;
			Console.OutputEncoding = Encoding.UTF8;
			Console.WriteLine("sha256=" + gameSession9.Pe.Sha256.Substring(0, 16));
			Console.WriteLine($"store_start={anch.StoreStart:x} main_hook={anch.MainHook:x} maxhp_hook={anch.MaxHpHook:x}");
			Console.WriteLine($"talxp_hook={anch.TalxpHook:x} talxp_call={anch.TalxpCall:x} crit_load={anch.CritLoad:x}");
			Console.WriteLine($"cave={anch.CaveRva:x} drop={anch.DropTable:x} rarity={anch.RarityTable:x} class={anch.ClassTable:x} patched={anch.AlreadyPatched}");
			Console.WriteLine($"maxhp_disp=0x{anch.MaxHpDisp:x} gold_disp=0x{anch.PlayerGoldDisp:x} reroll_disp=0x{anch.PlayerRerollDisp:x} banish_disp=0x{anch.PlayerBanishDisp:x} slot=0x{anch.PlayerSlotOff:x}");
			Console.WriteLine(PlayerLayout.Report(anch));
			Console.WriteLine($"haste_disp=0x{anch.HasteDisp:x} haste_store=0x{anch.HasteStore:x} len={anch.HasteStoreLen} reg=xmm{anch.HasteReg}" + ((anch.HasteStore == 0) ? "  ← 未定位到, 急速功能不可用" : ""));
			Console.WriteLine($"shape={anch.Shape} speed_cap={anch.SpeedCapOfficial:0.###} crit_mode={anch.CritMode} maxhp_addreg=xmm{anch.MaxHpAddReg} profile={(anch.FromProfile ? "hit" : "miss")} " + (anch.CaveAlloc ? "cave=alloc" : "cave=in-text"));
			foreach (var (value25, array17, value26) in gameSession9.Plan.Patches)
			{
				Console.WriteLine($"{value26} @{value25:x} len={array17.Length} hex={Convert.ToHexString(array17)}");
			}
			foreach (KeyValuePair<string, uint> item30 in gameSession9.Plan.CbRva)
			{
				Console.WriteLine($"cb {item30.Key} rva={item30.Value:x}");
			}
			foreach (Feature item31 in list12)
			{
				Console.WriteLine($"feat {item31.Key,-9} kind={((item31.Kind == FeatureKind.Haste) ? "Haste" : item31.Kind.ToString()),-12} on={item31.OnValue,8:0.###} off={item31.OffValue,8:0.###} val={item31.Value,8:0.###} en={item31.Enabled}");
			}
			return 0;
		}
		if (args.Length != 0 && args[0] == "--uitest")
		{
			Console.OutputEncoding = Encoding.UTF8;
			string shotDir = null;
			int num112 = Array.IndexOf(args, "--shots");
			if (num112 >= 0 && num112 + 1 < args.Length)
			{
				shotDir = Path.GetFullPath(args[num112 + 1]);
			}
			Exception err = null;
			bool finished = false;
			List<string> report = new List<string>();
			Thread thread = new Thread((ThreadStart)delegate
			{
				try
				{
					ApplicationConfiguration.Initialize();
					using MainForm mainForm = new MainForm(loadSettings: false)
					{
						StartPosition = FormStartPosition.Manual,
						Location = new Point(-10000, -10000),
						ShowInTaskbar = false
					};
					mainForm.Show();
					Application.DoEvents();
					if (mainForm.Width != 780)
					{
						throw new Exception($"窗口宽 {mainForm.Width}, 期望锁死 780");
					}
					if (mainForm.Height < 620)
					{
						throw new Exception($"窗口高 {mainForm.Height}, 小于 620");
					}
					PageLive root = Walk(mainForm).OfType<PageLive>().SingleOrDefault() ?? throw new Exception("没找到实时修改页");
					PageSave obj14 = Walk(mainForm).OfType<PageSave>().SingleOrDefault() ?? throw new Exception("没找到存档编辑页");
					PageRun root2 = Walk(mainForm).OfType<PageRun>().SingleOrDefault() ?? throw new Exception("没找到局内助手页");
					if (Walk(mainForm).OfType<PageSpeed>().SingleOrDefault() == null)
					{
						throw new Exception("没找到游戏倍速页");
					}
					report.Add($"  主窗口 780×{mainForm.Height} · 四页已挂载 ✓");
					BindingFlags bindingAttr = BindingFlags.Instance | BindingFlags.NonPublic;
					object value27 = typeof(MainForm).GetField("_t", bindingAttr).GetValue(mainForm);
					List<Feature> list13 = (List<Feature>)value27.GetType().GetField("Feats").GetValue(value27);
					if (list13.Count != 21)
					{
						throw new Exception($"功能项 {list13.Count}, 期望 21 (18 实时 + 3 局内)");
					}
					foreach (Feature item32 in list13.Where(Trainer.IsRunFeature))
					{
						if (item32.Enabled)
						{
							throw new Exception("启动后「" + item32.Name + "」仍是开启状态 —— 必须强制 OFF");
						}
					}
					report.Add($"  功能 {list13.Count} 项 · 局内三项每次启动强制 OFF ✓");
					int num113 = Walk(root).OfType<FeatureCell>().Count();
					int num114 = Walk(root2).OfType<RunCard>().Count();
					if (num113 != 18)
					{
						throw new Exception($"实时修改页 {num113} 格, 期望 18");
					}
					if (num114 != 3)
					{
						throw new Exception($"局内助手页 {num114} 张卡, 期望 3");
					}
					Array array18 = (Array)typeof(PageSave).GetField("_sections", bindingAttr).GetValue(obj14);
					if (array18.Length != 7)
					{
						throw new Exception($"存档页 {array18.Length} 个分区, 期望 7");
					}
					report.Add($"  实时页 {num113} 格 · 存档页 {array18.Length} 分区 · 局内助手 {num114} 卡 ✓");
					string[] obj15 = new string[4] { "稳健", "常用", "全开", "全关" };
					HashSet<string> hashSet2 = (from chip in Walk(root).OfType<Chip>()
						select chip.Text).ToHashSet();
					string[] array19 = obj15;
					foreach (string text14 in array19)
					{
						if (!hashSet2.Contains(text14))
						{
							throw new Exception("实时页缺预设: " + text14);
						}
					}
					report.Add("  预设 稳健 / 常用 / 全开 / 全关 ✓");
					Feature feature7 = list13.First((Feature x) => x.Key == "haste");
					if (feature7.DefaultOn || Math.Abs(feature7.OnValue - 0.15f) > 0.0001f || feature7.OffValue != 0f)
					{
						throw new Exception("急速默认值被改动");
					}
					if (!((ReadOnlySpan<string>)CaveGen.CbNames).Contains("haste"))
					{
						throw new Exception("控制块缺 haste 槽");
					}
					if (Math.Abs(GameSession.HasteCb(0.15f) - 0.85f) > 0.0001f)
					{
						throw new Exception("HasteCb 换算错误");
					}
					Feature feature8 = list13.First((Feature x) => x.Key == "crit");
					Feature feature9 = list13.First((Feature x) => x.Key == "armor");
					if (Math.Abs(feature8.OnValue - 0.15f) > 0.0001f || Math.Abs(feature9.OnValue - 0.2f) > 0.0001f)
					{
						throw new Exception("稳健挡默认值被改动");
					}
					foreach (Feature item33 in Features.Defaults())
					{
						if (item33.DefaultOn != Features.IsSafePreset(item33.Key))
						{
							throw new Exception(item33.Key + ": 初次启动默认值与稳健挡不一致");
						}
					}
					report.Add("  急速 0.15→0.85 · 稳健挡 暴击15%/护甲20% · 默认勾选同源 ✓");
					if (shotDir != null)
					{
						Directory.CreateDirectory(shotDir);
						for (int num116 = 0; num116 < 4; num116++)
						{
							mainForm.ShowPage(num116);
							Application.DoEvents();
							using Bitmap bitmap = new Bitmap(mainForm.ClientSize.Width, mainForm.ClientSize.Height);
							mainForm.DrawToBitmap(bitmap, new Rectangle(0, 0, bitmap.Width, bitmap.Height));
							bitmap.Save(Path.Combine(shotDir, $"ui-{num116}.png"), ImageFormat.Png);
						}
						report.Add("  四页截图 → " + shotDir);
					}
					mainForm.ShowPage(0);
					Application.DoEvents();
					List<FlatBtn> source = Walk((Control)typeof(MainForm).GetField("_navHost", bindingAttr).GetValue(mainForm)).OfType<FlatBtn>().ToList();
					FlatBtn flatBtn = source.SingleOrDefault((FlatBtn flatBtn3) => flatBtn3.Text == "游戏路径") ?? throw new Exception("顶部导航缺「游戏路径」按钮");
					FlatBtn flatBtn2 = source.SingleOrDefault((FlatBtn flatBtn3) => flatBtn3.Text == "启动游戏") ?? throw new Exception("顶部导航缺「启动游戏」按钮");
					if (flatBtn.Right > flatBtn2.Left)
					{
						throw new Exception($"「游戏路径」没放在「启动游戏」左边: {flatBtn.Bounds} / {flatBtn2.Bounds}");
					}
					List<string> list14 = (from flatBtn3 in Walk((Control)typeof(MainForm).GetField("_bar", bindingAttr).GetValue(mainForm)).OfType<FlatBtn>()
						select flatBtn3.Text).ToList();
					if (list14.Contains("全部关闭"))
					{
						throw new Exception("实时页底栏还有重复的「全部关闭」");
					}
					if (list14.Contains("游戏路径"))
					{
						throw new Exception("实时页底栏还有重复的「游戏路径」");
					}
					if (!list14.SequenceEqual(new string[2] { "兼容检查", "附加游戏" }))
					{
						throw new Exception("实时页底栏按钮不符合预期: " + string.Join("/", list14));
					}
					mainForm.ShowPage(1);
					Application.DoEvents();
					if (!Walk(mainForm).OfType<FlatBtn>().Any((FlatBtn flatBtn3) => flatBtn3.Text == "存档诊断"))
					{
						throw new Exception("存档页底部缺「存档诊断」按钮");
					}
					report.Add("  导航 游戏路径（启动游戏左侧）· 实时底栏 兼容检查/附加游戏 ✓");
				}
				catch (Exception ex4)
				{
					err = ex4;
				}
				finally
				{
					finished = true;
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			thread.Join(60000);
			if (!finished)
			{
				Console.WriteLine("UI 冒烟失败 ✗ 60 秒未结束");
				Environment.Exit(1);
			}
			if (err != null)
			{
				Console.WriteLine("UI 冒烟失败 ✗ " + err);
				Environment.Exit(1);
			}
			Console.WriteLine("UI 冒烟 OK ✓ (主窗口 + 四页 + 底栏)");
			foreach (string item34 in report)
			{
				Console.WriteLine(item34);
			}
			Environment.Exit(0);
			return 0;
		}
		DesktopElevation.Result result15 = DesktopElevation.Ensure(args);
		if (result15 != DesktopElevation.Result.Ready)
		{
			return (result15 != DesktopElevation.Result.Relaunched) ? 1 : 0;
		}
		InstallCrashHandlers();
		try
		{
			ApplicationConfiguration.Initialize();
			Application.Run(new MainForm());
		}
		catch (Exception ex)
		{
			LogCrash(ex);
		}
		return 0;
		IL_3cdd:
		Console.WriteLine((string?)value15);
		return (num77 == 0) ? 1 : 0;
		void Chk(string name, bool ok, string extra = "")
		{
			Console.WriteLine((ok ? "  ✓ " : "  ✗ ") + name + ((extra.Length > 0) ? ("  " + extra) : ""));
			if (!ok)
			{
				fail++;
			}
		}
		void Set(string key, int v)
		{
			Feature feature7 = feats.First((Feature x) => x.Key == key);
			feature7.Enabled = true;
			feature7.Value = v;
		}
	}

	private static void InstallCrashHandlers()
	{
		Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
		Application.ThreadException += delegate(object? sender, ThreadExceptionEventArgs e)
		{
			LogCrash(e.Exception);
		};
		AppDomain.CurrentDomain.UnhandledException += delegate(object? sender, UnhandledExceptionEventArgs e)
		{
			LogCrash(e.ExceptionObject as Exception);
		};
	}

	private static void LogCrash(Exception? ex)
	{
		string text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n" + (ex?.ToString() ?? "unknown exception") + "\r\n";
		string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AzerothTrainer", "last-crash.txt");
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			File.WriteAllText(path, text, Encoding.UTF8);
			File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "last-crash.txt"), text, Encoding.UTF8);
		}
		catch
		{
		}
		try
		{
			MessageBox.Show("修改器发生异常，已写入日志：\n" + path + "\n\n" + (ex?.Message ?? "unknown"), "AzerothTrainer 异常", MessageBoxButtons.OK, MessageBoxIcon.Error);
		}
		catch
		{
		}
	}

	private static bool TryPlayerBase(out ulong pbase, out int pid, out ProcMem mem)
	{
		pbase = 0uL;
		mem = null;
		pid = Process.GetProcessesByName("AzerothSurvivors").FirstOrDefault()?.Id ?? 0;
		if (pid == 0)
		{
			return false;
		}
		GameSession gameSession = new GameSession(Features.Defaults(), "K:\\AzerothSurvivors\\AzerothSurvivors.exe");
		gameSession.Pe = new PeImage(gameSession.ExePath);
		gameSession.Anch = Profiles.TryRestore(gameSession.Pe) ?? Anchors.Locate(gameSession.Pe);
		if (gameSession.Anch.PlayerGoldDisp == 0)
		{
			Anchors.LocatePlayerHook(gameSession.Pe, gameSession.Anch);
		}
		gameSession.Plan = CaveGen.Build(gameSession.Anch, new float[15]);
		gameSession.Proc = ProcMem.Open(pid);
		gameSession.Base = ProcMem.GetModuleBase(pid);
		gameSession.Active = true;
		mem = gameSession.Proc;
		if (!gameSession.LocateCave())
		{
			return false;
		}
		int playerSlotOff = gameSession.Anch.PlayerSlotOff;
		if (playerSlotOff == 0 || gameSession.Base == 0L)
		{
			return false;
		}
		pbase = BitConverter.ToUInt64(gameSession.Proc.Read(gameSession.Base + gameSession.Anch.CaveRva + (uint)playerSlotOff, 8), 0);
		if (pbase > 65536)
		{
			return pbase < 140737488355327L;
		}
		return false;
	}

	private static IEnumerable<Control> Walk(Control root)
	{
		foreach (Control c in root.Controls)
		{
			yield return c;
			foreach (Control item in Walk(c))
			{
				yield return item;
			}
		}
	}
}
