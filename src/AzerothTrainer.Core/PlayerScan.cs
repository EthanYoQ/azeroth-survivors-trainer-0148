using System;
using System.Collections.Generic;

namespace AzerothTrainer.Core;

public static class PlayerScan
{
	public sealed class Hit
	{
		public ulong Base;

		public int Gold;

		public int Reroll;

		public float Lucky;

		public bool FirstQwordIsCodePtr;

		public int Score;

		public override string ToString()
		{
			return $"{Base:X} 金币={Gold} 重抽={Reroll} Lucky={Lucky:0.###}" + (FirstQwordIsCodePtr ? " [vtable]" : "") + $" score={Score}";
		}
	}

	public static List<(ulong MaxHpAddr, float Hp, int Gold, int Reroll)> ScanByMaxHp(ProcMem mem, int goldDelta, int rerollDelta, int? goldHint, int hpMax = 20000, int maxHits = 60)
	{
		List<(ulong, float, int, int)> list = new List<(ulong, float, int, int)>();
		byte[] array = new byte[8389120];
		int num = Math.Max(goldDelta, rerollDelta) + 8;
		foreach (ProcMem.Region item in mem.ReadableRegions())
		{
			for (ulong num2 = 0uL; num2 < item.Size; num2 += 8388608)
			{
				int num3 = (int)Math.Min(8388608uL, item.Size - num2);
				if (num3 < 256)
				{
					continue;
				}
				int num4 = (int)Math.Min((ulong)(num3 + num), item.Size - num2);
				ulong num5 = item.Base + num2;
				if (mem.ReadInto(num5, array, num4) < Math.Min(num4, 256))
				{
					continue;
				}
				int num6 = Math.Min(num3, num4 - num);
				for (int i = 0; i + 4 <= num6; i += 4)
				{
					float num7 = BitConverter.ToSingle(array, i);
					if (!float.IsFinite(num7) || num7 < 10f || num7 > (float)hpMax)
					{
						continue;
					}
					int num8 = BitConverter.ToInt32(array, i + goldDelta);
					if (num8 < 0 || num8 > 50000000 || (goldHint.HasValue && num8 != goldHint.Value))
					{
						continue;
					}
					int num9 = BitConverter.ToInt32(array, i + rerollDelta);
					if (num9 >= 0 && num9 <= 99)
					{
						list.Add((num5 + (ulong)i, num7, num8, num9));
						if (list.Count >= maxHits)
						{
							return list;
						}
					}
				}
			}
		}
		return list;
	}

	public static List<(ulong GoldAddr, int Gold, int Other, ulong RegionBase)> ScanPair(ProcMem mem, int delta, int v1, int v2, int maxHits = 100)
	{
		List<(ulong, int, int, ulong)> list = new List<(ulong, int, int, ulong)>();
		byte[] array = new byte[8389120];
		foreach (ProcMem.Region item in mem.ReadableRegions())
		{
			for (ulong num = 0uL; num < item.Size; num += 8388608)
			{
				int num2 = (int)Math.Min(8388608uL, item.Size - num);
				if (num2 < 256)
				{
					continue;
				}
				int num3 = (int)Math.Min((ulong)(num2 + delta + 8), item.Size - num);
				ulong num4 = item.Base + num;
				if (mem.ReadInto(num4, array, num3) < Math.Min(num3, 256))
				{
					continue;
				}
				int num5 = Math.Min(num2, num3 - delta - 4);
				for (int i = 0; i + 4 <= num5; i += 4)
				{
					if (BitConverter.ToInt32(array, i) == v1 && BitConverter.ToInt32(array, i + delta) == v2)
					{
						list.Add((num4 + (ulong)i, v1, v2, item.Base));
						if (list.Count >= maxHits)
						{
							return list;
						}
					}
				}
			}
		}
		return list;
	}

	public static List<Hit> Scan(ProcMem mem, ulong moduleBase, uint moduleSize, int goldDisp, int rerollDisp, int luckyDisp, int? goldHint, int maxHits = 200)
	{
		List<Hit> list = new List<Hit>();
		HashSet<ulong> hashSet = new HashSet<ulong>();
		byte[] array = new byte[8388616];
		foreach (ProcMem.Region item in mem.ReadableRegions())
		{
			for (ulong num = 0uL; num < item.Size; num += 8388608)
			{
				int num2 = (int)Math.Min(8388608uL, item.Size - num);
				if (num2 < 256)
				{
					continue;
				}
				ulong num3 = item.Base + num;
				int num4;
				try
				{
					num4 = mem.ReadInto(num3, array, num2);
				}
				catch
				{
					continue;
				}
				if (num4 < 256)
				{
					continue;
				}
				for (int i = 0; i + 4 <= num4; i += 4)
				{
					int num5 = BitConverter.ToInt32(array, i);
					if (num5 < 0 || num5 > 50000000 || (goldHint.HasValue && num5 != goldHint.Value))
					{
						continue;
					}
					ulong num6 = num3 + (ulong)i;
					if (num6 < (ulong)goldDisp)
					{
						continue;
					}
					ulong num7 = num6 - (ulong)goldDisp;
					if (!hashSet.Add(num7))
					{
						continue;
					}
					Hit hit = TryValidate(mem, num7, goldDisp, rerollDisp, luckyDisp, moduleBase, moduleSize);
					if (hit != null && (!goldHint.HasValue || hit.Gold == goldHint.Value))
					{
						list.Add(hit);
						if (list.Count >= maxHits)
						{
							return list;
						}
					}
				}
			}
		}
		return list;
	}

	private static Hit? TryValidate(ProcMem mem, ulong a, int goldDisp, int rerollDisp, int luckyDisp, ulong moduleBase, uint moduleSize)
	{
		int n = Math.Max(Math.Max(goldDisp, rerollDisp), luckyDisp) + 16;
		byte[] value;
		try
		{
			value = mem.Read(a, n);
		}
		catch
		{
			return null;
		}
		int num = BitConverter.ToInt32(value, goldDisp);
		int num2 = BitConverter.ToInt32(value, rerollDisp);
		float num3 = BitConverter.ToSingle(value, luckyDisp);
		if ((num < 0 || num > 50000000) ? true : false)
		{
			return null;
		}
		if ((num2 < 0 || num2 > 999) ? true : false)
		{
			return null;
		}
		bool flag = !float.IsFinite(num3);
		if (!flag)
		{
			bool flag2 = ((num3 < -1f || num3 > 100f) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			return null;
		}
		int num4 = 0;
		ulong num5 = BitConverter.ToUInt64(value, 0);
		bool flag3 = moduleSize != 0 && num5 >= moduleBase && num5 < moduleBase + moduleSize;
		if (flag3)
		{
			num4 += 10;
		}
		if (num2 > 0 && num2 < 100)
		{
			num4 += 3;
		}
		if (num3 > 0f && num3 < 2f)
		{
			num4 += 2;
		}
		if (num4 < 3)
		{
			return null;
		}
		return new Hit
		{
			Base = a,
			Gold = num,
			Reroll = num2,
			Lucky = num3,
			FirstQwordIsCodePtr = flag3,
			Score = num4
		};
	}
}
