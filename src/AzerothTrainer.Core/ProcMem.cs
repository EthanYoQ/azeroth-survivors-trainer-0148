using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace AzerothTrainer.Core;

public sealed class ProcMem : IDisposable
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

	public readonly record struct Region(ulong Base, ulong Size);

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct MODULEENTRY32W
	{
		public uint dwSize;

		public uint th32ModuleID;

		public uint th32ProcessID;

		public uint GlblcntUsage;

		public uint ProccntUsage;

		public nint modBaseAddr;

		public uint modBaseSize;

		public nint hModule;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
		public string szModule;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
		public string szExePath;
	}

	private struct PROCESS_BASIC_INFORMATION
	{
		public nint Reserved1;

		public nint PebBaseAddress;

		public nint Reserved2a;

		public nint Reserved2b;

		public nint UniqueProcessId;

		public nint Reserved3;
	}

	private struct STARTUPINFO
	{
		public int cb;

		public nint a;

		public nint b;

		public nint c;

		public nint d;

		public nint e;

		public nint f;

		public nint g;

		public nint h;

		public nint i;

		public nint j;

		public nint k;
	}

	private struct PROCESS_INFORMATION
	{
		public nint hProcess;

		public nint hThread;

		public int dwProcessId;

		public int dwThreadId;
	}

	private const uint MEM_COMMIT = 4096u;

	private const uint PAGE_NOACCESS = 1u;

	private const uint PAGE_GUARD = 256u;

	private const uint PROCESS_ALL = 2035711u;

	private const uint PAGE_EXECUTE_READWRITE = 64u;

	private const uint CREATE_SUSPENDED = 4u;

	private const uint MEM_COMMIT_RESERVE = 12288u;

	public nint Handle { get; private set; }

	public int Pid { get; private set; }

	public bool HasExited
	{
		get
		{
			if (Handle == IntPtr.Zero)
			{
				return true;
			}
			return WaitForSingleObject(Handle, 0u) switch
			{
				0u => true, 
				258u => false, 
				_ => throw new Win32Exception(Marshal.GetLastWin32Error()), 
			};
		}
	}

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint OpenProcess(uint access, bool inherit, int pid);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool CloseHandle(nint h);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern uint WaitForSingleObject(nint h, uint milliseconds);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool ReadProcessMemory(nint h, nint addr, byte[] buf, nint n, out nint got);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool WriteProcessMemory(nint h, nint addr, byte[] buf, nint n, out nint got);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool VirtualProtectEx(nint h, nint addr, nint size, uint newProt, out uint oldProt);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint VirtualAllocEx(nint h, nint addr, nint size, uint type, uint protect);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint VirtualQueryEx(nint h, nint addr, out MEMORY_BASIC_INFORMATION mbi, nint len);

	public List<Region> ReadableRegions()
	{
		List<Region> list = new List<Region>();
		ulong num = 0uL;
		int num2 = Marshal.SizeOf<MEMORY_BASIC_INFORMATION>();
		MEMORY_BASIC_INFORMATION mbi;
		while (num < 140737488289792L && VirtualQueryEx(Handle, (nint)num, out mbi, num2) != IntPtr.Zero)
		{
			ulong num3 = (ulong)((IntPtr)mbi.BaseAddress).ToInt64();
			ulong num4 = (ulong)((IntPtr)mbi.RegionSize).ToInt64();
			if (num4 == 0L)
			{
				break;
			}
			bool num5 = mbi.State == 4096;
			bool flag = mbi.Protect != 0 && (mbi.Protect & 1) == 0 && (mbi.Protect & 0x100) == 0;
			bool flag2 = (mbi.Protect & 4) != 0 || (mbi.Protect & 8) != 0 || (mbi.Protect & 0x40) != 0 || (mbi.Protect & 0x80) != 0;
			if (num5 && flag && flag2)
			{
				list.Add(new Region(num3, num4));
			}
			ulong num6 = num3 + num4;
			if (num6 <= num)
			{
				break;
			}
			num = num6;
		}
		return list;
	}

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint CreateToolhelp32Snapshot(uint flags, int pid);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool Module32FirstW(nint snap, ref MODULEENTRY32W me);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool Module32NextW(nint snap, ref MODULEENTRY32W me);

	[DllImport("ntdll.dll")]
	private static extern int NtQueryInformationProcess(nint h, int cls, ref PROCESS_BASIC_INFORMATION pbi, int len, out int retLen);

	[DllImport("ntdll.dll")]
	private static extern int NtSuspendProcess(nint h);

	[DllImport("ntdll.dll")]
	private static extern int NtResumeProcess(nint h);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint OpenThread(uint access, bool inherit, int threadId);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool GetThreadContext(nint thread, nint context);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool FlushInstructionCache(nint process, nint address, nuint size);

	public unsafe ulong[] SuspendedInstructionPointers()
	{
		if (Pid == Environment.ProcessId || RuntimeInformation.ProcessArchitecture != Architecture.X64)
		{
			throw new InvalidOperationException("首次附加只支持外部 x64 游戏进程");
		}
		using Process process = Process.GetProcessById(Pid);
		List<ulong> list = new List<ulong>();
		void* ptr = NativeMemory.AlignedAlloc(1232u, 16u);
		if (ptr == null)
		{
			throw new OutOfMemoryException();
		}
		try
		{
			foreach (ProcessThread thread in process.Threads)
			{
				using (thread)
				{
					nint num = OpenThread(8u, inherit: false, thread.Id);
					if (num == IntPtr.Zero)
					{
						throw new Win32Exception(Marshal.GetLastWin32Error(), "无法检查游戏线程");
					}
					try
					{
						NativeMemory.Clear(ptr, 1232u);
						Marshal.WriteInt32((nint)ptr, 48, 1048577);
						if (!GetThreadContext(num, (nint)ptr))
						{
							throw new Win32Exception(Marshal.GetLastWin32Error(), "无法读取暂停线程位置");
						}
						list.Add((ulong)Marshal.ReadInt64((nint)ptr, 248));
					}
					finally
					{
						CloseHandle(num);
					}
				}
			}
		}
		finally
		{
			NativeMemory.AlignedFree(ptr);
		}
		if (list.Count == 0)
		{
			throw new InvalidOperationException("游戏没有可验证的线程");
		}
		return list.ToArray();
	}

	public void FlushCode()
	{
		if (!FlushInstructionCache(Handle, IntPtr.Zero, 0u))
		{
			throw new Win32Exception(Marshal.GetLastWin32Error(), "刷新游戏指令缓存失败");
		}
	}

	public void WriteCode(ulong address, byte[] bytes)
	{
		if (!VirtualProtectEx(Handle, (nint)address, bytes.Length, 64u, out var oldProt))
		{
			throw new Win32Exception(Marshal.GetLastWin32Error(), "无法修改代码页保护");
		}
		Exception ex = null;
		try
		{
			if (!WriteProcessMemory(Handle, (nint)address, bytes, bytes.Length, out var got) || got != bytes.Length)
			{
				ex = new Win32Exception(Marshal.GetLastWin32Error(), "写入游戏代码失败");
			}
		}
		finally
		{
			if (!VirtualProtectEx(Handle, (nint)address, bytes.Length, oldProt, out var _))
			{
				ex = new InvalidOperationException("恢复代码页保护失败" + ((ex == null) ? "" : ("；" + ex.Message)), ex);
			}
		}
		if (ex != null)
		{
			throw ex;
		}
	}

	public void SuspendAll()
	{
		if (NtSuspendProcess(Handle) < 0)
		{
			throw new InvalidOperationException("无法暂停游戏进行一致性写入");
		}
	}

	public void ResumeAll()
	{
		if (NtResumeProcess(Handle) < 0)
		{
			throw new InvalidOperationException("无法恢复游戏线程，请退出游戏后重试");
		}
	}

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern bool CreateProcessW(string? app, string? cmd, nint sa, nint ta, bool inherit, uint flags, nint env, string? cwd, ref STARTUPINFO si, out PROCESS_INFORMATION pi);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern uint ResumeThread(nint hThread);

	private ProcMem(nint h, int pid)
	{
		Handle = h;
		Pid = pid;
	}

	internal static ProcMem OpenReadOnly(int pid)
	{
		nint num = OpenProcess(16u, inherit: false, pid);
		if (num == IntPtr.Zero)
		{
			throw new Win32Exception(Marshal.GetLastWin32Error());
		}
		return new ProcMem(num, pid);
	}

	public static ProcMem Open(int pid)
	{
		nint num = OpenProcess(2035711u, inherit: false, pid);
		if (num == IntPtr.Zero)
		{
			throw new Exception($"OpenProcess({pid}) 失败: {Marshal.GetLastWin32Error()}");
		}
		return new ProcMem(num, pid);
	}

	public static (ProcMem pm, nint hThread) LaunchSuspended(string exePath)
	{
		STARTUPINFO si = new STARTUPINFO
		{
			cb = Marshal.SizeOf<STARTUPINFO>()
		};
		if (!CreateProcessW(exePath, null, IntPtr.Zero, IntPtr.Zero, inherit: false, 4u, IntPtr.Zero, Path.GetDirectoryName(exePath), ref si, out var pi))
		{
			throw new Exception($"启动游戏失败: {Marshal.GetLastWin32Error()}");
		}
		return (pm: new ProcMem(pi.hProcess, pi.dwProcessId), hThread: pi.hThread);
	}

	public void Resume(nint hThread)
	{
		try
		{
			if (ResumeThread(hThread) == uint.MaxValue)
			{
				throw new Win32Exception(Marshal.GetLastWin32Error());
			}
		}
		finally
		{
			CloseHandle(hThread);
		}
	}

	public ulong GetImageBaseFromPeb()
	{
		PROCESS_BASIC_INFORMATION pbi = default(PROCESS_BASIC_INFORMATION);
		NtQueryInformationProcess(Handle, 0, ref pbi, Marshal.SizeOf<PROCESS_BASIC_INFORMATION>(), out var _);
		if (pbi.PebBaseAddress == IntPtr.Zero)
		{
			return 0uL;
		}
		byte[] array = new byte[8];
		if (!ReadProcessMemory(Handle, (nint)((long)pbi.PebBaseAddress + 16L), array, 8, out var _))
		{
			return 0uL;
		}
		return BitConverter.ToUInt64(array, 0);
	}

	public static ulong GetModuleBase(int pid, string module = "AzerothSurvivors.exe")
	{
		return GetModuleInfo(pid, module).Base;
	}

	public static (ulong Base, uint Size) GetModuleInfo(int pid, string module = "AzerothSurvivors.exe")
	{
		nint num = CreateToolhelp32Snapshot(24u, pid);
		if (num == IntPtr.Zero || num == new IntPtr(-1))
		{
			return (Base: 0uL, Size: 0u);
		}
		MODULEENTRY32W me = new MODULEENTRY32W
		{
			dwSize = (uint)Marshal.SizeOf<MODULEENTRY32W>()
		};
		ulong item = 0uL;
		uint item2 = 0u;
		if (Module32FirstW(num, ref me))
		{
			do
			{
				if (string.Equals(me.szModule, module, StringComparison.OrdinalIgnoreCase))
				{
					item = (ulong)((IntPtr)me.modBaseAddr).ToInt64();
					item2 = me.modBaseSize;
					break;
				}
			}
			while (Module32NextW(num, ref me));
		}
		CloseHandle(num);
		return (Base: item, Size: item2);
	}

	public int ReadInto(ulong addr, byte[] buf, int n)
	{
		if (!ReadProcessMemory(Handle, (nint)addr, buf, n, out var got))
		{
			return 0;
		}
		return (int)got;
	}

	public byte[] Read(ulong addr, int n)
	{
		byte[] array = new byte[n];
		if (!ReadProcessMemory(Handle, (nint)addr, array, n, out var got) || got != n)
		{
			throw new Exception($"读内存 {addr:X} 失败");
		}
		return array;
	}

	public void Write(ulong addr, byte[] data, bool keepRwx = false)
	{
		VirtualProtectEx(Handle, (nint)addr, data.Length, 64u, out var oldProt);
		if (!WriteProcessMemory(Handle, (nint)addr, data, data.Length, out var got) || got != data.Length)
		{
			throw new Exception($"写内存 {addr:X} 失败");
		}
		if (!keepRwx)
		{
			VirtualProtectEx(Handle, (nint)addr, data.Length, oldProt, out var _);
		}
	}

	public void WriteFloat(ulong addr, float v)
	{
		Write(addr, BitConverter.GetBytes(v), keepRwx: true);
	}

	public void WriteInt(ulong addr, int v)
	{
		Write(addr, BitConverter.GetBytes(v), keepRwx: true);
	}

	public float ReadFloat(ulong addr)
	{
		return BitConverter.ToSingle(Read(addr, 4), 0);
	}

	public int ReadInt(ulong addr)
	{
		return BitConverter.ToInt32(Read(addr, 4), 0);
	}

	public ulong AllocNear(ulong preferred, uint size)
	{
		for (int i = 0; i < 256; i++)
		{
			ulong num = preferred + (ulong)((long)i * 65536L);
			nint num2 = VirtualAllocEx(Handle, (nint)num, (nint)size, 12288u, 64u);
			if (num2 != IntPtr.Zero)
			{
				return (ulong)((IntPtr)num2).ToInt64();
			}
		}
		return 0uL;
	}

	public void ApplyPatches(IEnumerable<(uint rva, byte[] bytes, string what)> patches, ulong baseAddr)
	{
		foreach (var patch in patches)
		{
			uint item = patch.rva;
			byte[] item2 = patch.bytes;
			bool keepRwx = item2.Length >= 64;
			Write(baseAddr + item, item2, keepRwx);
		}
	}

	public static void CloseThreadHandle(nint thread)
	{
		if (thread != IntPtr.Zero)
		{
			CloseHandle(thread);
		}
	}

	public void Dispose()
	{
		if (Handle != IntPtr.Zero)
		{
			CloseHandle(Handle);
			Handle = IntPtr.Zero;
		}
	}
}
