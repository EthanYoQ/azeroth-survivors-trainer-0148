using System;
using System.Collections.Generic;
using System.Linq;

namespace AzerothTrainer.Core;

public static class CaveGen
{
	public sealed class Plan
	{
		public uint CaveRva;

		public List<(uint Rva, byte[] Bytes, string What)> Patches = new List<(uint, byte[], string)>();

		public Dictionary<string, uint> CbRva = new Dictionary<string, uint>();

		public Anchors.AnchorResult Anchors;

		public byte[] CaveHead = Array.Empty<byte>();

		public Dictionary<string, int> StoreBlocks = new Dictionary<string, int>();

		public byte[] RealtimeBodyExpected = Array.Empty<byte>();
	}

	public const int CaveSize = 4096;

	public const int OffMain = 0;

	public const int OffMaxHp = 128;

	public const int OffTalxp = 160;

	public const int OffStore0 = 1600;

	public const int OffStoreStep = 64;

	public const int OffStoreEnd = 2816;

	public const int OffCritStore = 2816;

	public const int CritStoreSize = 64;

	public const int OffHaste = 448;

	public const int OffCb = 320;

	public const int OffMagic = 384;

	public const int OffRaceData = 768;

	public const int OffRawSpeed = 1536;

	public const int OffRawSpeedOwner = 1544;

	public const int RuntimeRevision = 9;

	public const int OffPlayerSlot = 400;

	public const int OffPlayerHook = 416;

	public const int CaveHeadLen = 380;

	public static readonly byte[] MagicBytes = new byte[4] { 65, 90, 84, 82 };

	public static readonly string[] CbNames = new string[15]
	{
		"speed", "speedcap", "luck", "armor", "xp", "echo", "pickup", "regen", "area", "dmg",
		"targets", "crit", "talxp", "maxhp", "haste"
	};

	public const int CbCount = 15;

	public static readonly float[] DropOfficial = new float[6] { 0.6f, 0.5f, 0.4f, 0.3f, 0.2f, 0.25f };

	public static readonly float[] RarityOfficial = new float[6] { 1f, 1.7f, 2.5f, 3.5f, 4.6f, 4f };

	public static readonly float[] LeechOfficial = new float[9] { 0.015f, 0.006f, 0.005f, 0.03f, 0.014f, 0f, 0f, 0.01f, 0f };

	private static byte[] RipD32(long nextRva, long targetRva)
	{
		return BitConverter.GetBytes((int)(targetRva - nextRva));
	}

	private static byte[] StackXmm(int reg, bool load)
	{
		List<byte> list = new List<byte>();
		if (reg >= 8)
		{
			list.Add(68);
		}
		list.AddRange(new byte[4]
		{
			15,
			(byte)(load ? 16u : 17u),
			(byte)(((reg & 7) << 3) | 4),
			36
		});
		return list.ToArray();
	}

	private static byte[] SseRip(byte opcode, int reg, long insnRva, long targetRva)
	{
		List<byte> list = new List<byte> { 243 };
		if (reg >= 8)
		{
			list.Add(68);
		}
		list.AddRange(new byte[3]
		{
			15,
			opcode,
			(byte)(5 | ((reg & 7) << 3))
		});
		list.AddRange(RipD32(insnRva + list.Count + 4, targetRva));
		return list.ToArray();
	}

	private static byte[] MlpStore(int reg, int disp)
	{
		List<byte> list = new List<byte>();
		if (reg >= 8)
		{
			list.Add(68);
		}
		list.AddRange(new byte[3]
		{
			15,
			19,
			(byte)(0x86 | ((reg & 7) << 3))
		});
		list.AddRange(BitConverter.GetBytes(disp));
		return list.ToArray();
	}

	private static byte[] SseStoreRsi(int reg, int disp)
	{
		List<byte> list = new List<byte> { 243 };
		if (reg >= 8)
		{
			list.Add(68);
		}
		list.AddRange(new byte[3]
		{
			15,
			17,
			(byte)(0x86 | ((reg & 7) << 3))
		});
		list.AddRange(BitConverter.GetBytes(disp));
		return list.ToArray();
	}

	private static byte[] SseSubRsi(int reg, int disp)
	{
		List<byte> list = new List<byte> { 243 };
		if (reg >= 8)
		{
			list.Add(68);
		}
		list.AddRange(new byte[3]
		{
			15,
			92,
			(byte)(0x86 | ((reg & 7) << 3))
		});
		list.AddRange(BitConverter.GetBytes(disp));
		return list.ToArray();
	}

	private static byte[] Movaps(int dst, int src)
	{
		List<byte> list = new List<byte>();
		bool flag = dst >= 8;
		bool flag2 = src >= 8;
		if (flag || flag2)
		{
			list.Add((byte)((uint)(0x40 | (flag ? 4 : 0)) | (flag2 ? 1u : 0u)));
		}
		list.AddRange(new byte[3]
		{
			15,
			40,
			(byte)(0xC0 | ((dst & 7) << 3) | (src & 7))
		});
		return list.ToArray();
	}

	public static Plan Build(Anchors.AnchorResult a, float[] cbValues)
	{
		if (cbValues.Length != 15)
		{
			throw new ArgumentException($"cbValues 必须是 {15} 项");
		}
		if (CbNames.Length != 15)
		{
			throw new InvalidOperationException($"CbNames({CbNames.Length}) 与 CbCount({15}) 不一致");
		}
		if (!a.Ok)
		{
			throw new InvalidOperationException("锚点不全, 拒绝生成补丁:\n · " + string.Join("\n · ", a.Errors));
		}
		bool flag = a.Shape != 3;
		if (!flag)
		{
			int maxHpClampReg = a.MaxHpClampReg;
			bool flag2 = ((maxHpClampReg < -1 || maxHpClampReg >= 16) ? true : false);
			flag = flag2;
		}
		bool flag3 = flag;
		if (!flag3)
		{
			int maxHpClampReg = a.MaxHpAddReg;
			bool flag2 = ((maxHpClampReg < 0 || maxHpClampReg >= 16) ? true : false);
			flag3 = flag2;
		}
		bool flag4 = flag3;
		if (!flag4)
		{
			int maxHpClampReg = a.MaxHpReg;
			bool flag2 = ((maxHpClampReg < 0 || maxHpClampReg >= 16) ? true : false);
			flag4 = flag2;
		}
		bool flag5 = flag4;
		if (!flag5)
		{
			int maxHpClampReg = a.SpeedReg;
			bool flag2 = ((maxHpClampReg < 0 || maxHpClampReg >= 16) ? true : false);
			flag5 = flag2;
		}
		if (flag5)
		{
			throw new InvalidOperationException("实时钩形态或寄存器证据无效，拒绝生成补丁");
		}
		long cave = a.CaveRva;
		long[] array = new long[15];
		for (int i = 0; i < 15; i++)
		{
			array[i] = cave + 320 + 4 * i;
		}
		byte[] buf = new byte[4096];
		int P = 0;
		int speedReg = a.SpeedReg;
		E(new byte[1][] { SseRip(17, speedReg, cave + P, cave + 1536) });
		E(new byte[1][] { new byte[3] { 72, 137, 53 }.Concat(RipD32(cave + P + 7, cave + 1544)).ToArray() });
		E(new byte[1][] { SseRip(88, speedReg, cave + P, array[0]) });
		E(new byte[1][] { SseRip(93, speedReg, cave + P, array[1]) });
		E(new byte[1][] { new byte[1] { 233 }.Concat(RipD32(cave + P + 5, (uint)((int)a.MainHook + a.MainHookLen))).ToArray() });
		if (P > 128)
		{
			throw new Exception($"主块超出预留空间: {P} 字节");
		}
		P = 128;
		int maxHpAddReg = a.MaxHpAddReg;
		E(new byte[1][] { SseRip(88, maxHpAddReg, cave + P, array[13]) });
		if (a.MaxHpClampReg >= 0)
		{
			E(new byte[1][] { Movaps(a.MaxHpClampReg, maxHpAddReg) });
		}
		E(new byte[1][] { Movaps(a.MaxHpReg, maxHpAddReg) });
		E(new byte[1][] { SseSubRsi(a.MaxHpReg, a.MaxHpDisp) });
		E(new byte[1][] { new byte[1] { 233 }.Concat(RipD32(cave + P + 5, a.MaxHpHook + a.MaxHpHookLen)).ToArray() });
		if (P > 160)
		{
			throw new InvalidOperationException("生命块超过预留范围，拒绝生成补丁");
		}
		P = 160;
		E(new byte[1][] { SseRip(89, 0, cave + P, array[12]) });
		E(new byte[1][] { new byte[1] { 232 }.Concat(RipD32(cave + P + 5, a.TalxpCall)).ToArray() });
		E(new byte[1][] { new byte[1] { 233 }.Concat(RipD32(cave + P + 5, (long)a.TalxpHook + 5L)).ToArray() });
		List<string> list = new List<string>();
		string[] array2 = new string[3] { "pickup", "xp", "echo" };
		foreach (string text in array2)
		{
			if (a.Fields.TryGetValue(text, out Anchors.FieldStore value) && value.Reg >= 0)
			{
				list.Add(text);
			}
		}
		foreach (KeyValuePair<string, Anchors.FieldStore> item in a.Fields.OrderBy<KeyValuePair<string, Anchors.FieldStore>, int>((KeyValuePair<string, Anchors.FieldStore> k) => k.Value.CbIdx))
		{
			string key = item.Key;
			flag5 = ((key == "speed" || key == "maxhp") ? true : false);
			if (!flag5 && item.Value.FromSlot && item.Value.Reg >= 0 && !list.Contains(item.Key))
			{
				list.Add(item.Key);
			}
		}
		if (a.Fields.TryGetValue("targets", out Anchors.FieldStore value2) && value2.Reg < 0)
		{
			list.Add("targets");
		}
		Plan plan = new Plan
		{
			CaveRva = a.CaveRva,
			Anchors = a
		};
		for (int num = 0; num < list.Count; num++)
		{
			Anchors.FieldStore fieldStore = a.Fields[list[num]];
			int num2 = 1600 + num * 64;
			if (num2 + 64 > 2816)
			{
				throw new Exception($"store 钩块太多, 超出预留区 ({list.Count} 个)");
			}
			P = num2;
			if (fieldStore.Reg < 0)
			{
				E(new byte[1][] { new byte[2] { 80, 156 } });
				E(new byte[1][] { new byte[2] { 3, 5 }.Concat(RipD32(cave + P + 6, array[fieldStore.CbIdx])).ToArray() });
				E(new byte[1][] { new byte[2] { 137, 134 }.Concat(BitConverter.GetBytes(fieldStore.Disp)).ToArray() });
				E(new byte[1][] { new byte[2] { 157, 88 } });
			}
			else
			{
				E(new byte[1][] { new byte[5] { 72, 141, 100, 36, 240 } });
				E(new byte[1][] { StackXmm(fieldStore.Reg, load: false) });
				E(new byte[1][] { SseRip(88, fieldStore.Reg, cave + P, array[fieldStore.CbIdx]) });
				E(new byte[1][] { SseStoreRsi(fieldStore.Reg, fieldStore.Disp) });
				E(new byte[1][] { StackXmm(fieldStore.Reg, load: true) });
				E(new byte[1][] { new byte[5] { 72, 141, 100, 36, 16 } });
			}
			E(new byte[1][] { new byte[1] { 233 }.Concat(RipD32(cave + P + 5, fieldStore.Site + fieldStore.Len)).ToArray() });
			if (P > num2 + 64)
			{
				throw new Exception("store 钩块溢出");
			}
			plan.StoreBlocks[list[num]] = num2;
		}
		if (a.MaxHpHook != 0)
		{
			P = 416;
			int num3 = P;
			E(new byte[1][] { new byte[3] { 72, 137, 53 }.Concat(BitConverter.GetBytes(400 - num3 - 7)).ToArray() });
			E(new byte[1][] { new byte[1] { 233 }.Concat(RipD32(cave + P + 5, cave + 128)).ToArray() });
			a.PlayerSlotOff = 400;
		}
		if (a.HasteStore != 0 && a.HasteReg >= 0 && a.HasteStoreLen > 0)
		{
			P = 448;
			E(new byte[1][] { new byte[5] { 72, 141, 100, 36, 240 } });
			E(new byte[1][] { StackXmm(a.HasteReg, load: false) });
			E(new byte[1][] { SseRip(89, a.HasteReg, cave + P, array[14]) });
			E(new byte[1][] { SseStoreRsi(a.HasteReg, a.HasteDisp) });
			E(new byte[1][] { StackXmm(a.HasteReg, load: true) });
			E(new byte[1][] { new byte[5] { 72, 141, 100, 36, 16 } });
			E(new byte[1][] { new byte[1] { 233 }.Concat(RipD32(cave + P + 5, a.HasteStore + a.HasteStoreLen)).ToArray() });
			if (P > 768)
			{
				throw new Exception($"急速块超出预留空间: {P - 448} 字节");
			}
		}
		P = 320;
		foreach (float value3 in cbValues)
		{
			E(new byte[1][] { BitConverter.GetBytes(value3) });
		}
		P = 384;
		E(new byte[1][] { MagicBytes });
		E(new byte[1][] { BitConverter.GetBytes(9) });
		plan.Patches.Add((a.CaveRva, buf, "代码洞(主块+生命块+经验块+store钩+控制块)"));
		plan.Patches.Add((a.MaxHpHook, Hook(a.MaxHpHook, (a.PlayerSlotOff != 0) ? 416 : 128, a.MaxHpHookLen), "生命钩"));
		plan.Patches.Add((a.MainHook, Hook(a.MainHook, 0, a.MainHookLen), "主钩"));
		plan.Patches.Add((a.TalxpHook, Hook(a.TalxpHook, 160, 5), "经验钩"));
		foreach (string item2 in list)
		{
			Anchors.FieldStore fieldStore2 = a.Fields[item2];
			plan.Patches.Add((fieldStore2.Site, Hook(fieldStore2.Site, plan.StoreBlocks[item2], fieldStore2.Len), "store钩(" + item2 + ")"));
		}
		if (a.HasteStore != 0 && a.HasteReg >= 0 && a.HasteStoreLen > 0)
		{
			plan.Patches.Add((a.HasteStore, Hook(a.HasteStore, 448, a.HasteStoreLen), "急速钩"));
		}
		if (a.CritMode == "additive" && a.CritStore != 0)
		{
			P = 2816;
			E(new byte[1][] { new byte[5] { 72, 141, 100, 36, 240 } });
			E(new byte[1][] { StackXmm(a.CritStoreReg, load: false) });
			E(new byte[1][] { SseRip(88, a.CritStoreReg, cave + P, array[11]) });
			E(new byte[1][] { MlpStore(a.CritStoreReg, a.CritDisp) });
			E(new byte[1][] { StackXmm(a.CritStoreReg, load: true) });
			E(new byte[1][] { new byte[5] { 72, 141, 100, 36, 16 } });
			E(new byte[1][] { new byte[1] { 233 }.Concat(RipD32(cave + P + 5, a.CritStore + a.CritStoreLen)).ToArray() });
			if (P > 2880)
			{
				throw new InvalidOperationException("暴击钩超出预留区");
			}
			plan.Patches.Add((a.CritStore, Hook(a.CritStore, 2816, a.CritStoreLen), "暴击钩(加值模式)"));
		}
		else
		{
			foreach (var (num4, num5) in a.CritLoads)
			{
				plan.Patches.Add(((uint)((int)num4 + num5 - 4), RipD32(num4 + num5, array[11]), "暴击基础值重定向"));
			}
		}
		for (int num6 = 0; num6 < 15; num6++)
		{
			plan.CbRva[CbNames[num6]] = (uint)array[num6];
		}
		plan.CaveHead = buf[..380];
		if (a.RealtimeBodyBytes.Length == 0 || a.RealtimeBodyBytes.Length != a.RealtimeBodyEnd - a.RealtimeBodyStart)
		{
			throw new InvalidOperationException("实时计算函数证据缺失，拒绝生成补丁");
		}
		plan.RealtimeBodyExpected = a.RealtimeBodyBytes.ToArray();
		foreach (var item3 in plan.Patches.Where<(uint, byte[], string)>(((uint Rva, byte[] Bytes, string What) p) => p.Rva >= a.RealtimeBodyStart && p.Rva < a.RealtimeBodyEnd))
		{
			if ((ulong)((long)item3.Item1 + (long)(uint)item3.Item2.Length) > (ulong)a.RealtimeBodyEnd)
			{
				throw new InvalidOperationException("实时补丁跨越函数边界");
			}
			item3.Item2.CopyTo(plan.RealtimeBodyExpected, checked((int)(item3.Item1 - a.RealtimeBodyStart)));
		}
		return plan;
		void E(params byte[][] chunks)
		{
			foreach (byte[] array3 in chunks)
			{
				Array.Copy(array3, 0, buf, P, array3.Length);
				P += array3.Length;
			}
		}
		byte[] Hook(long site, int blockOff, int total)
		{
			byte[] array3 = new byte[total];
			array3[0] = 233;
			Array.Copy(BitConverter.GetBytes((int)(cave + blockOff - (site + 5))), 0, array3, 1, 4);
			for (int j = 5; j < total; j++)
			{
				array3[j] = 204;
			}
			return array3;
		}
	}
}
