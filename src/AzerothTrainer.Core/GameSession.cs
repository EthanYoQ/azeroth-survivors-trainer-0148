using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace AzerothTrainer.Core;

public sealed class GameSession
{
	public PeImage Pe;

	public Anchors.AnchorResult Anch;

	public CaveGen.Plan Plan;

	public ProcMem Proc;

	public ulong Base;

	public List<Feature> Features;

	public string ExePath;

	public bool CalibrationInProgress;

	public bool Active;

	public bool DegradedMode;

	public bool CaptureHookInstalled;

	private ulong _captureHookAddr;

	private byte[] _captureOriginal = Array.Empty<byte>();

	public ulong PlayerAddress;

	public string PlayerReadStatus = "";

	private readonly PlayerValueGate _playerValues = new PlayerValueGate();

	public GameSession(List<Feature> features, string exePath)
	{
		Features = features;
		ExePath = exePath;
	}

	public void Prepare()
	{
		Pe = new PeImage(ExePath);
		Anch = Profiles.TryRestore(Pe) ?? Anchors.Locate(Pe);
		DegradedMode = false;
		if (Anch.Ok)
		{
			Profiles.Record(Pe, Anch);
		}
		else
		{
			ConfigureDegradedFields();
		}
		ApplyRuntimeOverrides();
		try
		{
			Plan = CaveGen.Build(Anch, CurrentCbValues());
		}
		catch
		{
			DegradedMode = true;
			if (!Anch.Ok)
			{
				ConfigureDegradedFields();
			}
			Plan = new CaveGen.Plan();
		}
		ConfigureRealtime();
	}

	private void ConfigureDegradedFields()
	{
		DegradedMode = true;
		RealtimeNames.Result names = RealtimeNames.Read(Pe);
		if (names.Members.TryGetValue("hp", out RealtimeNames.Member hp))
		{
			Anch.MaxHpDisp = hp.Offset;
		}
		if (names.Members.TryGetValue("spd", out RealtimeNames.Member spd))
		{
			Anch.SpeedDisp = spd.Offset;
		}
		Anch.CurrentHpDisp = 0x238;
		if (Anch.MaxHpDisp > 0)
		{
			PlayerLayout.Configure(Anch, Pe);
		}
		if (string.Equals(Pe.Sha256, "62C626F5192890443973B09ABBDF545A6CABD8A139618CE6E2F23D4DA8FEA420", StringComparison.OrdinalIgnoreCase))
		{
			Anch.PlayerGoldDisp = 0x248;
			Anch.PlayerRerollDisp = 0x2FC;
			Anch.PlayerBanishDisp = 0x124C;
			Anch.PlayerFields["gold"] = new PlayerCodeLocator.Field(0x248, "0.148 固定偏移（金币）", Array.Empty<PlayerCodeLocator.Proof>());
			Anch.PlayerFields["reroll"] = new PlayerCodeLocator.Field(0x2FC, "0.148 固定偏移（重抽）", Array.Empty<PlayerCodeLocator.Proof>());
			Anch.PlayerFields["banish"] = new PlayerCodeLocator.Field(0x124C, "0.148 固定偏移（放逐）", Array.Empty<PlayerCodeLocator.Proof>());
		}
	}

	private void ConfigureRealtime()
	{
		foreach (Feature item in Features.Where((Feature f) => !IsPlayerFeature(f)))
		{
			if (DegradedMode)
			{
				item.UnavailableReason = "0.148 临时模式：只有金币/重抽/放逐/存档可用";
				item.ApplyStatus = "不可用";
				item.Enabled = false;
				continue;
			}
			item.UnavailableReason = RealtimeSupport.Reason(Pe, Anch, Plan, item);
			item.ApplyStatus = "待连接";
			if (item.UnavailableReason.Length > 0)
			{
				item.Enabled = false;
			}
		}
	}

	public string CompatibilityReport()
	{
		string text = $"游戏 SHA256: {Pe.Sha256}\r\n锚点来源: {(Anch.FromProfile ? "缓存（已校验）" : "本次扫描")}\r\n";
		return text + $"实时定位：iced 指令链验证 · 修订 {Anch.RealtimeRevision} · 协议 {9}\r\n" + "识别范围：生命/移速/急速计算链 + 游戏面板命名参数/类型 + 最终写回交叉验证；不按游戏 SHA 白名单放行，不套相对字段偏移。\r\n即时属性同步：" + (RealtimeSupport.SupportsImmediate(Anch) ? "指令证据通过；进入冒险后可即时调整" : "即时同步证据不足；查看各项具体原因") + "\r\n仅表示定位及写入条件通过，游戏效果仍须进冒险核对。\r\n\r\n" + string.Join("\r\n", from f in Features
			where !IsPlayerFeature(f)
			select f.Name + "：" + ((f.UnavailableReason.Length > 0) ? ("不可用 · " + f.UnavailableReason) : (Active ? f.ApplyStatus : "可用 · 待连接游戏")));
	}

	private void ApplyRuntimeOverrides()
	{
		foreach (Feature feature3 in Features)
		{
			_playerValues.Reset(feature3);
			feature3.UnavailableReason = ((IsPlayerFeature(feature3) && PlayerLayout.Offset(Anch, feature3.Key) <= 0) ? "自动定位未通过；请查看定位详情或使用备用校准" : "");
			if (feature3.UnavailableReason.Length > 0)
			{
				feature3.Enabled = false;
			}
		}
		Feature feature = Features.FirstOrDefault((Feature x) => x.Key == "speedcap");
		if (feature != null && Anch.SpeedCapOfficial > 0.5f)
		{
			feature.OffValue = Anch.SpeedCapOfficial;
			if (feature.Min > feature.OffValue)
			{
				feature.Min = feature.OffValue;
			}
		}
		Feature feature2 = Features.FirstOrDefault((Feature x) => x.Key == "crit");
		if (feature2 != null)
		{
			feature2.OffValue = 0.05f;
			feature2.Hint = AzerothTrainer.Core.Features.Defaults().Single((Feature f) => f.Key == "crit").Hint;
		}
		if (feature2 != null && Anch.CritMode == "additive")
		{
			feature2.OffValue = 0f;
			feature2.Hint = "在当前暴击率上增加：0.30 = 额外增加 30 个百分点，关闭移除本项加成";
		}
	}

	public static float HasteCb(float v)
	{
		return Math.Clamp(1f - v, 0.02f, 1f);
	}

	private float[] CurrentCbValues()
	{
		float[] array = new float[15];
		int i;
		for (i = 0; i < 15; i++)
		{
			Feature feature = Features.FirstOrDefault((Feature x) => x.Key == CaveGen.CbNames[i]);
			if (feature != null && feature.Enabled && (!float.IsFinite(feature.Value) || feature.Value < feature.Min || feature.Value > feature.Max))
			{
				throw new InvalidOperationException(feature.Name + "的数值超出范围，请修改后重试");
			}
			float num = ((feature == null) ? 0f : ((RealtimeSupport.SupportsImmediate(Anch) && RealtimeSupport.IsComputed(feature)) ? feature.OffValue : feature.CurrentWrite));
			array[i] = ((feature != null && feature.Kind == FeatureKind.Haste) ? HasteCb(num) : num);
		}
		array[10] = BitConverter.Int32BitsToSingle((int)array[10]);
		return array;
	}

	private void InstallCaptureHook()
	{
		uint rva = 0x5FD4440u;
		byte[] original = Pe.Rd(rva, 6);
		if (!((ReadOnlySpan<byte>)Proc.Read(Base + rva, 6)).SequenceEqual((ReadOnlySpan<byte>)original))
		{
			throw new InvalidOperationException("0.148 重抽函数现场字节不匹配，未安装捕获钩");
		}
		ulong cave = Proc.AllocNear(Base + 0x10000000u, 4096u);
		if (cave == 0L)
		{
			cave = Proc.AllocNear(Base + 0x20000000u, 4096u);
		}
		if (cave == 0L)
		{
			throw new InvalidOperationException("0.148 捕获钩分配内存失败");
		}
		ulong slot = cave + 400;
		byte[] code = new byte[18];
		code[0] = 72;
		code[1] = 137;
		code[2] = 13;
		BitConverter.GetBytes((int)(slot - (cave + 7))).CopyTo(code, 3);
		code[7] = 86;
		code[8] = 83;
		code[9] = 72;
		code[10] = 131;
		code[11] = 236;
		code[12] = 40;
		code[13] = 233;
		BitConverter.GetBytes((int)((Base + rva + 6) - (cave + 18 + 5))).CopyTo(code, 14);
		byte[] patch = new byte[6];
		patch[0] = 233;
		BitConverter.GetBytes((int)(cave - (Base + rva + 5))).CopyTo(patch, 1);
		patch[5] = 144;
		Proc.WriteCode(cave, code);
		Proc.WriteCode(Base + rva, patch);
		Proc.FlushCode();
		_captureHookAddr = Base + rva;
		_captureOriginal = original;
		CaptureHookInstalled = true;
		Anch.CaveRva = (uint)(cave - Base);
		Anch.PlayerSlotOff = 400;
	}

	public int Launch()
	{
		DisconnectIfExited();
		if (Active)
		{
			throw new InvalidOperationException("已在运行");
		}
		Prepare();
		(ProcMem pm, nint hThread) tuple = ProcMem.LaunchSuspended(ExePath);
		ProcMem item = tuple.pm;
		nint item2 = tuple.hThread;
		Proc = item;
		bool flag = false;
		try
		{
			Base = item.GetImageBaseFromPeb();
			if (Base == 0L)
			{
				flag = true;
				item.Resume(item2);
				for (int i = 0; i < 50; i++)
				{
					if (Base != 0L)
					{
						break;
					}
					Thread.Sleep(20);
					Base = ProcMem.GetModuleBase(item.Pid);
				}
				if (Base == 0L)
				{
					throw new Exception("拿不到游戏基址 (ASLR)");
				}
			}
			if (DegradedMode)
			{
				InstallCaptureHook();
				if (!flag)
				{
					flag = true;
					item.Resume(item2);
				}
				Active = true;
				ApplyAllFeatures();
				return item.Pid;
			}
			EnsureCave();
			ApplyAll();
			if (!flag)
			{
				flag = true;
				item.Resume(item2);
			}
			Active = true;
			ApplyAllFeatures();
			return item.Pid;
		}
		catch
		{
			try
			{
				using Process process = Process.GetProcessById(item.Pid);
				if (!process.HasExited)
				{
					process.Kill();
				}
			}
			catch
			{
			}
			if (!flag)
			{
				ProcMem.CloseThreadHandle(item2);
			}
			Shutdown();
			throw;
		}
	}

	private void ApplyAll()
	{
		VerifyRealtimeOriginal();
		foreach (var item in Plan.Patches.Where<(uint, byte[], string)>(((uint Rva, byte[] Bytes, string What) p) => p.Rva != Plan.CaveRva))
		{
			if (!((ReadOnlySpan<byte>)Proc.Read(Base + item.Item1, item.Item2.Length)).SequenceEqual((ReadOnlySpan<byte>)Pe.Rd(item.Item1, item.Item2.Length)))
			{
				throw new InvalidOperationException(item.Item3 + "原始字节不匹配，停止安装补丁");
			}
		}
		Proc.ApplyPatches(Plan.Patches, Base);
		RealtimeSupport.VerifyCode(Proc, Base, Plan);
	}

	private void VerifyRealtimeOriginal()
	{
		foreach (RealtimeNames.Evidence item in Anch.RealtimeNameEvidence)
		{
			if (!((ReadOnlySpan<byte>)Proc.Read(Base + item.Rva, item.Bytes.Length)).SequenceEqual((ReadOnlySpan<byte>)item.Bytes))
			{
				throw new InvalidOperationException($"属性命名证据 RVA {item.Rva:X} 与文件不一致；未覆盖原代码");
			}
		}
		if (Anch.RealtimeBodyBytes.Length == 0 || !((ReadOnlySpan<byte>)Proc.Read(Base + Anch.RealtimeBodyStart, Anch.RealtimeBodyBytes.Length)).SequenceEqual((ReadOnlySpan<byte>)Anch.RealtimeBodyBytes))
		{
			throw new InvalidOperationException("实时计算函数原始指令与文件不一致，可能与已有补丁冲突；未覆盖原代码");
		}
	}

	private void EnsureCave()
	{
		if (Anch.CaveAlloc)
		{
			ulong num = Base + Plan.CaveRva;
			ulong num2 = Proc.AllocNear(num, 4096u);
			if (num2 == 0L)
			{
				throw new Exception("代码洞分配失败: 无法在游戏进程里分配可执行内存 (杀软拦截?)");
			}
			if (num2 != num)
			{
				Anch.CaveRva = (uint)(num2 - Base);
				Plan = CaveGen.Build(Anch, CurrentCbValues());
			}
		}
	}

	public bool LocateCave()
	{
		ulong num = Base + Plan.CaveRva;
		if (MagicAt(num))
		{
			return true;
		}
		for (int i = 1; i < 1024; i++)
		{
			ulong num2 = num + (ulong)((long)i * 4096L);
			if (MagicAt(num2))
			{
				Anch.CaveRva = (uint)(num2 - Base);
				Plan = CaveGen.Build(Anch, CurrentCbValues());
				return true;
			}
		}
		return false;
	}

	private bool MagicAt(ulong addr)
	{
		try
		{
			return ((ReadOnlySpan<byte>)Proc.Read(addr + 384, CaveGen.MagicBytes.Length)).SequenceEqual((ReadOnlySpan<byte>)CaveGen.MagicBytes);
		}
		catch
		{
			return false;
		}
	}

	public void Attach(int pid)
	{
		using (Process process = Process.GetProcessById(pid))
		{
			if (!string.Equals(Path.GetFullPath(process.MainModule?.FileName ?? throw new InvalidOperationException("无法读取游戏进程路径")), Path.GetFullPath(ExePath), StringComparison.OrdinalIgnoreCase))
			{
				throw new InvalidOperationException("运行中的游戏与路径框不一致，请先选择实际游戏文件");
			}
		}
		Prepare();
		Proc = ProcMem.Open(pid);
		try
		{
			Base = ProcMem.GetModuleBase(pid);
			if (Base == 0L)
			{
				throw new Exception("拿不到游戏基址");
			}
			if (DegradedMode)
			{
				InstallCaptureHook();
				Active = true;
				return;
			}
			if (!LocateCave())
			{
				InstallRunning();
			}
			RealtimeSupport.VerifyCode(Proc, Base, Plan);
			Active = true;
		}
		catch
		{
			Shutdown();
			throw;
		}
	}

	private void InstallRunning()
	{
		Proc.SuspendAll();
		Exception ex = null;
		try
		{
			int num = BitConverter.ToInt32(Pe.Data, 60);
			int num2 = num + 24;
			if (BitConverter.ToUInt16(Pe.Data, num + 4) != 34404 || BitConverter.ToUInt16(Pe.Data, num2) != 523 || !((ReadOnlySpan<byte>)Proc.Read(Base + (uint)num, 24)).SequenceEqual((ReadOnlySpan<byte>)Pe.Data.AsSpan(num, 24).ToArray()) || !((ReadOnlySpan<byte>)Proc.Read(Base + (uint)num2 + 56, 4)).SequenceEqual((ReadOnlySpan<byte>)Pe.Data.AsSpan(num2 + 56, 4).ToArray()))
			{
				throw new InvalidOperationException("运行中的游戏镜像与所选文件不一致，未安装补丁");
			}
			(uint, byte[], string)[] array = Plan.Patches.Where<(uint, byte[], string)>(((uint Rva, byte[] Bytes, string What) p) => p.Rva != Plan.CaveRva).ToArray();
			VerifyRealtimeOriginal();
			(uint, byte[], string)[] array2 = array;
			for (int num3 = 0; num3 < array2.Length; num3++)
			{
				(uint, byte[], string) tuple = array2[num3];
				if (!((ReadOnlySpan<byte>)Proc.Read(Base + tuple.Item1, tuple.Item2.Length)).SequenceEqual((ReadOnlySpan<byte>)Pe.Rd(tuple.Item1, tuple.Item2.Length)))
				{
					throw new InvalidOperationException($"{tuple.Item3}原始字节不匹配（RVA {tuple.Item1:X}）。可能与已有补丁冲突，请提供完整报错；未覆盖原代码。");
				}
			}
			List<(ulong Start, int Length)> ranges = array.Select(((uint Rva, byte[] Bytes, string What) p) => (Start: Base + p.Rva, Length: p.Bytes.Length)).ToList();
			ranges.AddRange(Anch.CritLoads.Select(((uint Site, int Len) c) => (Base + c.Site, c.Len)));
			if (!Anch.CaveAlloc)
			{
				ranges.Add((Base + Plan.CaveRva, 4096));
			}
			if (Proc.SuspendedInstructionPointers().Any((ulong ip) => CodePatchTransaction.ContainsInstruction(ip, ranges)))
			{
				throw new InvalidOperationException("游戏线程正处于待修改指令，请回到主菜单后重试附加；未安装补丁");
			}
			EnsureCave();
			CodePatchTransaction.Patch[] array3 = Plan.Patches.Select<(uint, byte[], string), CodePatchTransaction.Patch>(((uint Rva, byte[] Bytes, string What) p) => new CodePatchTransaction.Patch(Base + p.Rva, (p.Rva == Plan.CaveRva) ? Proc.Read(Base + p.Rva, p.Bytes.Length) : Pe.Rd(p.Rva, p.Bytes.Length), p.Bytes, p.What)).ToArray();
			CodePatchTransaction.Patch patch = array3.Single((CodePatchTransaction.Patch p) => p.Address == Base + Plan.CaveRva);
			if (!MemoryExtensions.SequenceEqual(other: (ReadOnlySpan<byte>)(Anch.CaveAlloc ? new byte[patch.Before.Length] : Pe.Rd(Plan.CaveRva, patch.Before.Length)), span: (ReadOnlySpan<byte>)patch.Before))
			{
				throw new InvalidOperationException("代码洞已被占用，拒绝覆盖");
			}
			CodePatchTransaction.Apply(array3, Proc.Read, Proc.WriteCode, Proc.FlushCode, delegate
			{
				RealtimeSupport.VerifyCode(Proc, Base, Plan);
			});
		}
		catch (Exception ex2)
		{
			ex = ex2;
		}
		finally
		{
			try
			{
				Proc.ResumeAll();
			}
			catch (Exception ex3)
			{
				ex = new InvalidOperationException(((ex == null) ? "" : (ex.Message + "\n")) + ex3.Message, ex3);
			}
		}
		if (ex != null)
		{
			throw ex;
		}
	}

	public ulong PlayerPtr()
	{
		PlayerReadStatus = "";
		if (!Active)
		{
			return 0uL;
		}
		if (Anch.PlayerSlotOff == 0)
		{
			if (DegradedMode)
			{
				PlayerReadStatus = "0.148 临时模式：进入冒险后按 R 重抽一次以捕获玩家";
			}
			return 0uL;
		}
		try
		{
			ulong num = BitConverter.ToUInt64(Proc.Read(Base + Anch.CaveRva + (uint)Anch.PlayerSlotOff, 8), 0);
			if (num == 0L)
			{
				if (DegradedMode)
				{
					PlayerReadStatus = "0.148 临时模式：进入冒险后按 R 重抽一次以捕获玩家";
				}
				return 0uL;
			}
			if (num < 65536 || num > 140737488355327L)
			{
				PlayerReadStatus = "玩家指针无效";
				return 0uL;
			}
			float num2 = Proc.ReadFloat(num + (uint)Anch.MaxHpDisp);
			if (!float.IsFinite(num2) || num2 <= 0f || num2 > 1E+09f)
			{
				PlayerReadStatus = "玩家数据校验未通过（生命值异常）";
				return 0uL;
			}
			return num;
		}
		catch
		{
			PlayerReadStatus = "玩家内存读取失败";
			return 0uL;
		}
	}

	public int? ReadPlayerInt(int disp)
	{
		ulong num = PlayerPtr();
		if (num == 0L)
		{
			return null;
		}
		try
		{
			return Proc.ReadInt(num + (uint)disp);
		}
		catch
		{
			return null;
		}
	}

	private void ApplyPlayerValue(Feature f, bool valueChecked = false)
	{
		if (CalibrationInProgress || !f.Enabled || f.UnavailableReason.Length > 0)
		{
			return;
		}
		ulong num = PlayerPtr();
		int num2 = PlayerLayout.Offset(Anch, f.Key);
		if (num == 0L || num2 <= 0)
		{
			return;
		}
		try
		{
			if (Anch.PlayerFields.TryGetValue(f.Key, out PlayerCodeLocator.Field value))
			{
				foreach (PlayerCodeLocator.Proof proof in value.Proofs)
				{
					if (!((ReadOnlySpan<byte>)Proc.Read(Base + proof.Rva, proof.Bytes.Length)).SequenceEqual((ReadOnlySpan<byte>)proof.Bytes))
					{
						throw new InvalidOperationException("游戏运行代码与定位依据不一致，请重启游戏后重新连接");
					}
				}
			}
			if (!float.IsFinite(f.Value) || f.Value < f.Min || f.Value > f.Max)
			{
				throw new InvalidOperationException("设定值超出允许范围");
			}
			int num3 = Proc.ReadInt(num + (uint)num2);
			int max = PlayerValueGate.Maximum(f);
			if ((valueChecked && PlayerValueGate.Valid(f, num3)) || _playerValues.Observe(f, num, num2, num3))
			{
				int num4 = Math.Clamp((int)f.Value, 0, max);
				if (PlayerPtr() == num && num3 != num4)
				{
					Proc.WriteInt(num + (uint)num2, num4);
				}
			}
		}
		catch (Exception ex)
		{
			f.Enabled = false;
			f.UnavailableReason = ex.Message;
			f.LiveText = "已停用";
		}
	}

	public static bool IsPlayerFeature(Feature f)
	{
		FeatureKind kind = f.Kind;
		if ((uint)(kind - 10) <= 2u)
		{
			return true;
		}
		return false;
	}

	public string PlayerReport()
	{
		return "游戏 SHA256：" + Pe.Sha256 + "\r\n" + PlayerLayout.Report(Anch) + "\r\n\r\n运行状态：\r\n" + string.Join("\r\n", from f in Features.Where(IsPlayerFeature)
			select f.Name + "：" + ((f.UnavailableReason.Length > 0) ? f.UnavailableReason : ((f.PlayerDataHint.Length > 0) ? f.PlayerDataHint : ((f.LiveText.Length > 0) ? f.LiveText : "等待玩家数据"))));
	}

	public PlayerSnapshot CapturePlayer()
	{
		DisconnectIfExited();
		ulong num = PlayerPtr();
		if (num == 0L)
		{
			throw new InvalidOperationException("请先连接游戏并进入一局冒险。");
		}
		using Process process = Process.GetProcessById(Proc.Pid);
		byte[] data = Proc.Read(num, 4096);
		if (PlayerPtr() != num)
		{
			throw new InvalidOperationException("玩家数据正在切换，请重新采集。");
		}
		return new PlayerSnapshot(Pe.Sha256, Proc.Pid, process.StartTime.ToUniversalTime().Ticks, num, Anch.MaxHpDisp, data);
	}

	public void AcceptCalibration(PlayerCalibration calibration, int offset)
	{
		if (calibration.Samples != 3 || calibration.CandidateCount != 1)
		{
			throw new InvalidOperationException("校准未完成。");
		}
		if (Anch.PlayerFields.TryGetValue(calibration.Field, out PlayerCodeLocator.Field value) && value.Proofs.Count > 0 && value.Offset != offset)
		{
			throw new InvalidOperationException("校准结果与代码定位冲突，未保存，请保留报告排查");
		}
		foreach (Feature item in Features.Where(IsPlayerFeature))
		{
			if (item.Key != calibration.Field && PlayerLayout.Offset(Anch, item.Key) == offset)
			{
				throw new InvalidOperationException("候选与另一项冲突，未保存。");
			}
		}
		PlayerCalibrationStore.Save(new PlayerCalibrationStore.Entry
		{
			Sha = Pe.Sha256,
			MaxHp = Anch.MaxHpDisp,
			Field = calibration.Field,
			Offset = offset,
			Values = calibration.Values.ToArray()
		});
		PlayerLayout.Set(Anch, calibration.Field, offset);
		if (value == null || value.Proofs.Count == 0)
		{
			Anch.PlayerFields[calibration.Field] = new PlayerCodeLocator.Field(offset, "已保存的三次数值校准", Array.Empty<PlayerCodeLocator.Proof>());
		}
		Feature feature = Features.Single((Feature f) => f.Key == calibration.Field);
		_playerValues.Reset(feature);
		feature.Enabled = false;
		feature.UnavailableReason = "";
		feature.LiveText = "已校准";
	}

	public void RefreshLocks()
	{
		DisconnectIfExited();
		Feature feature = Features.FirstOrDefault((Feature x) => x.Kind == FeatureKind.PlayerGold);
		Feature feature2 = Features.FirstOrDefault((Feature x) => x.Kind == FeatureKind.PlayerReroll);
		Feature feature3 = Features.FirstOrDefault((Feature x) => x.Kind == FeatureKind.PlayerBanish);
		if (!Active)
		{
			PlayerAddress = 0uL;
			if (feature != null)
			{
				feature.LiveText = "";
			}
			if (feature2 != null)
			{
				feature2.LiveText = "";
			}
			if (feature3 != null)
			{
				feature3.LiveText = ((feature3.UnavailableReason.Length > 0) ? "待适配" : "");
			}
			return;
		}
		ulong num = (PlayerAddress = PlayerPtr());
		if (num == 0L)
		{
			string waitText = ((PlayerReadStatus.Length > 0) ? PlayerReadStatus : "等待玩家数据");
			if (feature != null)
			{
				feature.LiveText = waitText;
			}
			if (feature2 != null)
			{
				feature2.LiveText = waitText;
			}
			if (feature3 != null)
			{
				feature3.LiveText = ((feature3.UnavailableReason.Length > 0) ? "待适配" : waitText);
			}
			return;
		}
		Feature[] array = Features.Where(delegate(Feature feature4)
		{
			string applyStatus = feature4.ApplyStatus;
			return (applyStatus == "待进冒险" || applyStatus == "待初始化") ? true : false;
		}).ToArray();
		foreach (Feature f in array)
		{
			try
			{
				Apply(f);
			}
			catch
			{
			}
		}
		foreach (Feature item in Features.Where(IsPlayerFeature))
		{
			int num3 = PlayerLayout.Offset(Anch, item.Key);
			if (num3 <= 0 || item.UnavailableReason.Length > 0)
			{
				item.LiveText = "需校准";
				continue;
			}
			try
			{
				int value = Proc.ReadInt(num + (uint)num3);
				if (PlayerPtr() != num)
				{
					item.LiveText = "切换中";
				}
				else
				{
					if (!_playerValues.Observe(item, num, num3, value))
					{
						continue;
					}
					ApplyPlayerValue(item, valueChecked: true);
					if (item.UnavailableReason.Length <= 0 && item.PlayerDataHint.Length <= 0)
					{
						value = Proc.ReadInt(num + (uint)num3);
						if (!PlayerValueGate.Valid(item, value))
						{
							_playerValues.Observe(item, num, num3, value);
						}
						else
						{
							item.LiveText = value + ((item.Key == "gold") ? "" : "次");
						}
					}
					continue;
				}
			}
			catch
			{
				_playerValues.Observe(item, num, num3, null);
			}
		}
	}

	public void Apply(Feature f)
	{
		DisconnectIfExited();
		if (f.UnavailableReason.Length > 0)
		{
			f.Enabled = false;
		}
		else
		{
			if (!Active)
			{
				return;
			}
			if (!IsPlayerFeature(f))
			{
				try
				{
					RealtimeSupport.VerifyCode(Proc, Base, Plan);
					string text = RealtimeSupport.Reason(Pe, Anch, Plan, f);
					if (text.Length > 0)
					{
						throw new InvalidOperationException(text);
					}
					bool flag = false;
					bool flag2 = Proc.Pid != Environment.ProcessId;
					if (flag2)
					{
						Proc.SuspendAll();
					}
					try
					{
						List<(ulong, byte[])> writes = RealtimeSupport.Writes(Pe, Anch, Plan, Base, f);
						if (RealtimeSupport.IsComputed(f) && RealtimeSupport.SupportsImmediate(Anch) && !RealtimeSupport.PlayerReady(this))
						{
							f.ApplyStatus = ((PlayerPtr() == 0L) ? "待进冒险" : "待初始化");
							return;
						}
						flag = RealtimeSupport.AddImmediatePlayerWrites(this, f, writes);
						if (RealtimeSupport.IsComputed(f) && RealtimeSupport.SupportsImmediate(Anch) && !flag)
						{
							throw new InvalidOperationException("当前属性未能同步，拒绝只写控制值");
						}
						RealtimeSupport.WriteChecked(Proc, writes);
					}
					finally
					{
						if (flag2)
						{
							Proc.ResumeAll();
						}
					}
					string applyStatus;
					if (RealtimeSupport.IsComputed(f) && !flag)
					{
						applyStatus = "重算模式";
					}
					else
					{
						string text2;
						if (!f.Enabled)
						{
							text2 = "已恢复";
						}
						else
						{
							FeatureKind kind = f.Kind;
							bool flag3 = ((kind == FeatureKind.LeechTable || kind == FeatureKind.RacialGold) ? true : false);
							text2 = (flag3 ? "下局生效" : (flag ? "即时写入" : "已写入"));
						}
						applyStatus = text2;
					}
					f.ApplyStatus = applyStatus;
					return;
				}
				catch (Exception ex)
				{
					f.Enabled = false;
					f.ApplyStatus = "写入失败";
					f.UnavailableReason = ex.Message + "；修复后重新连接游戏";
					throw;
				}
			}
			ApplyPlayerValue(f);
		}
	}

	public void ApplyAllFeatures()
	{
		foreach (Feature feature in Features)
		{
			try
			{
				Apply(feature);
			}
			catch (Exception ex)
			{
				feature.Enabled = false;
				feature.UnavailableReason = ex.Message;
			}
		}
	}

	public float ReadFeature(string key)
	{
		return Proc.ReadFloat(Base + Plan.CbRva[key]);
	}

	public bool DisconnectIfExited()
	{
		if (!Active || (Proc != null && !Proc.HasExited))
		{
			return false;
		}
		Shutdown();
		return true;
	}

	public void Shutdown()
	{
		if (CaptureHookInstalled && Proc != null && Base != 0L)
		{
			try
			{
				Proc.WriteCode(_captureHookAddr, _captureOriginal);
				Proc.FlushCode();
			}
			catch
			{
			}
		}
		CaptureHookInstalled = false;
		DegradedMode = false;
		Active = false;
		PlayerAddress = 0uL;
		PlayerReadStatus = "";
		Base = 0uL;
		foreach (Feature feature in Features)
		{
			_playerValues.Reset(feature);
			feature.LiveText = "";
			feature.ApplyStatus = "待连接";
		}
		Proc?.Dispose();
		Proc = null;
	}
}
