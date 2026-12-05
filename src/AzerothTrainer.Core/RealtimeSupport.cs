using System;
using System.Collections.Generic;
using System.Linq;

namespace AzerothTrainer.Core;

public static class RealtimeSupport
{
	public static bool SupportsImmediate(Anchors.AnchorResult a)
	{
		if (a.RealtimeRevision == 4 && a.CurrentHpDisp > 0 && a.Fields.ContainsKey("speed") && a.Fields.ContainsKey("maxhp"))
		{
			return a.RealtimeBodyBytes.Length != 0;
		}
		return false;
	}

	public static bool IsComputed(Feature f)
	{
		if (((ReadOnlySpan<string>)CaveGen.CbNames).Contains(f.Key))
		{
			return f.Key != "talxp";
		}
		return false;
	}

	public static bool PlayerReady(GameSession s)
	{
		ulong num = s.PlayerPtr();
		if (num != 0L)
		{
			return BitConverter.ToUInt64(s.Proc.Read(s.Base + s.Plan.CaveRva + 1544, 8)) == num;
		}
		return false;
	}

	public static byte[] Data(PeImage pe, uint rva, int count)
	{
		foreach (var item in pe.Sections.Where<(string, uint, uint, uint, uint)>(delegate((string Name, uint Va, uint VSize, uint Raw, uint RSize) s)
		{
			var (text, _, _, _, _) = s;
			return (text == ".rdata" || text == ".data") ? true : false;
		}))
		{
			if (rva >= item.Item2 && (ulong)((long)rva + (long)(uint)count) <= (ulong)((long)item.Item2 + (long)item.Item5) && (ulong)((long)item.Item4 + (long)(rva - item.Item2) + (uint)count) <= (ulong)pe.Data.Length)
			{
				return pe.Data.AsSpan((int)(item.Item4 + rva - item.Item2), count).ToArray();
			}
		}
		throw new InvalidOperationException("数据表地址或长度未通过校验");
	}

	public static byte[] LeechOriginal(PeImage pe, uint table, int index)
	{
		byte[] array = Data(pe, table, 1296);
		int[] array2 = new int[9] { 1, 2, 3, 4, 5, 7, 8, 9, 11 };
		for (int i = 0; i < 9; i++)
		{
			float num = BitConverter.ToSingle(array, i * 144 + 136);
			if (array[i * 144 + 140] != array2[i] || !float.IsFinite(num) || num < 0f || num > 1f)
			{
				throw new InvalidOperationException("职业表布局或吸血原值未确认");
			}
		}
		return array.AsSpan(index * 144 + 136, 4).ToArray();
	}

	public static void ValidateRaces(PeImage pe, uint table)
	{
		byte[] value = Data(pe, table, 704);
		for (int i = 0; i < 8; i++)
		{
			int num = i * 88;
			if (BitConverter.ToUInt32(value, num + 80) != (uint)(i + 1))
			{
				throw new InvalidOperationException("种族表 ID 或步长未确认");
			}
			ulong num2 = BitConverter.ToUInt64(value, num + 32);
			ulong num3 = BitConverter.ToUInt64(value, num + 40);
			bool flag = ((num3 < 1 || num3 > 4) ? true : false);
			if (flag || num2 < pe.ImageBase || num2 - pe.ImageBase > uint.MaxValue)
			{
				throw new InvalidOperationException("种族被动切片未确认");
			}
			Data(pe, (uint)(num2 - pe.ImageBase), (int)num3 * 8);
		}
	}

	public static string Reason(PeImage pe, Anchors.AnchorResult a, CaveGen.Plan p, Feature f)
	{
		try
		{
			if (a.RealtimeFailures.TryGetValue(f.Key, out string value))
			{
				return value;
			}
			if (f.Key == "crit" && (a.CritStore == 0 || a.CritDisp == 0 || a.CritMode != "additive"))
			{
				return "RT07/暴击：命名字段及成对写回证据未确认";
			}
			switch (f.Kind)
			{
			case FeatureKind.DropTable:
				DropTableLocator.ReadOriginal(pe, a.DropTable);
				break;
			case FeatureKind.RarityTable:
			{
				byte[] value2 = Data(pe, a.RarityTable, 24);
				for (int i = 0; i < 6; i++)
				{
					if (!float.IsFinite(BitConverter.ToSingle(value2, i * 4)) || BitConverter.ToSingle(value2, i * 4) <= 0f)
					{
						return "稀有度表原值无效";
					}
				}
				break;
			}
			case FeatureKind.LeechTable:
				LeechOriginal(pe, a.ClassTable, 0);
				break;
			case FeatureKind.RacialGold:
				ValidateRaces(pe, a.RaceTable);
				break;
			case FeatureKind.JewelryGold:
				Data(pe, a.JewelryGoldValue, 4);
				break;
			case FeatureKind.Haste:
				if (a.HasteStore == 0 || !p.Patches.Any<(uint, byte[], string)>(((uint Rva, byte[] Bytes, string What) x) => x.Rva == a.HasteStore))
				{
					return "急速识别失败：1/(1+加成) 倒数计算链及最终写回未唯一确认，本项不可用";
				}
				break;
			default:
			{
				if (!p.CbRva.ContainsKey(f.Key))
				{
					return "控制块缺少此功能";
				}
				FeatureKind kind = f.Kind;
				bool flag = (uint)kind <= 1u;
				if (flag && !a.Fields.ContainsKey(f.Key))
				{
					return "属性写回字段未确认";
				}
				switch (f.Key)
				{
				case "pickup":
				case "xp":
				case "echo":
				case "targets":
					flag = true;
					break;
				default:
					flag = false;
					break;
				}
				if (flag && !p.StoreBlocks.ContainsKey(f.Key))
				{
					return "属性独立写回钩未确认";
				}
				break;
			}
			}
			return "";
		}
		catch (Exception ex) when (((ex is InvalidOperationException || ex is ArgumentException || ex is IndexOutOfRangeException) ? 1 : 0) != 0)
		{
			return ex.Message;
		}
	}

	public static void VerifyCode(ProcMem proc, ulong image, CaveGen.Plan plan)
	{
		if (plan.RealtimeBodyExpected.Length == 0 || !((ReadOnlySpan<byte>)proc.Read(image + plan.Anchors.RealtimeBodyStart, plan.RealtimeBodyExpected.Length)).SequenceEqual((ReadOnlySpan<byte>)plan.RealtimeBodyExpected))
		{
			throw new InvalidOperationException("实时计算函数的指令证据已变化，请关闭游戏后重新启动；未继续写入");
		}
		foreach (RealtimeNames.Evidence item in plan.Anchors.RealtimeNameEvidence)
		{
			if (!((ReadOnlySpan<byte>)proc.Read(image + item.Rva, item.Bytes.Length)).SequenceEqual((ReadOnlySpan<byte>)item.Bytes))
			{
				throw new InvalidOperationException($"属性命名证据 RVA {item.Rva:X} 已变化，请重启游戏；未继续写入");
			}
		}
		foreach (var patch2 in plan.Patches)
		{
			(uint Rva, byte[] Bytes, string What) patch = patch2;
			if (patch.Rva == plan.CaveRva)
			{
				Verify(0, 320);
				Verify(384, 8);
				Verify(416, 352);
				Verify(1600, 1216);
				Verify(2816, 64);
			}
			else if (!((ReadOnlySpan<byte>)proc.Read(image + patch.Rva, patch.Bytes.Length)).SequenceEqual((ReadOnlySpan<byte>)patch.Bytes))
			{
				throw new InvalidOperationException(patch.What + "不在预期位置，请关闭游戏后重新启动");
			}
			void Verify(int off, int len)
			{
				if (!((ReadOnlySpan<byte>)proc.Read(image + patch.Rva + (uint)off, len)).SequenceEqual((ReadOnlySpan<byte>)patch.Bytes.AsSpan(off, len).ToArray()))
				{
					throw new InvalidOperationException("代码洞与当前修改器不匹配，请关闭游戏后重新启动");
				}
			}
		}
	}

	public static bool AddImmediatePlayerWrites(GameSession session, Feature f, List<(ulong Address, byte[] Bytes)> writes)
	{
		Anchors.AnchorResult anch = session.Anch;
		CaveGen.Plan plan = session.Plan;
		ProcMem proc = session.Proc;
		ulong num = session.Base;
		if (!plan.CbRva.ContainsKey(f.Key) || f.Key == "talxp")
		{
			return false;
		}
		if (!SupportsImmediate(anch))
		{
			return false;
		}
		ulong num2 = session.PlayerPtr();
		if (num2 == 0L || BitConverter.ToUInt64(proc.Read(num + plan.CaveRva + 1544, 8)) != num2)
		{
			return false;
		}
		float num3 = proc.ReadFloat(num + plan.CbRva[f.Key]);
		float num4 = ((f.Kind == FeatureKind.Haste) ? GameSession.HasteCb(f.CurrentWrite) : f.CurrentWrite);
		string key = f.Key;
		if ((key == "speed" || key == "speedcap") ? true : false)
		{
			float num5 = proc.ReadFloat(num + plan.CaveRva + 1536);
			float num6 = ((f.Key == "speed") ? num4 : proc.ReadFloat(num + plan.CbRva["speed"]));
			float val = ((f.Key == "speedcap") ? num4 : proc.ReadFloat(num + plan.CbRva["speedcap"]));
			float num7 = Math.Min(num5 + num6, val);
			if (!float.IsFinite(num7) || num7 < 0f || num7 > 100f)
			{
				throw new InvalidOperationException("当前速度数据异常");
			}
			writes.Add((num2 + (uint)anch.SpeedDisp, BitConverter.GetBytes(num7)));
			return true;
		}
		key = f.Key;
		Anchors.FieldStore value;
		int num8 = ((key == "haste") ? anch.HasteDisp : ((!(key == "crit")) ? (anch.Fields.TryGetValue(f.Key, out value) ? value.Disp : 0) : anch.CritDisp));
		int num9 = num8;
		if (num9 <= 0)
		{
			return false;
		}
		if (f.Kind == FeatureKind.IntAdd)
		{
			int num10 = proc.ReadInt(num2 + (uint)num9);
			int num11 = proc.ReadInt(num + plan.CbRva[f.Key]);
			int num12 = checked(num10 + (f.Enabled ? ((int)f.Value) : 0) - num11);
			if (num12 < 0 || num12 > 10000)
			{
				throw new InvalidOperationException("当前目标数数据异常");
			}
			writes.Add((num2 + (uint)num9, BitConverter.GetBytes(num12)));
			return true;
		}
		float num13 = proc.ReadFloat(num2 + (uint)num9);
		float num14 = ((f.Kind == FeatureKind.Haste) ? (num13 / num3 * num4) : (num13 + num4 - num3));
		if (!float.IsFinite(num13) || !float.IsFinite(num14) || Math.Abs(num14) > 1000000f || (f.Kind == FeatureKind.Haste && (num3 <= 0f || num14 <= 0f)) || (f.Key == "maxhp" && num14 <= 0f))
		{
			throw new InvalidOperationException("当前属性数据异常，未即时写入");
		}
		if (f.Key == "maxhp")
		{
			if (anch.CurrentHpDisp <= 0)
			{
				throw new InvalidOperationException("当前生命字段未通过指令验证");
			}
			float num15 = proc.ReadFloat(num2 + (uint)anch.CurrentHpDisp);
			if (!float.IsFinite(num15) || num15 < 0f || num15 > num13 + 0.01f)
			{
				throw new InvalidOperationException("当前生命数据异常");
			}
			writes.Add((num2 + (uint)anch.CurrentHpDisp, BitConverter.GetBytes(Math.Clamp(num15 + num14 - num13, 0f, num14))));
		}
		writes.Add((num2 + (uint)num9, BitConverter.GetBytes(num14)));
		return true;
	}

	public static void WriteChecked(ProcMem proc, IReadOnlyList<(ulong Address, byte[] Bytes)> writes)
	{
		(ulong, byte[])[] array = writes.Select<(ulong, byte[]), (ulong, byte[])>(((ulong Address, byte[] Bytes) w) => (Address: w.Address, Bytes: proc.Read(w.Address, w.Bytes.Length))).ToArray();
		int num = 0;
		try
		{
			foreach (var write in writes)
			{
				num++;
				proc.Write(write.Address, write.Bytes);
				if (!((ReadOnlySpan<byte>)proc.Read(write.Address, write.Bytes.Length)).SequenceEqual((ReadOnlySpan<byte>)write.Bytes))
				{
					throw new InvalidOperationException("写入后的回读不一致");
				}
			}
		}
		catch (Exception ex)
		{
			bool flag = true;
			for (int num2 = num - 1; num2 >= 0; num2--)
			{
				try
				{
					proc.Write(array[num2].Item1, array[num2].Item2);
				}
				catch
				{
					flag = false;
				}
			}
			throw new InvalidOperationException(flag ? ("本项写入失败，已回退：" + ex.Message) : ("本项写入失败且回退不完整，请退出游戏：" + ex.Message), ex);
		}
	}

	public static List<(ulong Address, byte[] Bytes)> Writes(PeImage pe, Anchors.AnchorResult a, CaveGen.Plan p, ulong image, Feature f)
	{
		if (f.Enabled && (!float.IsFinite(f.Value) || f.Value < f.Min || f.Value > f.Max))
		{
			throw new InvalidOperationException("设定值超出本项范围");
		}
		List<(ulong, byte[])> list = new List<(ulong, byte[])>();
		switch (f.Kind)
		{
		case FeatureKind.DropTable:
		{
			byte[] array2 = DropTableLocator.ReadOriginal(pe, a.DropTable);
			if (f.Enabled)
			{
				for (int l = 0; l < 6; l++)
				{
					BitConverter.GetBytes(f.Value).CopyTo(array2, l * 4);
				}
			}
			list.Add((image + a.DropTable, array2));
			break;
		}
		case FeatureKind.RarityTable:
		{
			byte[] array = Data(pe, a.RarityTable, 24);
			if (f.Enabled)
			{
				for (int k = 0; k < 6; k++)
				{
					BitConverter.GetBytes(BitConverter.ToSingle(array, k * 4) * f.Value).CopyTo(array, k * 4);
				}
			}
			list.Add((image + a.RarityTable, array));
			break;
		}
		case FeatureKind.LeechTable:
		{
			for (int j = 0; j < 9; j++)
			{
				list.Add((image + a.ClassTable + (uint)(j * 144 + 136), f.Enabled ? BitConverter.GetBytes(f.Value) : LeechOriginal(pe, a.ClassTable, j)));
			}
			break;
		}
		case FeatureKind.RacialGold:
		{
			ValidateRaces(pe, a.RaceTable);
			for (int i = 0; i < 8; i++)
			{
				uint num = a.RaceTable + (uint)(i * 88);
				ulong num2 = pe.U64(num + 32);
				ulong num3 = pe.U64(num + 40);
				ulong num4 = image + p.CaveRva + 768 + (uint)(i * 64);
				if (f.Enabled)
				{
					byte[] item2 = Data(pe, (uint)(num2 - pe.ImageBase), (int)num3 * 8).Concat(BitConverter.GetBytes(9u)).Concat(BitConverter.GetBytes(f.Value)).ToArray();
					list.Add((num4, item2));
				}
				list.Add((image + num + 32, BitConverter.GetBytes(f.Enabled ? num4 : (image + (num2 - pe.ImageBase))).Concat(BitConverter.GetBytes(f.Enabled ? (num3 + 1) : num3)).ToArray()));
			}
			break;
		}
		case FeatureKind.JewelryGold:
			list.Add((image + a.JewelryGoldValue, f.Enabled ? BitConverter.GetBytes(f.Value) : Data(pe, a.JewelryGoldValue, 4)));
			break;
		default:
		{
			byte[] item = ((f.Kind == FeatureKind.IntAdd) ? BitConverter.GetBytes(f.Enabled ? ((int)f.Value) : 0) : BitConverter.GetBytes((f.Kind == FeatureKind.Haste) ? GameSession.HasteCb(f.CurrentWrite) : f.CurrentWrite));
			list.Add((image + p.CbRva[f.Key], item));
			break;
		}
		}
		return list;
	}
}
