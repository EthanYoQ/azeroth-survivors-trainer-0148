using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace AzerothTrainer.Core;

public sealed class MemScanner : IDisposable
{
	private struct MEMORY_BASIC_INFORMATION
	{
		public nint BaseAddress;

		public nint AllocationBase;

		public uint AllocationProtect;

		public nint RegionSize;

		public uint State;

		public uint Protect;

		public uint Type;
	}

	public sealed class ScanState
	{
		public int Pid;

		public string Type = "u32";

		public List<string> Addrs = new List<string>();
	}

	private nint _h;

	public readonly int Pid;

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern int VirtualQueryEx(nint h, nint addr, ref MEMORY_BASIC_INFORMATION info, int len);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool ReadProcessMemory(nint h, nint addr, byte[] buf, nint n, out nint got);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint OpenProcess(uint access, bool inherit, int pid);

	[DllImport("kernel32.dll")]
	private static extern bool CloseHandle(nint h);

	private MemScanner(nint h, int pid)
	{
		_h = h;
		Pid = pid;
	}

	public static MemScanner Open(int pid)
	{
		nint num = OpenProcess(2035711u, inherit: false, pid);
		if (num == IntPtr.Zero)
		{
			throw new Exception("OpenProcess 失败");
		}
		return new MemScanner(num, pid);
	}

	public List<(ulong addr, long size)> Regions(bool privateOnly = true, bool rwOnly = true)
	{
		List<(ulong, long)> list = new List<(ulong, long)>();
		ulong num = 65536uL;
		MEMORY_BASIC_INFORMATION info = default(MEMORY_BASIC_INFORMATION);
		while (VirtualQueryEx(_h, (nint)num, ref info, Marshal.SizeOf<MEMORY_BASIC_INFORMATION>()) != 0)
		{
			ulong num2 = (ulong)((IntPtr)info.BaseAddress).ToInt64();
			long num3 = ((IntPtr)info.RegionSize).ToInt64();
			bool flag = info.State == 4096;
			bool flag2;
			switch (info.Protect & 0xFF)
			{
			case 2u:
			case 4u:
			case 8u:
			case 32u:
			case 64u:
			case 128u:
				flag2 = true;
				break;
			default:
				flag2 = false;
				break;
			}
			bool flag3 = flag2 && (info.Protect & 0x100) == 0;
			bool flag4 = true;
			if (flag && flag3 && flag4 && num3 <= 268435456 && num2 > 65536)
			{
				list.Add((num2, num3));
			}
			num = num2 + (ulong)num3;
			if (num < (ulong)((IntPtr)info.BaseAddress).ToInt64())
			{
				break;
			}
		}
		return list;
	}

	public byte[] Read(ulong addr, int n)
	{
		byte[] array = new byte[n];
		if (!ReadProcessMemory(_h, (nint)addr, array, n, out var got) || got != n)
		{
			throw new Exception($"读 {addr:X} 失败");
		}
		return array;
	}

	private static bool Match(ReadOnlySpan<byte> b, string type, long val, double fval)
	{
		return type switch
		{
			"u32" => BitConverter.ToUInt32(b) == val, 
			"i32" => BitConverter.ToInt32(b) == val, 
			"u64" => BitConverter.ToUInt64(b) == (ulong)val, 
			"f32" => Math.Abs(BitConverter.ToSingle(b) - (float)fval) < 0.001f, 
			_ => false, 
		};
	}

	private static int TypeSize(string t)
	{
		if (!(t == "u64"))
		{
			return 4;
		}
		return 8;
	}

	public List<ulong> ScanAll(string type, long val, double fval, int cap = 200000, bool privateOnly = true)
	{
		List<ulong> list = new List<ulong>();
		int num = TypeSize(type);
		foreach (var (num2, num3) in Regions(privateOnly))
		{
			if (list.Count >= cap)
			{
				break;
			}
			byte[] array;
			try
			{
				array = Read(num2, (int)num3);
			}
			catch
			{
				continue;
			}
			for (int i = 0; i + num <= array.Length; i += 4)
			{
				if (list.Count >= cap)
				{
					break;
				}
				if (Match(array.AsSpan(i, num), type, val, fval))
				{
					list.Add(num2 + (ulong)i);
				}
			}
		}
		return list;
	}

	public List<ulong> Refine(List<ulong> addrs, string type, string mode, long val, double fval)
	{
		List<ulong> list = new List<ulong>();
		int num = TypeSize(type);
		foreach (IGrouping<ulong, ulong> item in from a in addrs
			group a by a & 0xFFFFFFFFFFFF0000uL)
		{
			byte[] array;
			try
			{
				array = Read(item.Key, 65536 + num);
			}
			catch
			{
				foreach (ulong item2 in item)
				{
					try
					{
						if (Match(Read(item2, num), type, val, fval) && mode == "eq")
						{
							list.Add(item2);
						}
					}
					catch
					{
					}
				}
				continue;
			}
			foreach (ulong item3 in item)
			{
				long num2 = (long)(item3 - item.Key);
				if (num2 + num <= array.Length)
				{
					Span<byte> span = array.AsSpan((int)num2, num);
					if ((mode == "eq") ? Match(span, type, val, fval) : (!(mode == "ne") || !Match(span, type, val, fval)))
					{
						list.Add(item3);
					}
				}
			}
		}
		return list;
	}

	public List<ulong> RefineDelta(List<ulong> addrs, string type, bool requireChanged)
	{
		int ts = TypeSize(type);
		List<ulong> list = new List<ulong>();
		List<IGrouping<ulong, ulong>> list2 = (from a in addrs
			group a by a & 0xFFFFFFFFFFFF0000uL).ToList();
		byte[][] array = new byte[list2.Count][];
		for (int num = 0; num < list2.Count; num++)
		{
			try
			{
				array[num] = Read(list2[num].Key, 65536 + ts);
			}
			catch
			{
				array[num] = Array.Empty<byte>();
			}
		}
		Thread.Sleep(300);
		byte[][] array2 = new byte[list2.Count][];
		for (int num2 = 0; num2 < list2.Count; num2++)
		{
			try
			{
				array2[num2] = Read(list2[num2].Key, 65536 + ts);
			}
			catch
			{
				array2[num2] = Array.Empty<byte>();
			}
		}
		for (int num3 = 0; num3 < list2.Count; num3++)
		{
			if (array[num3].Length == 0 || array2[num3].Length == 0)
			{
				continue;
			}
			foreach (ulong item in list2[num3])
			{
				int num4 = (int)(item - list2[num3].Key);
				if (num4 + ts <= array[num3].Length && num4 + ts <= array2[num3].Length && !((ReadOnlySpan<byte>)array[num3].AsSpan(num4, ts)).SequenceEqual((ReadOnlySpan<byte>)array2[num3].AsSpan(num4, ts)) == requireChanged)
				{
					list.Add(item);
				}
			}
		}
		return list;
	}

	public long ReadVal(ulong addr, string type)
	{
		byte[] array = Read(addr, TypeSize(type));
		return type switch
		{
			"u32" => BitConverter.ToUInt32(array), 
			"i32" => BitConverter.ToInt32(array), 
			"u64" => (long)BitConverter.ToUInt64(array), 
			_ => 0L, 
		};
	}

	public void Dispose()
	{
		if (_h != IntPtr.Zero)
		{
			CloseHandle(_h);
			_h = IntPtr.Zero;
		}
	}

	public static int Cli(string[] args)
	{
		try
		{
			Console.OutputEncoding = Encoding.UTF8;
			string path = args[0];
			ScanState scanState = (File.Exists(path) ? (JsonSerializer.Deserialize<ScanState>(File.ReadAllText(path), new JsonSerializerOptions
			{
				IncludeFields = true
			}) ?? new ScanState()) : new ScanState());
			Process[] processesByName = Process.GetProcessesByName("AzerothSurvivors");
			if (processesByName.Length == 0)
			{
				Console.WriteLine("ERR 游戏没在运行");
				return 1;
			}
			scanState.Pid = processesByName[0].Id;
			using MemScanner memScanner = Open(scanState.Pid);
			string text = args[1];
			switch (text)
			{
			case "find":
			{
				scanState.Type = args[2];
				long num7 = long.Parse(args[3]);
				bool flag = args.Length > 4 && args[4] == "all";
				List<ulong> source4 = memScanner.ScanAll(scanState.Type, num7, num7, 200000, !flag);
				scanState.Addrs = source4.Select((ulong a) => a.ToString("X")).ToList();
				Console.WriteLine($"OK find {scanState.Type}={num7}: {scanState.Addrs.Count} 命中");
				break;
			}
			case "eq":
			{
				long num6 = long.Parse(args[2]);
				List<ulong> addrs2 = scanState.Addrs.Select((string a) => ulong.Parse(a, NumberStyles.HexNumber)).ToList();
				List<ulong> source3 = memScanner.Refine(addrs2, scanState.Type, "eq", num6, num6);
				scanState.Addrs = source3.Select((ulong a) => a.ToString("X")).ToList();
				Console.WriteLine($"OK eq {num6}: 剩 {scanState.Addrs.Count}");
				break;
			}
			case "changed":
			case "unchanged":
			{
				List<ulong> addrs = scanState.Addrs.Select((string a) => ulong.Parse(a, NumberStyles.HexNumber)).ToList();
				List<ulong> source = memScanner.RefineDelta(addrs, scanState.Type, text == "changed");
				scanState.Addrs = source.Select((ulong a) => a.ToString("X")).ToList();
				Console.WriteLine($"OK {text}: 剩 {scanState.Addrs.Count}");
				break;
			}
			case "list":
			{
				int count = ((args.Length > 2) ? int.Parse(args[2]) : 20);
				foreach (string item in scanState.Addrs.Take(count))
				{
					Console.WriteLine($"  {item} = {memScanner.ReadVal(ulong.Parse(item, NumberStyles.HexNumber), scanState.Type)}");
				}
				break;
			}
			case "read":
			{
				ulong num3 = ulong.Parse(args[2], NumberStyles.HexNumber);
				int num4 = ((args.Length > 3) ? int.Parse(args[3]) : 64);
				byte[] source2 = memScanner.Read(num3, num4);
				for (int num5 = 0; num5 < num4; num5 += 16)
				{
					IEnumerable<string> values = from x in source2.Skip(num5).Take(16)
						select x.ToString("X2");
					Console.WriteLine($"{(long)num3 + (long)num5:X}  {string.Join(' ', values)}");
				}
				break;
			}
			case "write":
			{
				ulong num = ulong.Parse(args[2], NumberStyles.HexNumber);
				long num2 = long.Parse(args[3]);
				byte[] data = scanState.Type switch
				{
					"u32" => BitConverter.GetBytes((uint)num2), 
					"i32" => BitConverter.GetBytes((int)num2), 
					"u64" => BitConverter.GetBytes(num2), 
					_ => BitConverter.GetBytes((float)num2), 
				};
				ProcMem procMem = ProcMem.Open(scanState.Pid);
				procMem.Write(num, data, keepRwx: true);
				procMem.Dispose();
				Console.WriteLine($"OK write {num:X} = {num2}");
				break;
			}
			}
			File.WriteAllText(path, JsonSerializer.Serialize(scanState, new JsonSerializerOptions
			{
				IncludeFields = true
			}));
			return 0;
		}
		catch (Exception ex)
		{
			Console.WriteLine("ERR " + ex.Message);
			return 1;
		}
	}
}
