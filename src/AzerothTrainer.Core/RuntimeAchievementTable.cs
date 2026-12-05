using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace AzerothTrainer.Core;

internal static class RuntimeAchievementTable
{
	internal delegate int ReadMemory(ulong address, byte[] destination, int length);

	private static readonly UTF8Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

	private static readonly string[] Categories = new string[7] { "区域", "职业", "收藏", "壮举", "累计", "合作", "英雄" };

	private static ulong Word(byte[] bytes, int at)
	{
		return BitConverter.ToUInt64(bytes, at);
	}

	private static bool Pointer(ulong ptr)
	{
		if (ptr >= 65536)
		{
			return ptr < 140737488355328L;
		}
		return false;
	}

	private static bool TextHeader(byte[] row, int at, int limit)
	{
		ulong num = Word(row, at);
		ulong num2 = Word(row, at + 16);
		if (num2 != 0 && num2 <= (ulong)limit && num2 <= num && num <= 65536)
		{
			return Pointer(Word(row, at + 8));
		}
		return false;
	}

	private static bool HasStrings(byte[] row, int at)
	{
		if (TextHeader(row, at, 80) && TextHeader(row, at + 24, 512))
		{
			return TextHeader(row, at + 48, 4096);
		}
		return false;
	}

	private static string? Text(byte[] row, int at, ReadMemory read)
	{
		int num = (int)Word(row, at + 16);
		byte[] array = new byte[num];
		if (read(Word(row, at + 8), array, num) != num)
		{
			return null;
		}
		try
		{
			string text = Utf8.GetString(array);
			return (text.Any((char c) => c == '\0') || string.IsNullOrWhiteSpace(text)) ? null : text;
		}
		catch (DecoderFallbackException)
		{
			return null;
		}
	}

	internal static bool ValidId(string? id)
	{
		if (id != null)
		{
			int length = id.Length;
			if (length > 0 && length <= 80)
			{
				return id.All(delegate(char c)
				{
					bool flag = char.IsAsciiLetterOrDigit(c);
					if (!flag)
					{
						bool flag2;
						switch (c)
						{
						case '-':
						case '.':
						case ':':
						case '_':
							flag2 = true;
							break;
						default:
							flag2 = false;
							break;
						}
						flag = flag2;
					}
					return flag;
				});
			}
		}
		return false;
	}

	internal static AchievementEntry[] Read(byte[] data, ulong dataAddress, ulong literals, uint literalSize, ReadMemory read)
	{
		AchievementEntry[] array = null;
		for (int i = 0; i + 24 <= data.Length; i += 8)
		{
			ulong num = Word(data, i);
			ulong num2 = Word(data, i + 8);
			ulong num3 = Word(data, i + 16);
			bool flag = ((num3 < 3 || num3 > 4096) ? true : false);
			if (flag || num < num3 || num > 8192 || !Pointer(num2) || num2 % 8 != 0L)
			{
				continue;
			}
			byte[] array2 = new byte[384];
			if (read(num2, array2, array2.Length) != array2.Length || !HasStrings(array2, 0))
			{
				continue;
			}
			for (int j = 96; j + 72 <= array2.Length; j += 8)
			{
				if (!HasStrings(array2, j))
				{
					continue;
				}
				byte[] array3 = new byte[checked((int)num3 * j)];
				if (read(num2, array3, array3.Length) != array3.Length)
				{
					continue;
				}
				AchievementEntry[] array4 = Parse(array3, j, literals, literalSize, read);
				if (array4 != null)
				{
					byte[] array5 = new byte[24];
					byte[] array6 = new byte[array3.Length];
					if (read(dataAddress + (uint)i, array5, 24) != 24 || !((ReadOnlySpan<byte>)array5.AsSpan()).SequenceEqual((ReadOnlySpan<byte>)data.AsSpan(i, 24)) || read(num2, array6, array6.Length) != array6.Length || !((ReadOnlySpan<byte>)array6.AsSpan()).SequenceEqual((ReadOnlySpan<byte>)array3))
					{
						throw new InvalidDataException("游戏正在刷新成就目录");
					}
					if (array != null && !((ReadOnlySpan<AchievementEntry>)array).SequenceEqual((ReadOnlySpan<AchievementEntry>)array4))
					{
						throw new InvalidDataException("多个成就目录内容冲突");
					}
					array = array4;
				}
			}
		}
		return array ?? throw new InvalidDataException("未识别到完整目录，请进入游戏主菜单或成就页");
	}

	private static AchievementEntry[]? Parse(byte[] rows, int stride, ulong literals, uint literalSize, ReadMemory read)
	{
		List<AchievementEntry> list = new List<AchievementEntry>();
		HashSet<string> hashSet = new HashSet<string>(StringComparer.Ordinal);
		for (int i = 0; i < rows.Length; i += stride)
		{
			int num = i + stride - 24;
			ulong num2 = Word(rows, num);
			ulong num3 = Word(rows, num + 8);
			uint num4 = BitConverter.ToUInt32(rows, num + 16);
			bool flag = !HasStrings(rows, i) || num2 < literals || num2 - literals >= literalSize;
			if (!flag)
			{
				bool flag2 = ((num3 < 1 || num3 > 256) ? true : false);
				flag = flag2;
			}
			if (flag || num3 > literalSize - (num2 - literals) || num4 > 10000)
			{
				return null;
			}
			byte[] array = new byte[(uint)num3];
			if (read(num2, array, array.Length) != array.Length || !array.All(delegate(byte b2)
			{
				bool flag3 = char.IsAsciiLetterOrDigit((char)b2);
				if (!flag3)
				{
					bool flag4 = ((b2 == 45 || b2 == 95) ? true : false);
					flag3 = flag4;
				}
				return flag3;
			}))
			{
				return null;
			}
			string text = Text(rows, i, read);
			string text2 = Text(rows, i + 24, read);
			string text3 = Text(rows, i + 48, read);
			if (!ValidId(text) || !hashSet.Add(text) || text2 == null || text3 == null)
			{
				return null;
			}
			byte b = rows[num + 20];
			list.Add(new AchievementEntry(text, text2, (b < Categories.Length) ? Categories[b] : $"游戏分类 {b}", text3));
		}
		return list.ToArray();
	}
}
