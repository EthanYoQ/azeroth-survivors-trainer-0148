using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace AzerothTrainer.Core;

internal sealed class AchievementSync
{
	private bool busy;

	private long nextCheck;

	private string? lastError;

	private (string Path, int Pid, long Started)? captured;

	public async Task<string?> PollAsync(string path)
	{
		if (busy || string.IsNullOrWhiteSpace(path) || Environment.TickCount64 < nextCheck)
		{
			return null;
		}
		busy = true;
		nextCheck = Environment.TickCount64 + 4000;
		try
		{
			return await Task.Run(() => Sync(path));
		}
		catch (Exception ex)
		{
			nextCheck = Environment.TickCount64 + 10000;
			if (lastError == ex.Message)
			{
				return null;
			}
			lastError = ex.Message;
			throw;
		}
		finally
		{
			busy = false;
		}
	}

	private string? Sync(string path)
	{
		Process[] processesByName = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path));
		try
		{
			Process[] array = processesByName.Where((Process p) => string.Equals(p.MainModule?.FileName, Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase)).ToArray();
			if (array.Length == 0)
			{
				captured = null;
				lastError = null;
				return null;
			}
			if (array.Length > 1)
			{
				throw new InvalidOperationException("同一路径有多个游戏进程，等待唯一进程");
			}
			Process process = array[0];
			(string, int, long) tuple = (path, process.Id, process.StartTime.ToUniversalTime().Ticks);
			(string, int, long)? tuple2 = captured;
			(string, int, long) tuple3 = tuple;
			bool hasValue = tuple2.HasValue;
			if (hasValue)
			{
				if (hasValue)
				{
					(string, int, long) valueOrDefault = tuple2.GetValueOrDefault();
					if (!(valueOrDefault.Item1 == tuple3.Item1) || valueOrDefault.Item2 != tuple3.Item2 || valueOrDefault.Item3 != tuple3.Item3)
					{
						goto IL_0100;
					}
				}
				return null;
			}
			goto IL_0100;
			IL_0100:
			AchievementDirectory achievementDirectory = GameAchievementReader.Capture(path, process);
			captured = tuple;
			lastError = null;
			return achievementDirectory.Detail;
		}
		finally
		{
			Process[] array2 = processesByName;
			for (int num = 0; num < array2.Length; num++)
			{
				array2[num].Dispose();
			}
		}
	}
}
