using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Iced.Intel;

namespace AzerothTrainer.Core;

public static class Anchors
{
	public sealed class FieldStore
	{
		public string Key = "";

		public int CbIdx;

		public uint Site;

		public int Len;

		public int Reg = -1;

		public int Disp;

		public bool FromSlot;
	}

	public sealed class AnchorResult
	{
		public uint StoreStart;

		public uint MainHook;

		public int MainHookLen;

		public int SpeedReg;

		public int Shape;

		public byte[] SpeedCopy = Array.Empty<byte>();

		public uint MaxHpHook;

		public int MaxHpReg;

		public int MaxHpDisp;

		public int MaxHpHookLen;

		public int MaxHpAddReg = 15;

		public int MaxHpClampReg = -1;

		public uint TalxpHook;

		public uint TalxpCall;

		public uint CritLoad;

		public List<(uint Site, int Len)> CritLoads = new List<(uint, int)>();

		public string CritMode = "redirect";

		public uint CritStore;

		public int CritStoreReg = -1;

		public int CritStoreLen;

		public float SpeedCapOfficial;

		public uint CaveRva;

		public bool CaveAlloc;

		public uint DropTable;

		public uint RarityTable;

		public uint ClassTable;

		public uint JewelryGoldValue;

		public uint RaceTable;

		public uint PlayerHook;

		public int PlayerHookLen = 7;

		public int PlayerGoldDisp;

		public int PlayerRerollDisp;

		public int PlayerBanishDisp;

		public int PlayerLayoutRevision;

		public Dictionary<string, PlayerCodeLocator.Field> PlayerFields = new Dictionary<string, PlayerCodeLocator.Field>();

		public int PlayerSlotOff;

		public bool AlreadyPatched;

		public bool FromProfile;

		public string Sha256 = "";

		public int SpeedDisp;

		public int CurrentHpDisp;

		public int CritDisp;

		public int RealtimeRevision;

		public uint RealtimeBodyStart;

		public uint RealtimeBodyEnd;

		public byte[] RealtimeBodyBytes = Array.Empty<byte>();

		public Dictionary<string, string> RealtimeFailures = new Dictionary<string, string>();

		public List<RealtimeNames.Evidence> RealtimeNameEvidence = new List<RealtimeNames.Evidence>();

		public int HasteDisp;

		public uint HasteStore;

		public int HasteStoreLen;

		public int HasteReg = -1;

		public Dictionary<string, FieldStore> Fields = new Dictionary<string, FieldStore>();

		public List<string> Errors = new List<string>();

		public bool Ok => Errors.Count == 0;
	}

	private static List<int> FindOffsets(PeImage pe, byte[] pat)
	{
		List<int> list = new List<int>();
		for (int i = 0; i <= pe.Data.Length - pat.Length; i++)
		{
			if (list.Count >= 8)
			{
				break;
			}
			if (pe.Data[i] != pat[0])
			{
				continue;
			}
			bool flag = true;
			for (int j = 1; j < pat.Length; j++)
			{
				if (pe.Data[i + j] != pat[j])
				{
					flag = false;
					break;
				}
			}
			if (flag)
			{
				list.Add(i);
			}
		}
		return list;
	}

	public static AnchorResult Locate(PeImage pe)
	{
		AnchorResult anchorResult = new AnchorResult
		{
			Sha256 = pe.Sha256
		};
		(string, uint, uint, uint, uint) tuple = pe.Sections.FirstOrDefault<(string, uint, uint, uint, uint)>(((string Name, uint Va, uint VSize, uint Raw, uint RSize) s) => s.Name == ".text");
		if (tuple.Item1 == null)
		{
			anchorResult.Errors.Add("找不到 .text 段 (不是 PE?)");
			return anchorResult;
		}
		uint textEnd = tuple.Item2 + Math.Max(tuple.Item3, tuple.Item5);
		if (!RealtimeCodeLocator.Locate(pe, anchorResult))
		{
			return anchorResult;
		}
		FindTalxpHook(pe, anchorResult, textEnd);
		FindDropAndRarity(pe, anchorResult);
		FindClassTable(pe, anchorResult);
		FindJewelry(pe, anchorResult);
		FindRace(pe, anchorResult);
		LocatePlayerHook(pe, anchorResult);
		PickCave(pe, anchorResult);
		return anchorResult;
	}

	public static bool LocatePlayerHook(PeImage pe, AnchorResult r)
	{
		if (r.MaxHpDisp == 0)
		{
			return false;
		}
		PlayerLayout.Configure(r, pe);
		r.PlayerHook = 0u;
		return true;
	}

	private static void FindTalxpHook(PeImage pe, AnchorResult r, uint textEnd)
	{
		int[] pattern = new int[14]
		{
			243, 15, 89, 194, 232, -1, -1, -1, -1, 243,
			72, 15, 44, 192
		};
		List<uint> list = (from num in pe.FindMasked(pattern, 4096u, textEnd)
			select num + 4).ToList();
		int[] pattern2 = new int[65]
		{
			243, 15, 89, 13, -1, -1, -1, -1, 243, 15,
			88, 206, 243, 15, 88, 200, 243, 15, 16, 5,
			-1, -1, -1, -1, 243, 15, 93, 248, 243, 15,
			89, 61, -1, -1, -1, -1, 243, 15, 94, 248,
			243, 15, 88, 61, -1, -1, -1, -1, 243, 15,
			89, 249, 15, 40, 199, 232, -1, -1, -1, -1,
			243, 72, 15, 44, 192
		};
		uint site;
		foreach (uint item in pe.FindMasked(pattern2, 4096u, textEnd))
		{
			site = item;
			if (Constant(0u, 40f) && Constant(16u, 11f) && Constant(28u, 1.6f) && Constant(40u, 1f))
			{
				list.Add(site + 55);
			}
		}
		List<uint> list2 = list.Where((uint call) => RealtimeCodeLocator.ReadBody(pe, call)?.Code.Any((Instruction i) => i.IP == call && i.Code == Code.Call_rel32_64 && pe.SecOf((uint)i.NearBranchTarget) == ".text") ?? false).ToList();
		if (list2.Count != 1)
		{
			r.Errors.Add($"天赋经验结算未唯一确认：旧乘法 / 区域倍率与基础经验 / 取整调用（字节候选 {list.Count}，函数内有效调用 {list2.Count}）");
		}
		else
		{
			r.TalxpHook = list2[0];
			r.TalxpCall = r.TalxpHook + 5 + (uint)pe.I32(r.TalxpHook + 1);
		}
		bool Constant(uint offset, float value)
		{
			uint num = site + offset;
			uint rva = num + 8 + (uint)pe.I32(num + 4);
			if (pe.SecOf(rva) == ".rdata")
			{
				return pe.F32(rva) == value;
			}
			return false;
		}
	}

	private static void FindDropAndRarity(PeImage pe, AnchorResult r)
	{
		r.DropTable = DropTableLocator.Locate(pe);
		byte[] array = new byte[24];
		for (int i = 0; i < 6; i++)
		{
			Array.Copy(BitConverter.GetBytes((new float[6] { 1f, 1.7f, 2.5f, 3.5f, 4.6f, 4f })[i]), 0, array, i * 4, 4);
		}
		List<uint> list = pe.FindBytes(array, 8);
		if (list.Count == 0)
		{
			return;
		}
		if (r.DropTable != 0)
		{
			list.Sort((uint a, uint b) => Math.Abs((long)a - (long)r.DropTable).CompareTo(Math.Abs((long)b - (long)r.DropTable)));
		}
		r.RarityTable = list[0];
	}

	private static void FindClassTable(PeImage pe, AnchorResult r)
	{
		if (ClassTable.Read(pe, out var tableRva).Count >= 8 && tableRva != 0)
		{
			r.ClassTable = tableRva;
			return;
		}
		byte[] array = new byte[9] { 1, 2, 3, 4, 5, 7, 8, 9, 11 };
		foreach (var item in pe.Sections.Where<(string, uint, uint, uint, uint)>(delegate((string Name, uint Va, uint VSize, uint Raw, uint RSize) s)
		{
			var (text, _, _, _, _) = s;
			return (text == ".rdata" || text == ".data") ? true : false;
		}))
		{
			for (long num = item.Item4; num < item.Item4 + item.Item5 - 1296; num += 4)
			{
				bool flag = true;
				for (int num2 = 0; num2 < 9; num2++)
				{
					if (pe.Data[num + num2 * 144 + 140] != array[num2])
					{
						flag = false;
						break;
					}
				}
				if (flag)
				{
					uint? num3 = pe.Off2Rva((int)num);
					if (num3.HasValue)
					{
						r.ClassTable = num3.Value;
						return;
					}
				}
			}
		}
	}

	private static void FindJewelry(PeImage pe, AnchorResult r)
	{
		byte[] bytes = Encoding.ASCII.GetBytes("eldre_thalas");
		foreach (int item in FindOffsets(pe, bytes))
		{
			uint? num = pe.Off2Rva(item);
			if (!num.HasValue)
			{
				continue;
			}
			ulong value = pe.ImageBase + num.Value;
			foreach (int item2 in FindOffsets(pe, BitConverter.GetBytes(value)))
			{
				if (item2 >= 12 && BitConverter.ToUInt32(pe.Data, item2 - 4) == 268)
				{
					uint? num2 = pe.Off2Rva(item2 - 8);
					if (num2.HasValue)
					{
						r.JewelryGoldValue = num2.Value;
						return;
					}
				}
			}
		}
	}

	private static void FindRace(PeImage pe, AnchorResult r)
	{
		byte[] bytes = Encoding.ASCII.GetBytes("shadowmeld");
		foreach (int item in FindOffsets(pe, bytes))
		{
			uint? num = pe.Off2Rva(item);
			if (!num.HasValue)
			{
				continue;
			}
			ulong value = pe.ImageBase + num.Value;
			foreach (int item2 in FindOffsets(pe, BitConverter.GetBytes(value)))
			{
				if (item2 < 48)
				{
					continue;
				}
				int num2 = item2 - 48;
				if (num2 + 84 <= pe.Data.Length && BitConverter.ToUInt32(pe.Data, num2 + 80) == 4)
				{
					uint? num3 = pe.Off2Rva(num2 - 264);
					if (num3.HasValue)
					{
						r.RaceTable = num3.Value;
						return;
					}
				}
			}
		}
	}

	private static void PickCave(PeImage pe, AnchorResult r)
	{
		int num = 0;
		int num2 = -1;
		(string, uint, uint, uint, uint) tuple = pe.Sections.First<(string, uint, uint, uint, uint)>(((string Name, uint Va, uint VSize, uint Raw, uint RSize) s) => s.Name == ".text");
		int num3 = (int)tuple.Item4;
		int num4 = (int)(tuple.Item4 + tuple.Item5);
		while (num3 < num4 - 1)
		{
			if (pe.Data[num3] == 0)
			{
				int num5;
				for (num5 = num3; num5 < num4 && pe.Data[num5] == 0; num5++)
				{
				}
				if (num5 - num3 > num)
				{
					num = num5 - num3;
					num2 = num3;
				}
				num3 = num5;
			}
			else
			{
				num3++;
			}
		}
		if (num >= 4160 && num2 >= 0)
		{
			r.CaveRva = (pe.Off2Rva(num2).Value + 15) & 0xFFFFFFF0u;
			r.CaveAlloc = false;
			return;
		}
		uint num6 = 0u;
		foreach (var section in pe.Sections)
		{
			uint num7 = section.Va + ((Math.Max(section.VSize, section.RSize) + 4095) & 0xFFFFF000u);
			if (num7 > num6)
			{
				num6 = num7;
			}
		}
		r.CaveRva = (num6 + 4095) & 0xFFFFF000u;
		r.CaveAlloc = true;
	}
}
