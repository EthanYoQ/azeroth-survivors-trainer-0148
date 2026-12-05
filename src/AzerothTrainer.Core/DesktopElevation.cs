using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Windows.Forms;

namespace AzerothTrainer.Core;

internal static class DesktopElevation
{
	internal enum Result
	{
		Ready,
		Relaunched,
		Failed
	}

	internal const string RelaunchFlag = "--desktop-elevated";

	internal static Result Ensure(string[] args)
	{
		using WindowsIdentity ntIdentity = WindowsIdentity.GetCurrent();
		return Ensure(new WindowsPrincipal(ntIdentity).IsInRole(WindowsBuiltInRole.Administrator), ((ReadOnlySpan<string>)args).Contains("--desktop-elevated"), delegate
		{
			string? obj = Environment.ProcessPath ?? throw new InvalidOperationException("无法确定修改器启动路径。");
			string assembly = null;
			if (string.Equals(Path.GetFileNameWithoutExtension(obj), "dotnet", StringComparison.OrdinalIgnoreCase))
			{
				assembly = typeof(DesktopElevation).Assembly.Location;
			}
			using Process process = Process.Start(CreateStartInfo(obj, assembly));
			return process != null;
		}, delegate(string message)
		{
			MessageBox.Show(message, "修改器启动权限", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
		});
	}

	internal static ProcessStartInfo CreateStartInfo(string host, string? assembly)
	{
		ProcessStartInfo processStartInfo = new ProcessStartInfo(host)
		{
			UseShellExecute = true,
			Verb = "runas",
			WorkingDirectory = AppContext.BaseDirectory
		};
		if (string.Equals(Path.GetFileNameWithoutExtension(host), "dotnet", StringComparison.OrdinalIgnoreCase))
		{
			if (string.IsNullOrWhiteSpace(assembly) || !Path.IsPathFullyQualified(assembly))
			{
				throw new InvalidOperationException("无法确定修改器程序集路径，请直接运行 AzerothTrainer.exe。");
			}
			processStartInfo.ArgumentList.Add(assembly);
		}
		processStartInfo.ArgumentList.Add("--desktop-elevated");
		return processStartInfo;
	}

	internal static Result Ensure(bool elevated, bool relaunched, Func<bool> launch, Action<string> report)
	{
		if (elevated)
		{
			return Result.Ready;
		}
		if (relaunched)
		{
			report("未取得管理员权限，修改器未启动。请右键 AzerothTrainer.exe，选择“以管理员身份运行”。");
			return Result.Failed;
		}
		try
		{
			if (!launch())
			{
				throw new InvalidOperationException("Windows 未返回新的修改器进程。");
			}
			return Result.Relaunched;
		}
		catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
		{
			report("已取消管理员授权，修改器未启动，也没有修改游戏。\n62 中继脚本会以管理员权限启动游戏，修改器需要同等权限才能附加。请重新打开修改器并允许授权。");
		}
		catch (Exception ex2)
		{
			report("无法以管理员权限启动修改器：\n" + ex2.Message + "\n请右键 AzerothTrainer.exe，选择“以管理员身份运行”。");
		}
		return Result.Failed;
	}
}
