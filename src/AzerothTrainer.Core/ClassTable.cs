using System;
using System.Collections.Generic;
using System.Text;

namespace AzerothTrainer.Core;

public static class ClassTable
{
	public sealed record Entry(int Id, string Token);

	private const int Stride = 144;

	private const int TokenOff = 16;

	private const int IdOff = 140;

	private const int MinCount = 8;

	public static List<Entry> Read(PeImage pe, out uint tableRva)
	{
		tableRva = 0u;
		List<Entry> list = new List<Entry>();
		foreach (var section in pe.Sections)
		{
			var (text, _, _, _, _) = section;
			if ((!(text == ".rdata") && !(text == ".data")) || 1 == 0)
			{
				continue;
			}
			uint num = section.Raw + section.RSize;
			for (uint num2 = section.Raw; num2 + 1152 < num; num2++)
			{
				List<Entry> list2 = WalkRun(pe, num2);
				if (list2.Count > list.Count)
				{
					list = list2;
					tableRva = pe.Off2Rva((int)num2).GetValueOrDefault();
				}
				if (list.Count >= 12)
				{
					goto end_IL_00b6;
				}
			}
			continue;
			end_IL_00b6:
			break;
		}
		return list;
	}

	private static List<Entry> WalkRun(PeImage pe, uint off)
	{
		List<Entry> list = new List<Entry>();
		HashSet<int> hashSet = new HashSet<int>();
		int num = 0;
		while (true)
		{
			long num2 = off + (long)num * 144L;
			if (num2 + 144 > pe.Data.Length)
			{
				break;
			}
			int num3 = (int)num2;
			string text = ReadAsciiStr(pe, num3 + 16, 3, 16);
			if (text == null)
			{
				break;
			}
			int num4 = pe.Data[num3 + 140];
			if (num4 < 1 || num4 > 40 || !hashSet.Add(num4))
			{
				break;
			}
			list.Add(new Entry(num4, text));
			num++;
		}
		if (list.Count < 8)
		{
			return new List<Entry>();
		}
		return list;
	}

	private static string? ReadAsciiStr(PeImage pe, int fieldOff, int minLen, int maxLen)
	{
		if (fieldOff + 16 > pe.Data.Length)
		{
			return null;
		}
		ulong num = BitConverter.ToUInt64(pe.Data, fieldOff);
		ulong num2 = BitConverter.ToUInt64(pe.Data, fieldOff + 8);
		if (num2 < (ulong)minLen || num2 > (ulong)maxLen)
		{
			return null;
		}
		if (num < pe.ImageBase)
		{
			return null;
		}
		ulong num3 = num - pe.ImageBase;
		if (num3 > int.MaxValue)
		{
			return null;
		}
		int num4 = pe.Rva2Off((uint)num3);
		if (num4 < 0 || num4 + (int)num2 > pe.Data.Length)
		{
			return null;
		}
		for (int i = 0; i < (int)num2; i++)
		{
			bool flag;
			switch (pe.Data[num4 + i])
			{
			case 95:
			case 97:
			case 98:
			case 99:
			case 100:
			case 101:
			case 102:
			case 103:
			case 104:
			case 105:
			case 106:
			case 107:
			case 108:
			case 109:
			case 110:
			case 111:
			case 112:
			case 113:
			case 114:
			case 115:
			case 116:
			case 117:
			case 118:
			case 119:
			case 120:
			case 121:
			case 122:
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (!flag)
			{
				return null;
			}
		}
		return Encoding.ASCII.GetString(pe.Data, num4, (int)num2);
	}

	public static string ZhOf(string token)
	{
		return token switch
		{
			"warrior" => "战士", 
			"paladin" => "圣骑士", 
			"hunter" => "猎人", 
			"rogue" => "盗贼", 
			"priest" => "牧师", 
			"shaman" => "萨满祭司", 
			"mage" => "法师", 
			"warlock" => "术士", 
			"druid" => "德鲁伊", 
			_ => token, 
		};
	}
}
