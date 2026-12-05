using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using AzerothTrainer.Core;

namespace AzerothTrainer.Ui;

internal sealed class Trainer
{
	public readonly List<Feature> Feats;

	public readonly GameSession Session;

	public string ExePath;

	public string CalibrationField = "gold";

	private readonly bool _loadSettings;

	public IEnumerable<Feature> LiveFeatures => Feats.Where((Feature f) => !IsRunFeature(f));

	public IEnumerable<Feature> RunFeatures => Feats.Where(IsRunFeature);

	public bool Active => Session.Active;

	public ConnState State
	{
		get
		{
			if (!Session.Active)
			{
				return ConnState.Offline;
			}
			if (Session.PlayerAddress == 0L)
			{
				return ConnState.Pending;
			}
			if (!RunFeatures.Any((Feature f) => f.UnavailableReason.Length > 0 || f.PlayerDataBlocked || f.PlayerDataHint.Length > 0))
			{
				return ConnState.Online;
			}
			return ConnState.Degraded;
		}
	}

	public PlayerCalibration? Calibration { get; private set; }

	public SpeedController Speed { get; } = new SpeedController();

	public int RefreshInterval => SpeedController.LockInterval(Speed.Enabled ? Speed.Requested : 1.0);

	public event Action? Changed;

	public event Action<string, Color>? Notice;

	public Trainer(bool loadSettings = true)
	{
		_loadSettings = loadSettings;
		Feats = Features.Defaults();
		foreach (Feature feat in Feats)
		{
			feat.Value = feat.OnValue;
			feat.Enabled = feat.DefaultOn;
		}
		if (loadSettings)
		{
			Features.Load(Feats);
		}
		bool flag = false;
		foreach (Feature feat2 in Feats)
		{
			if (IsRunFeature(feat2) && feat2.Enabled)
			{
				feat2.Enabled = false;
				flag = true;
			}
		}
		ExePath = (loadSettings ? LoadExePath() : "");
		if (loadSettings && (flag || Features.Migrated))
		{
			Features.Save(Feats, ExePath);
		}
		Session = new GameSession(Feats, ExePath);
	}

	public static bool IsRunFeature(Feature f)
	{
		FeatureKind kind = f.Kind;
		if ((uint)(kind - 10) <= 2u)
		{
			return true;
		}
		return false;
	}

	public void SetEnabled(Feature f, bool on)
	{
		if (f.UnavailableReason.Length > 0)
		{
			on = false;
		}
		f.Enabled = on;
		Save();
		ApplyOne(f);
		this.Changed?.Invoke();
	}

	public void SetValue(Feature f, double v)
	{
		if (double.IsFinite(v) && !(v < (double)f.Min) && !(v > (double)f.Max))
		{
			f.Value = (float)((f.Kind == FeatureKind.IntAdd) ? Math.Round(v) : v);
			Save();
			if (f.Enabled)
			{
				ApplyOne(f);
			}
		}
	}

	private void ApplyOne(Feature f)
	{
		try
		{
			Session.Apply(f);
		}
		catch (Exception ex)
		{
			this.Notice?.Invoke("写入失败: " + ex.Message, Skin.Err);
		}
	}

	public void Save()
	{
		if (!_loadSettings)
		{
			return;
		}
		try
		{
			Features.Save(Feats, ExePath);
		}
		catch
		{
		}
	}

	public void SetExePath(string path)
	{
		if (!File.Exists(path))
		{
			throw new InvalidOperationException("找不到文件: " + path);
		}
		ExePath = path;
		Session.ExePath = path;
		Save();
		this.Notice?.Invoke("● 游戏路径已保存", Skin.Ok);
	}

	public void ToggleByIndex(int idx)
	{
		if (idx >= 0 && idx < Feats.Count)
		{
			Feature feature = Feats[idx];
			if (feature.UnavailableReason.Length > 0)
			{
				this.Notice?.Invoke(feature.UnavailableReason, Skin.Warn);
				return;
			}
			SetEnabled(feature, !feature.Enabled);
			this.Notice?.Invoke(feature.Name + "：" + ((!feature.Enabled) ? "已关闭" : ((feature.PlayerDataHint.Length > 0) ? "已开启，等待复核" : "已开启")), (feature.PlayerDataHint.Length > 0) ? Skin.Warn : (feature.Enabled ? Skin.Ok : Skin.TextSub));
		}
	}

	public void Preset(int idx, bool liveOnly)
	{
		Dictionary<string, Feature> dictionary = Features.Defaults().ToDictionary((Feature x) => x.Key);
		foreach (Feature feat in Feats)
		{
			if (liveOnly && IsRunFeature(feat))
			{
				continue;
			}
			switch (idx)
			{
			case 0:
				feat.Enabled = Features.IsSafePreset(feat.Key);
				feat.Value = dictionary[feat.Key].OnValue;
				break;
			case 1:
			{
				Feature feature = feat;
				bool enabled;
				switch (feat.Key)
				{
				case "maxhp":
				case "speed":
				case "talxp":
				case "crit":
				case "drop":
				case "luck":
				case "xp":
				case "pickup":
					enabled = true;
					break;
				default:
					enabled = false;
					break;
				}
				feature.Enabled = enabled;
				feat.Value = dictionary[feat.Key].OnValue;
				break;
			}
			case 2:
				feat.Enabled = true;
				feat.Value = dictionary[feat.Key].OnValue;
				break;
			default:
				feat.Enabled = false;
				break;
			}
			if (feat.UnavailableReason.Length > 0)
			{
				feat.Enabled = false;
			}
		}
		if (Session.Active)
		{
			try
			{
				Session.ApplyAllFeatures();
			}
			catch
			{
			}
		}
		Save();
		this.Changed?.Invoke();
	}

	private void DisableAll(Func<Feature, bool> scope)
	{
		foreach (Feature feat in Feats)
		{
			if (scope(feat))
			{
				feat.Enabled = false;
			}
		}
		if (Session.Active)
		{
			try
			{
				Session.ApplyAllFeatures();
			}
			catch
			{
			}
		}
		Save();
		this.Changed?.Invoke();
	}

	public void AllOffRun()
	{
		DisableAll(IsRunFeature);
	}

	public void Launch()
	{
		try
		{
			if (Process.GetProcessesByName("AzerothSurvivors").Length != 0)
			{
				this.Notice?.Invoke("游戏已经在运行，改为附加当前进程", Skin.Warn);
				Attach();
				return;
			}
			if (!File.Exists(ExePath))
			{
				this.Notice?.Invoke("找不到游戏 exe:\n" + ExePath, Skin.Cta);
				return;
			}
			this.Notice?.Invoke("正在定位锚点并安装 0.148 捕获钩…", Skin.Warn);
			int value = Session.Launch();
			this.Notice?.Invoke($"已附加 pid={value} · 请在升级选牌时按 R 捕获玩家", Skin.Ok);
			this.Changed?.Invoke();
		}
		catch (Exception ex)
		{
			this.Notice?.Invoke("启动失败: " + ex.Message, Skin.Cta);
		}
	}

	public void Attach()
	{
		try
		{
		Speed.Disable();
		Process[] processesByName = Process.GetProcessesByName("AzerothSurvivors");
		if (processesByName.Length == 0)
		{
			throw new InvalidOperationException("游戏没在运行。先用「启动游戏」或自己开好游戏再点附加。");
		}
		try
		{
			Session.Shutdown();
		}
		catch
		{
		}
		int num;
		try
		{
			Process[] array = processesByName.Where(delegate(Process p)
			{
				try
				{
					return string.Equals(Path.GetFullPath(p.MainModule.FileName), Path.GetFullPath(ExePath), StringComparison.OrdinalIgnoreCase);
				}
				catch
				{
					return false;
				}
			}).ToArray();
			if (array.Length > 1)
			{
				throw new InvalidOperationException("所选路径有多个游戏进程，请保留要附加的一个后重试。");
			}
			if (array.Length == 0 && processesByName.Length > 1)
			{
				throw new InvalidOperationException("存在多个游戏进程，无法确定目标。请在「游戏路径」选择实际运行的游戏文件。");
			}
			num = ((array.Length == 1) ? array[0].Id : processesByName[0].Id);
		}
		finally
		{
			Process[] array2 = processesByName;
			for (int num2 = 0; num2 < array2.Length; num2++)
			{
				array2[num2].Dispose();
			}
		}
		Session.Attach(num);
		Session.ApplyAllFeatures();
		int num3 = LiveFeatures.Count((Feature f) => f.UnavailableReason.Length > 0);
		this.Notice?.Invoke((num3 > 0) ? $"已附加 pid={num} · {num3} 项暂不可用" : $"已附加 pid={num} · 已应用当前设置", (num3 > 0) ? Skin.Warn : Skin.Ok);
		this.Changed?.Invoke();
		}
		catch (Exception ex)
		{
			this.Notice?.Invoke("附加失败: " + ex.Message, Skin.Cta);
		}
	}

	public void Tick()
	{
		bool active = Session.Active;
		try
		{
			Session.RefreshLocks();
		}
		catch
		{
		}
		Speed.Tick(Session.Active ? Session.Proc.Pid : 0);
		if (active && !Session.Active)
		{
			this.Notice?.Invoke("游戏已退出，内存补丁随之失效；下次玩需重新启动或附加", Skin.Warn);
		}
		this.Changed?.Invoke();
	}

	public string LocateReport()
	{
		try
		{
			return (Session.Anch == null) ? "请先启动或附加游戏。" : Session.PlayerReport();
		}
		catch (Exception ex)
		{
			return "定位详情读取失败: " + ex.Message;
		}
	}

	public string SampleCalibration(int value)
	{
		try
		{
			if (!Session.Active)
			{
				return "未连接游戏，先启动或附加。";
			}
			if (Calibration == null)
			{
				foreach (Feature runFeature in RunFeatures)
				{
					runFeature.Enabled = false;
					runFeature.ApplyStatus = "校准中";
				}
				Session.CalibrationInProgress = true;
				Calibration = new PlayerCalibration(CalibrationField);
			}
			int? num = Calibration.Observe(Session.CapturePlayer(), value);
			if (num.HasValue)
			{
				Session.AcceptCalibration(Calibration, num.Value);
				Calibration = null;
				Session.CalibrationInProgress = false;
				Save();
				this.Changed?.Invoke();
				return "校准成功，已按游戏版本保存。请手动开启该项。";
			}
			return $"已采集 {Calibration.Samples}/3 次。回游戏让该数值变化后再填新值；不要换职业、重开冒险或退出游戏。";
		}
		catch (Exception ex)
		{
			ResetCalibration();
			return "校准失败: " + ex.Message;
		}
	}

	public void ResetCalibration()
	{
		Calibration = null;
		Session.CalibrationInProgress = false;
		foreach (Feature runFeature in RunFeatures)
		{
			runFeature.Enabled = false;
		}
		this.Changed?.Invoke();
	}

	private static string LoadExePath()
	{
		try
		{
			string path = Path.Combine(Features.SettingsDir, "settings.json");
			if (File.Exists(path))
			{
				using JsonDocument jsonDocument = JsonDocument.Parse(File.ReadAllText(path));
				if (jsonDocument.RootElement.TryGetProperty("exe", out var value) && File.Exists(value.GetString()))
				{
					return value.GetString();
				}
			}
		}
		catch
		{
		}
		return "K:\\AzerothSurvivors\\AzerothSurvivors.exe";
	}
}

