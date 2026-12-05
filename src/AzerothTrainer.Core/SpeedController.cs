using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AzerothTrainer.Core;

public sealed class SpeedController : IDisposable
{
	public const double MinRate = 0.25;

	public const double MaxRate = 5.0;

	private MemoryMappedFile? _map;

	private MemoryMappedViewAccessor? _view;

	private Process? _process;

	private bool _disposed;

	private bool _ownsControl;

	private Task? _injection;

	private bool _enableRequested;

	private long _lastCommand;

	public double Requested { get; private set; } = 1.0;

	public double Applied { get; private set; } = 1.0;

	public bool Enabled { get; private set; }

	public bool Busy { get; private set; }

	public bool Ready
	{
		get
		{
			if (_view != null && _view.ReadInt32(32L) == 1)
			{
				Process process = _process;
				if (process != null)
				{
					return !process.HasExited;
				}
				return false;
			}
			return false;
		}
	}

	public int Pid => _process?.Id ?? 0;

	public string Status { get; private set; } = "未启用 · 当前为正常速度";

	public long QpcCalls => _view?.ReadInt64(48L) ?? 0;

	public double LastConnectMilliseconds { get; private set; }

	public event Action? Changed;

	public static int LockInterval(double rate)
	{
		return Math.Clamp((int)Math.Round(400.0 / Math.Max(1.0, rate)), 80, 400);
	}

	public void SetRate(double rate)
	{
		if (!double.IsFinite(rate) || rate < 0.25 || rate > 5.0)
		{
			throw new ArgumentOutOfRangeException("rate");
		}
		Requested = Math.Round(rate, 2);
		if (Enabled)
		{
			Publish();
		}
		this.Changed?.Invoke();
	}

	public Task PrepareAsync(int pid, string expectedPath)
	{
		if (!Ready || Pid != pid)
		{
			return ConnectAsync(pid, expectedPath, enable: false);
		}
		return Task.CompletedTask;
	}

	public Task EnableAsync(int pid, string expectedPath)
	{
		return ConnectAsync(pid, expectedPath, enable: true);
	}

	private async Task ConnectAsync(int pid, string expectedPath, bool enable)
	{
		ObjectDisposedException.ThrowIf(_disposed, this);
		if (Busy)
		{
			return;
		}
		Stopwatch timer = Stopwatch.StartNew();
		_enableRequested = enable;
		Busy = true;
		Status = (enable ? "正在连接倍速引擎…" : "正在准备倍速 · 保持 1×");
		this.Changed?.Invoke();
		try
		{
			if (Pid != pid || !Ready)
			{
				Release();
				_process = Process.GetProcessById(pid);
				if (!Path.GetFullPath(_process.MainModule.FileName).Equals(Path.GetFullPath(expectedPath), StringComparison.OrdinalIgnoreCase))
				{
					throw new InvalidOperationException("目标游戏路径发生变化，请重新附加。");
				}
				if (!Environment.Is64BitProcess)
				{
					throw new InvalidOperationException("倍速只支持 x64。");
				}
				foreach (ProcessModule module in _process.Modules)
				{
					if (module.ModuleName.StartsWith("speedpatch", StringComparison.OrdinalIgnoreCase))
					{
						throw new InvalidOperationException("检测到独立 OpenSpeedy，请关闭它并重启游戏后再启用内置倍速。");
					}
				}
				long value = _process.StartTime.ToUniversalTime().ToFileTimeUtc();
				_map = MemoryMappedFile.CreateOrOpen($"Local\\AzerothTrainer.Speed.v1.{pid}.{value}", 80L);
				_view = _map.CreateViewAccessor();
				ClaimOwner();
				_view.Write(0L, 1096438608);
				_view.Write(4L, 1);
				_view.Write(12L, 0);
				_view.Write(16L, 1.0);
				_view.Write(24L, Stopwatch.GetTimestamp());
				string dll = Path.Combine(AppContext.BaseDirectory, "AzerothSpeed64.dll");
				if (!File.Exists(dll))
				{
					throw new FileNotFoundException("缺少倍速组件，请完整解压程序包。", dll);
				}
				bool initialized = _view.ReadInt32(32L) == 1 && _view.ReadInt32(36L) == 63;
				_injection = Task.Run(delegate
				{
					Inject(pid, dll, initialized);
				});
				await _injection;
				if (_disposed)
				{
					Release();
					return;
				}
				if (!Ready || _view.ReadInt32(36L) != 63)
				{
					throw new InvalidOperationException("倍速引擎初始化失败，状态 " + _view.ReadInt32(32L));
				}
			}
			Enabled = _enableRequested;
			Publish();
			for (int i = 0; i < 8; i++)
			{
				if (_disposed)
				{
					break;
				}
				if (UpdateReadback())
				{
					break;
				}
				await Task.Delay(15);
			}
			if (_disposed)
			{
				Release();
			}
			else
			{
				UpdateReadback();
			}
		}
		catch (Exception ex)
		{
			Release();
			Status = "未启用：" + ex.Message;
		}
		finally
		{
			LastConnectMilliseconds = timer.Elapsed.TotalMilliseconds;
			Busy = false;
			this.Changed?.Invoke();
		}
	}

	private unsafe void ClaimOwner()
	{
		byte* pointer = null;
		_view.SafeMemoryMappedViewHandle.AcquirePointer(ref pointer);
		try
		{
			ref int reference = ref *(int*)(pointer + _view.PointerOffset + 8);
			int num = Volatile.Read(in reference);
			if (num != 0)
			{
				bool flag;
				try
				{
					using Process process = Process.GetProcessById(num);
					flag = !process.HasExited;
				}
				catch (ArgumentException)
				{
					flag = false;
				}
				if (flag)
				{
					throw new InvalidOperationException("另一个修改器正在控制本游戏的倍速。");
				}
			}
			if (Interlocked.CompareExchange(ref reference, Environment.ProcessId, num) != num)
			{
				throw new InvalidOperationException("倍速连接被另一个修改器占用。");
			}
			_ownsControl = true;
		}
		finally
		{
			_view.SafeMemoryMappedViewHandle.ReleasePointer();
		}
	}

	private void Publish()
	{
		if (_view != null)
		{
			_view.Write(12L, 0);
			_view.Write(16L, Enabled ? Requested : 1.0);
			_lastCommand = Stopwatch.GetTimestamp();
			_view.Write(24L, _lastCommand);
			Thread.MemoryBarrier();
			_view.Write(12L, Enabled ? 1 : 0);
		}
	}

	public void Tick(int activePid)
	{
		if (!Busy && _view != null)
		{
			if (_process == null || _process.HasExited || activePid != Pid)
			{
				Release();
				Status = "游戏已断开 · 倍速已关闭";
				this.Changed?.Invoke();
			}
			else
			{
				_view.Write(24L, Stopwatch.GetTimestamp());
				UpdateReadback();
			}
		}
	}

	private bool UpdateReadback()
	{
		if (_view == null)
		{
			return false;
		}
		Applied = _view.ReadDouble(40L);
		long num = _view.ReadInt64(72L);
		long timestamp = Stopwatch.GetTimestamp();
		bool flag = num >= _lastCommand && num > 0 && timestamp >= num && timestamp - num < Stopwatch.Frequency * 2;
		Status = ((!Enabled) ? ((flag && Applied == 1.0) ? "引擎就绪 · 当前为 1× 正常速度" : "已请求恢复 1× · 等待游戏计时") : ((flag && Math.Abs(Applied - Requested) < 0.001) ? $"已回读 {Applied:0.##}× · PID {Pid}" : "等待游戏回读 · 暂未确认倍率生效"));
		if (flag)
		{
			return Math.Abs(Applied - (Enabled ? Requested : 1.0)) < 0.001;
		}
		return false;
	}

	public void Disable()
	{
		_enableRequested = false;
		Enabled = false;
		Publish();
		Status = ((_view == null) ? "未启用 · 当前为正常速度" : "已请求恢复 1× · 等待游戏计时");
		this.Changed?.Invoke();
	}

	public void Reset()
	{
		Requested = 1.0;
		Disable();
	}

	private void Release()
	{
		Enabled = false;
		Applied = 1.0;
		if (_view != null)
		{
			if (_ownsControl && _view.ReadInt32(8L) == Environment.ProcessId)
			{
				Publish();
				_view.Write(8L, 0);
			}
			_view.Dispose();
			_view = null;
		}
		_ownsControl = false;
		_map?.Dispose();
		_map = null;
		_process?.Dispose();
		_process = null;
	}

	public void Dispose()
	{
		_disposed = true;
		_enableRequested = false;
		if (_ownsControl && _view != null && _view.ReadInt32(8L) == Environment.ProcessId)
		{
			Enabled = false;
			Publish();
		}
		Task injection = _injection;
		if (injection == null || injection.IsCompleted)
		{
			Release();
		}
	}

	private static void Inject(int pid, string dll, bool initialized)
	{
		using Process process = Process.GetProcessById(pid);
		nint num = OpenProcess(1082u, inherit: false, pid);
		if (num == 0)
		{
			throw new Win32Exception(Marshal.GetLastWin32Error());
		}
		try
		{
			ProcessModule processModule = process.Modules.Cast<ProcessModule>().FirstOrDefault((ProcessModule m) => m.ModuleName.Equals(Path.GetFileName(dll), StringComparison.OrdinalIgnoreCase));
			if (processModule != null && !((ReadOnlySpan<byte>)SHA256.HashData(File.ReadAllBytes(processModule.FileName))).SequenceEqual((ReadOnlySpan<byte>)SHA256.HashData(File.ReadAllBytes(dll))))
			{
				throw new InvalidOperationException("游戏中已加载其他版本倍速组件，请重启游戏。");
			}
			if (processModule != null && initialized)
			{
				return;
			}
			if (processModule == null)
			{
				byte[] bytes = Encoding.Unicode.GetBytes(Path.GetFullPath(dll) + "\0");
				nint num2 = VirtualAllocEx(num, 0, (nuint)bytes.Length, 12288u, 4u);
				if (num2 == 0)
				{
					throw new Win32Exception(Marshal.GetLastWin32Error());
				}
				bool flag = false;
				try
				{
					if (!WriteProcessMemory(num, num2, bytes, (nuint)bytes.Length, out var written) || written != (nuint)bytes.Length)
					{
						throw new Win32Exception(Marshal.GetLastWin32Error());
					}
					nint loader = GetProcAddress(GetModuleHandleW("kernel32.dll"), "LoadLibraryW");
					using Process process2 = Process.GetCurrentProcess();
					ProcessModule local = process2.Modules.Cast<ProcessModule>().Single((ProcessModule m) => loader >= m.BaseAddress && loader < m.BaseAddress + m.ModuleMemorySize);
					ProcessModule processModule2 = process.Modules.Cast<ProcessModule>().Single((ProcessModule m) => m.ModuleName.Equals(local.ModuleName, StringComparison.OrdinalIgnoreCase));
					RunRemote(num, processModule2.BaseAddress + (loader - local.BaseAddress), num2);
					flag = true;
				}
				finally
				{
					if (flag)
					{
						VirtualFreeEx(num, num2, 0u, 32768u);
					}
				}
				process.Refresh();
				processModule = process.Modules.Cast<ProcessModule>().FirstOrDefault((ProcessModule m) => m.ModuleName.Equals(Path.GetFileName(dll), StringComparison.OrdinalIgnoreCase));
				if (processModule == null)
				{
					throw new InvalidOperationException("游戏未加载倍速 DLL，请检查组件及进程权限。");
				}
			}
			nint num3 = LoadLibraryExW(dll, 0, 1u);
			if (num3 == 0)
			{
				throw new Win32Exception(Marshal.GetLastWin32Error());
			}
			try
			{
				nint procAddress = GetProcAddress(num3, "SP_Initialize");
				if (procAddress == 0)
				{
					throw new InvalidOperationException("倍速组件协议不匹配。");
				}
				if (RunRemote(num, processModule.BaseAddress + (procAddress - num3), 0) != 1)
				{
					throw new InvalidOperationException("游戏拒绝初始化倍速计时接口，请重启游戏后重试。");
				}
			}
			finally
			{
				FreeLibrary(num3);
			}
		}
		finally
		{
			CloseHandle(num);
		}
	}

	private static uint RunRemote(nint process, nint entry, nint parameter)
	{
		nint num = CreateRemoteThread(process, 0, 0u, entry, parameter, 0u, 0);
		if (num == 0)
		{
			throw new Win32Exception(Marshal.GetLastWin32Error());
		}
		try
		{
			if (WaitForSingleObject(num, 10000u) != 0)
			{
				throw new TimeoutException("倍速组件响应超时；已保持正常速度，请重启游戏后重试。");
			}
			if (!GetExitCodeThread(num, out var code))
			{
				throw new Win32Exception(Marshal.GetLastWin32Error());
			}
			return code;
		}
		finally
		{
			CloseHandle(num);
		}
	}

	[DllImport("kernel32", SetLastError = true)]
	private static extern nint OpenProcess(uint rights, bool inherit, int pid);

	[DllImport("kernel32")]
	private static extern bool CloseHandle(nint handle);

	[DllImport("kernel32", CharSet = CharSet.Unicode)]
	private static extern nint GetModuleHandleW(string name);

	[DllImport("kernel32", CharSet = CharSet.Ansi, ExactSpelling = true)]
	private static extern nint GetProcAddress(nint module, string name);

	[DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern nint LoadLibraryExW(string name, nint file, uint flags);

	[DllImport("kernel32")]
	private static extern bool FreeLibrary(nint module);

	[DllImport("kernel32", SetLastError = true)]
	private static extern nint VirtualAllocEx(nint process, nint address, nuint size, uint type, uint protect);

	[DllImport("kernel32")]
	private static extern bool VirtualFreeEx(nint process, nint address, nuint size, uint type);

	[DllImport("kernel32", SetLastError = true)]
	private static extern bool WriteProcessMemory(nint process, nint address, byte[] bytes, nuint size, out nuint written);

	[DllImport("kernel32", SetLastError = true)]
	private static extern nint CreateRemoteThread(nint process, nint attributes, nuint stack, nint start, nint param, uint flags, nint id);

	[DllImport("kernel32")]
	private static extern uint WaitForSingleObject(nint handle, uint milliseconds);

	[DllImport("kernel32", SetLastError = true)]
	private static extern bool GetExitCodeThread(nint thread, out uint code);
}
