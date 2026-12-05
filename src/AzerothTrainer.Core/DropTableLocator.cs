using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace AzerothTrainer.Core;

public static class DropTableLocator
{
	public const int ByteCount = 24;

	public static uint Locate(PeImage pe)
	{
		byte[] pat = CaveGen.DropOfficial.SelectMany(BitConverter.GetBytes).ToArray();
		List<uint> list = (from rva in pe.FindBytes(pat)
			where IsValid(pe, rva)
			select rva).ToList();
		if (list.Count == 1)
		{
			return list[0];
		}
		if (list.Count > 1)
		{
			return 0u;
		}
		List<uint> list2 = (from rva in pe.FindBytes(Encoding.ASCII.GetBytes("\ararity."))
			where rva >= 24
			select rva - 24 into rva
			where IsValid(pe, rva)
			select rva).Distinct().ToList();
		if (list2.Count != 1)
		{
			return 0u;
		}
		return list2[0];
	}

	public static bool IsValid(PeImage pe, uint rva)
	{
		if (rva == 0 || rva % 4 != 0)
		{
			return false;
		}
		if (!pe.Sections.Any<(string, uint, uint, uint, uint)>(delegate((string Name, uint Va, uint VSize, uint Raw, uint RSize) s)
		{
			string item = s.Name;
			bool flag = ((item == ".rdata" || item == ".data") ? true : false);
			return flag && rva >= s.Va && (ulong)((long)rva + 24L) <= (ulong)((long)s.Va + (long)s.RSize) && (ulong)((long)s.Raw + (long)(rva - s.Va) + 24) <= (ulong)pe.Data.Length;
		}))
		{
			return false;
		}
		int num = pe.Rva2Off(rva);
		if (num < 0 || num > pe.Data.Length - 24)
		{
			return false;
		}
		for (int num2 = 0; num2 < 6; num2++)
		{
			float num3 = BitConverter.ToSingle(pe.Data, num + num2 * 4);
			if (!float.IsNormal(num3) || num3 <= 0f || num3 > 2f)
			{
				return false;
			}
		}
		return true;
	}

	public static byte[] ReadOriginal(PeImage pe, uint rva)
	{
		if (!IsValid(pe, rva))
		{
			throw new InvalidOperationException("掉落档位表地址无效，拒绝写入。");
		}
		return pe.Rd(rva, 24);
	}
}
