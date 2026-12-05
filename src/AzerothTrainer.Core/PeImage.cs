using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace AzerothTrainer.Core;

public sealed class PeImage
{
	public readonly byte[] Data;

	public readonly long Size;

	public readonly ulong ImageBase;

	public readonly List<(string Name, uint Va, uint VSize, uint Raw, uint RSize)> Sections = new List<(string, uint, uint, uint, uint)>();

	public string Sha256 { get; private set; } = "";

	public PeImage(string path)
	{
		Data = File.ReadAllBytes(path);
		Size = Data.Length;
		if (Data[0] != 77 || Data[1] != 90)
		{
			throw new InvalidDataException("不是 PE 文件");
		}
		int num = (int)ReadU32(60);
		if (Data[num] != 80 || Data[num + 1] != 69)
		{
			throw new InvalidDataException("PE 签名不对");
		}
		ushort num2 = ReadU16(num + 6);
		ushort num3 = ReadU16(num + 20);
		int num4 = num + 24;
		ImageBase = ReadU64(num4 + 24);
		int num5 = num4 + num3;
		for (int i = 0; i < num2; i++)
		{
			int num6 = num5 + i * 40;
			string item = Encoding.ASCII.GetString(Data, num6, 8).TrimEnd('\0');
			uint item2 = ReadU32(num6 + 8);
			uint item3 = ReadU32(num6 + 12);
			uint item4 = ReadU32(num6 + 16);
			uint item5 = ReadU32(num6 + 20);
			Sections.Add((item, item3, item2, item5, item4));
		}
		using SHA256 sHA = SHA256.Create();
		Sha256 = Convert.ToHexString(sHA.ComputeHash(Data));
	}

	public int Rva2Off(uint rva)
	{
		foreach (var section in Sections)
		{
			uint num = Math.Max(section.VSize, section.RSize);
			if (section.Va <= rva && rva < section.Va + num)
			{
				uint num2 = rva - section.Va;
				if (num2 >= section.RSize)
				{
					return -1;
				}
				return (int)(section.Raw + num2);
			}
		}
		return -1;
	}

	public uint? Off2Rva(int off)
	{
		foreach (var section in Sections)
		{
			if (section.Raw <= off && off < section.Raw + section.RSize)
			{
				return section.Va + (uint)(int)(off - section.Raw);
			}
		}
		return null;
	}

	public string SecOf(uint rva)
	{
		foreach (var section in Sections)
		{
			uint num = Math.Max(section.VSize, section.RSize);
			if (section.Va <= rva && rva < section.Va + num)
			{
				return section.Name;
			}
		}
		return "";
	}

	public byte[] Rd(uint rva, int n)
	{
		int num = Rva2Off(rva);
		if (num < 0)
		{
			return Array.Empty<byte>();
		}
		byte[] array = new byte[n];
		Array.Copy(Data, num, array, 0, Math.Min(n, Data.Length - num));
		return array;
	}

	public float? F32(uint rva)
	{
		int num = Rva2Off(rva);
		if (num >= 0)
		{
			return BitConverter.ToSingle(Data, num);
		}
		return null;
	}

	public int I32(uint rva)
	{
		int num = Rva2Off(rva);
		if (num >= 0)
		{
			return BitConverter.ToInt32(Data, num);
		}
		return 0;
	}

	public ulong U64(uint rva)
	{
		int num = Rva2Off(rva);
		if (num >= 0)
		{
			return BitConverter.ToUInt64(Data, num);
		}
		return 0uL;
	}

	public List<uint> FindBytes(byte[] pat, int limit = int.MaxValue)
	{
		List<uint> list = new List<uint>();
		int num = Data.Length - pat.Length;
		byte b = pat[0];
		for (int i = 0; i <= num; i++)
		{
			if (list.Count >= limit)
			{
				break;
			}
			if (Data[i] != b)
			{
				continue;
			}
			bool flag = true;
			for (int j = 1; j < pat.Length; j++)
			{
				if (Data[i + j] != pat[j])
				{
					flag = false;
					break;
				}
			}
			if (flag)
			{
				uint? num2 = Off2Rva(i);
				if (num2.HasValue)
				{
					list.Add(num2.Value);
				}
			}
		}
		return list;
	}

	public List<uint> FindMasked(int[] pattern, uint loRva = 0u, uint hiRva = uint.MaxValue)
	{
		List<uint> list = new List<uint>();
		int num = Rva2Off(loRva);
		if (num < 0)
		{
			num = 0;
		}
		int num2 = ((hiRva == uint.MaxValue) ? Data.Length : Rva2Off(hiRva));
		if (num2 < 0)
		{
			num2 = Data.Length;
		}
		int num3 = num2 - pattern.Length;
		for (int i = num; i <= num3; i++)
		{
			bool flag = true;
			for (int j = 0; j < pattern.Length; j++)
			{
				if (pattern[j] >= 0 && Data[i + j] != (byte)pattern[j])
				{
					flag = false;
					break;
				}
			}
			if (flag)
			{
				uint? num4 = Off2Rva(i);
				if (num4.HasValue && num4.Value >= loRva && num4.Value < hiRva)
				{
					list.Add(num4.Value);
				}
			}
		}
		return list;
	}

	private ushort ReadU16(int off)
	{
		return BitConverter.ToUInt16(Data, off);
	}

	private uint ReadU32(int off)
	{
		return BitConverter.ToUInt32(Data, off);
	}

	private ulong ReadU64(int off)
	{
		return BitConverter.ToUInt64(Data, off);
	}
}
