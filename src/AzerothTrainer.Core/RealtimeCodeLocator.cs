using System;
using System.Collections.Generic;
using System.Linq;
using Iced.Intel;

namespace AzerothTrainer.Core;

public static class RealtimeCodeLocator
{
	public sealed record Body(uint Start, uint End, Instruction[] Code);

	public const int Revision = 4;

	private static readonly (string Key, int Cb, string Name)[] Secondary = new(string, int, string)[9]
	{
		("pickup", 6, "pick"),
		("xp", 4, "xp"),
		("armor", 3, "arm"),
		("regen", 7, "reg"),
		("area", 8, "area"),
		("luck", 2, "luck"),
		("targets", 10, "cnt"),
		("echo", 5, "echo"),
		("dmg", 9, "dmg")
	};

	public static Body? ReadBody(PeImage pe, uint site)
	{
		string reason;
		return ReadBody(pe, site, out reason);
	}

	private static Body? ReadBody(PeImage pe, uint site, out string reason)
	{
		reason = "RT02/PE头：不是受支持的 PE32+ 头";
		int num = BitConverter.ToInt32(pe.Data, 60) + 24;
		if (num + 144 > pe.Data.Length || BitConverter.ToUInt16(pe.Data, num) != 523)
		{
			return null;
		}
		reason = "RT02/函数目录：异常目录缺失、未对齐或超出 .pdata";
		uint num2 = BitConverter.ToUInt32(pe.Data, num + 136);
		uint num3 = BitConverter.ToUInt32(pe.Data, num + 140);
		(string, uint, uint, uint, uint) tuple = pe.Sections.FirstOrDefault<(string, uint, uint, uint, uint)>(((string Name, uint Va, uint VSize, uint Raw, uint RSize) s) => s.Name == ".pdata");
		(string, uint, uint, uint, uint) tuple2 = pe.Sections.FirstOrDefault<(string, uint, uint, uint, uint)>(((string Name, uint Va, uint VSize, uint Raw, uint RSize) s) => s.Name == ".text");
		if (num3 == 0 || num3 % 12 != 0 || num2 < tuple.Item2 || (ulong)((long)num2 + (long)num3) > (ulong)((long)tuple.Item2 + (long)tuple.Item5))
		{
			return null;
		}
		int num4 = pe.Rva2Off(num2);
		if (num4 < 0 || (ulong)(num4 + num3) > (ulong)pe.Data.Length)
		{
			return null;
		}
		List<(uint, uint)> list = new List<(uint, uint)>();
		for (int num5 = 0; num5 < num3; num5 += 12)
		{
			uint num6 = BitConverter.ToUInt32(pe.Data, num4 + num5);
			uint num7 = BitConverter.ToUInt32(pe.Data, num4 + num5 + 4);
			if (num6 <= site && site < num7)
			{
				list.Add((num6, num7));
			}
		}
		reason = $"RT02/函数边界：包含种子的函数范围为 {list.Count} 个，要求唯一";
		if (list.Count != 1)
		{
			return null;
		}
		(uint, uint) tuple3 = list[0];
		uint start = tuple3.Item1;
		uint end = tuple3.Item2;
		reason = $"RT02/函数范围：RVA {start:X}..{end:X} 越界或长度不受支持";
		if (start < tuple2.Item2 || end - start > 131072 || end <= start || (ulong)end > (ulong)((long)tuple2.Item2 + (long)Math.Min(tuple2.Item5, tuple2.Item3)))
		{
			return null;
		}
		Decoder decoder = Decoder.Create(64, new ByteArrayCodeReader(pe.Rd(start, (int)(end - start))));
		decoder.IP = start;
		List<Instruction> list2 = new List<Instruction>();
		while (decoder.IP < end)
		{
			decoder.Decode(out var instruction);
			if (instruction.IsInvalid || instruction.NextIP > end)
			{
				reason = $"RT03/解码：RVA {instruction.IP:X} 指令无效或跨越函数边界";
				return null;
			}
			list2.Add(instruction);
		}
		HashSet<ulong> ips = list2.Select((Instruction i) => i.IP).ToHashSet();
		reason = "RT03/指令边界：种子或直接跳转目标不在指令起点";
		if (!ips.Contains(site) || list2.Any(delegate(Instruction i)
		{
			FlowControl flowControl = i.FlowControl;
			bool flag = ((flowControl == FlowControl.UnconditionalBranch || flowControl == FlowControl.ConditionalBranch) ? true : false);
			return flag && i.NearBranchTarget >= start && i.NearBranchTarget < end && !ips.Contains(i.NearBranchTarget);
		}))
		{
			return null;
		}
		reason = "";
		return new Body(start, end, list2.ToArray());
	}

	private static bool Xmm(Register r)
	{
		if (r >= Register.XMM0)
		{
			return r <= Register.XMM15;
		}
		return false;
	}

	private static int X(Register r)
	{
		return (int)(r - 77);
	}

	private static bool Member(Instruction i, int size)
	{
		if (i.MemoryBase == Register.RSI && i.MemoryIndex == Register.None && i.MemorySize.GetSize() == size)
		{
			ulong memoryDisplacement = i.MemoryDisplacement64;
			if (memoryDisplacement >= 256 && memoryDisplacement <= 65536)
			{
				return i.MemoryDisplacement64 % 4 == 0;
			}
		}
		return false;
	}

	private static bool Store(Instruction i)
	{
		bool flag = i.Mnemonic == Mnemonic.Movss && i.Op0Kind == OpKind.Memory && i.Op1Kind == OpKind.Register && Xmm(i.Op1Register) && Member(i, 4);
		if (flag)
		{
			int length = i.Length;
			bool flag2 = (uint)(length - 8) <= 1u;
			flag = flag2;
		}
		return flag;
	}

	private static bool Copy(Instruction i)
	{
		Mnemonic mnemonic = i.Mnemonic;
		bool flag = ((mnemonic == Mnemonic.Movaps || mnemonic == Mnemonic.Movss || mnemonic == Mnemonic.Movups) ? true : false);
		if (flag && i.Op0Kind == OpKind.Register && i.Op1Kind == OpKind.Register && Xmm(i.Op0Register))
		{
			return Xmm(i.Op1Register);
		}
		return false;
	}

	private static int Disp(Instruction i)
	{
		return (int)i.MemoryDisplacement64;
	}

	private static bool Writes(Instruction i, Register r)
	{
		return new InstructionInfoFactory().GetInfo(in i).GetUsedRegisters().Any(delegate(UsedRegister x)
		{
			bool flag = x.Register.GetFullRegister() == r.GetFullRegister();
			if (flag)
			{
				OpAccess access = x.Access;
				bool flag2 = (uint)(access - 3) <= 3u;
				flag = flag2;
			}
			return flag;
		});
	}

	private static bool FloatConstant(PeImage pe, Instruction i, float value)
	{
		bool flag = i.IsIPRelativeMemoryOperand && i.IPRelativeMemoryAddress <= uint.MaxValue;
		if (flag)
		{
			string text = pe.SecOf((uint)i.IPRelativeMemoryAddress);
			bool flag2 = ((text == ".data" || text == ".rdata") ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			float? num = pe.F32((uint)i.IPRelativeMemoryAddress);
			if (num.HasValue)
			{
				float valueOrDefault = num.GetValueOrDefault();
				return valueOrDefault == value;
			}
		}
		return false;
	}

	public static Instruction? FollowStore(Instruction[] code, ulong start, Register value, int? wanted = null)
	{
		string reason;
		return FollowStore(code, start, value, wanted, out reason);
	}

	private static Instruction? FollowStore(Instruction[] code, ulong start, Register value, int? wanted, out string reason)
	{
		reason = "";
		Dictionary<ulong, Instruction> dictionary = code.ToDictionary((Instruction instruction2) => instruction2.IP);
		HashSet<ulong> seen = new HashSet<ulong>();
		HashSet<Register> hashSet = new HashSet<Register> { value };
		ulong num = start;
		int num2 = 0;
		while (true)
		{
			if (num2 >= 128 || !dictionary.TryGetValue(num, out var i) || !seen.Add(num))
			{
				break;
			}
			if (Store(i) && hashSet.Contains(i.Op1Register) && (!wanted.HasValue || Disp(i) == wanted))
			{
				Instruction instruction = code.FirstOrDefault(delegate(Instruction b)
				{
					FlowControl flowControl = b.FlowControl;
					bool flag2 = ((flowControl == FlowControl.UnconditionalBranch || flowControl == FlowControl.ConditionalBranch) ? true : false);
					return flag2 && b.NearBranchTarget != start && seen.Contains(b.NearBranchTarget) && !seen.Contains(b.IP);
				});
				if (instruction.Length > 0)
				{
					reason = $"RVA {instruction.IP:X} 的另一入口可绕过数值来源";
					return null;
				}
				return i;
			}
			if (i.FlowControl == FlowControl.UnconditionalBranch)
			{
				num = i.NearBranchTarget;
			}
			else
			{
				if (i.FlowControl != FlowControl.Next || Writes(i, Register.RSI))
				{
					reason = $"RVA {i.IP:X} 路径被 {i.FlowControl} 或玩家基址改写阻断：{i}";
					return null;
				}
				bool flag = Copy(i) && hashSet.Contains(i.Op1Register);
				hashSet.RemoveWhere((Register r) => Writes(i, r));
				if (flag)
				{
					hashSet.Add(i.Op0Register);
				}
				if (hashSet.Count == 0)
				{
					reason = $"RVA {i.IP:X} 数值来源被覆盖：{i}";
					return null;
				}
				num = i.NextIP;
			}
			num2++;
		}
		reason = $"RVA {num:X} 已超出指令范围、形成循环或超过 128 步追踪上限";
		return null;
	}

	private static Instruction? Definition(Instruction[] code, int before, Register r, int limit = 80)
	{
		for (int num = before - 1; num >= Math.Max(0, before - limit); num--)
		{
			Instruction instruction = code[num];
			if (instruction.FlowControl != FlowControl.Next)
			{
				return null;
			}
			if (Writes(instruction, r))
			{
				return instruction;
			}
		}
		return null;
	}

	private static Register? SourceOfCopy(Instruction[] code, int before, Register r)
	{
		Instruction? instruction = Definition(code, before, r);
		if (instruction.HasValue)
		{
			Instruction valueOrDefault = instruction.GetValueOrDefault();
			if (Copy(valueOrDefault))
			{
				return valueOrDefault.Op1Register;
			}
		}
		return null;
	}

	private static bool IsOne(PeImage pe, Instruction[] code, int before, Register r, int depth = 0)
	{
		if (depth > 8)
		{
			return false;
		}
		Instruction? instruction = Definition(code, before, r);
		if (instruction.HasValue)
		{
			Instruction i = instruction.GetValueOrDefault();
			if (i.Mnemonic == Mnemonic.Movss && i.Op1Kind == OpKind.Memory && FloatConstant(pe, i, 1f))
			{
				return true;
			}
			if (Copy(i))
			{
				return IsOne(pe, code, Array.FindIndex(code, (Instruction c) => c.IP == i.IP), i.Op1Register, depth + 1);
			}
			return false;
		}
		return false;
	}

	private static Anchors.FieldStore Field(Instruction i, string key, int cb)
	{
		return new Anchors.FieldStore
		{
			Key = key,
			CbIdx = cb,
			Site = (uint)i.IP,
			Len = i.Length,
			Reg = (Store(i) ? X(i.Op1Register) : (-1)),
			Disp = Disp(i),
			FromSlot = true
		};
	}

	public static bool Locate(PeImage pe, Anchors.AnchorResult target, uint hint = 0u)
	{
		(string, uint, uint, uint, uint) tuple = pe.Sections.FirstOrDefault<(string, uint, uint, uint, uint)>(((string Name, uint Va, uint VSize, uint Raw, uint RSize) s) => s.Name == ".text");
		IEnumerable<uint> source;
		if (hint == 0)
		{
			source = pe.FindMasked(new int[8] { 243, 15, 93, -1, -1, -1, -1, -1 }, tuple.Item2, tuple.Item2 + Math.Min(tuple.Item5, tuple.Item3)).Concat(pe.FindMasked(new int[9] { 243, 68, 15, 93, -1, -1, -1, -1, -1 }, tuple.Item2, tuple.Item2 + Math.Min(tuple.Item5, tuple.Item3)));
		}
		else
		{
			IEnumerable<uint> enumerable = new uint[1] { hint };
			source = enumerable;
		}
		List<Anchors.AnchorResult> list = new List<Anchors.AnchorResult>();
		Dictionary<uint, Body> dictionary = new Dictionary<uint, Body>();
		RealtimeNames.Result names = RealtimeNames.Read(pe);
		List<(uint Seed, int Stage, string Reason)> list2 = new List<(uint Seed, int Stage, string Reason)>();
		uint[] array = source.Distinct().ToArray();
		uint[] array2 = array;
		foreach (uint seed in array2)
		{
			string reason = "";
			Body body = dictionary.Values.FirstOrDefault((Body b) => seed >= b.Start && seed < b.End) ?? ReadBody(pe, seed, out reason);
			if (body == null)
			{
				list2.Add((seed, 2, reason));
				continue;
			}
			dictionary[body.Start] = body;
			int stage;
			Anchors.AnchorResult anchorResult = Analyze(pe, body, seed, names, out stage, out reason);
			if (anchorResult != null)
			{
				list.Add(anchorResult);
			}
			else
			{
				list2.Add((seed, stage, reason));
			}
		}
		if (list.Count != 1)
		{
			string value = ((array.Length == 0) ? "RT01/种子扫描：.text 内未找到受支持的 minss 编码" : ((list.Count > 1) ? ("RT11/唯一性：多条完整指令链同时通过，RVA " + string.Join(", ", from a in list.Take(4)
				select a.MainHook.ToString("X"))) : ("以下为校验进度最深的失败候选（不是已确认的属性地址）：\r\n" + string.Join("\r\n", from f in (from f in list2
					orderby f.Stage descending, f.Seed
					select f).Take(3)
				select $"RVA {f.Seed:X} · {f.Reason}"))));
			target.Errors.Add($"实时定位失败：种子 {array.Length}，完整候选 {list.Count}。\r\n{value}\r\n游戏 SHA256：{pe.Sha256}\r\n未安装补丁。可用“收集诊断.cmd”导出完整报告。");
			return false;
		}
		Anchors.AnchorResult anchorResult2 = list[0];
		target.StoreStart = anchorResult2.StoreStart;
		target.MainHook = anchorResult2.MainHook;
		target.MainHookLen = anchorResult2.MainHookLen;
		target.Shape = 3;
		target.SpeedReg = anchorResult2.SpeedReg;
		target.SpeedDisp = anchorResult2.SpeedDisp;
		target.SpeedCapOfficial = anchorResult2.SpeedCapOfficial;
		target.MaxHpHook = anchorResult2.MaxHpHook;
		target.MaxHpHookLen = anchorResult2.MaxHpHookLen;
		target.MaxHpReg = anchorResult2.MaxHpReg;
		target.MaxHpAddReg = anchorResult2.MaxHpAddReg;
		target.MaxHpDisp = anchorResult2.MaxHpDisp;
		target.MaxHpClampReg = anchorResult2.MaxHpClampReg;
		target.HasteDisp = anchorResult2.HasteDisp;
		target.HasteReg = anchorResult2.HasteReg;
		target.HasteStore = anchorResult2.HasteStore;
		target.HasteStoreLen = anchorResult2.HasteStoreLen;
		target.CurrentHpDisp = anchorResult2.CurrentHpDisp;
		target.CritDisp = anchorResult2.CritDisp;
		target.Fields = anchorResult2.Fields;
		target.CritMode = "additive";
		target.CritStore = anchorResult2.CritStore;
		target.CritStoreReg = anchorResult2.CritStoreReg;
		target.CritStoreLen = anchorResult2.CritStoreLen;
		target.RealtimeFailures = anchorResult2.RealtimeFailures;
		target.RealtimeNameEvidence = anchorResult2.RealtimeNameEvidence;
		target.RealtimeBodyStart = anchorResult2.RealtimeBodyStart;
		target.RealtimeBodyEnd = anchorResult2.RealtimeBodyEnd;
		target.RealtimeBodyBytes = pe.Rd(anchorResult2.RealtimeBodyStart, checked((int)(anchorResult2.RealtimeBodyEnd - anchorResult2.RealtimeBodyStart)));
		target.RealtimeRevision = 4;
		return true;
	}

	private static Anchors.AnchorResult? Analyze(PeImage pe, Body body, uint seed, RealtimeNames.Result names, out int stage, out string reason)
	{
		stage = 3;
		reason = "RT03/种子边界：种子不是解码后的指令起点";
		Instruction[] code = body.Code;
		int num = Array.FindIndex(code, (Instruction instruction7) => instruction7.IP == seed);
		if (num < 0)
		{
			return null;
		}
		Instruction min = code[num];
		stage = 4;
		reason = "RT04/限速指令：操作数、长度或常量区不受支持";
		bool flag = min.Mnemonic != Mnemonic.Minss || !Xmm(min.Op0Register) || !min.IsIPRelativeMemoryOperand;
		if (!flag)
		{
			int length = min.Length;
			bool flag2 = (uint)(length - 8) <= 1u;
			flag = !flag2;
		}
		bool flag3 = flag || min.IPRelativeMemoryAddress > uint.MaxValue;
		if (!flag3)
		{
			string text = pe.SecOf((uint)min.IPRelativeMemoryAddress);
			bool flag2 = ((text == ".data" || text == ".rdata") ? true : false);
			flag3 = !flag2;
		}
		if (flag3)
		{
			return null;
		}
		float num2 = pe.F32((uint)min.IPRelativeMemoryAddress) ?? float.NaN;
		reason = $"RT04/限速常量：读到 {num2}，要求有限且 0.5 < 值 < 20";
		if (!float.IsFinite(num2) || num2 <= 0.5f || num2 >= 20f)
		{
			return null;
		}
		stage = 5;
		string reason2;
		Instruction? instruction = FollowStore(code, min.NextIP, min.Op0Register, null, out reason2);
		reason = $"RT05/移速写回：从 RVA {min.NextIP:X}、{min.Op0Register} 追踪失败；{reason2}";
		if (instruction.HasValue)
		{
			Instruction sp = instruction.GetValueOrDefault();
			int num3 = 0;
			int num4 = 0;
			int num5 = 0;
			List<(Instruction, Register, Instruction, int, int)> list = new List<(Instruction, Register, Instruction, int, int)>();
			for (int num6 = 0; num6 < num; num6++)
			{
				Instruction instruction2 = code[num6];
				flag3 = instruction2.IP + 1280 < min.IP || instruction2.Mnemonic != Mnemonic.Subss || instruction2.Op0Kind != OpKind.Register || !Member(instruction2, 4);
				if (!flag3)
				{
					int length = instruction2.Length;
					flag = (uint)(length - 8) <= 1u;
					flag3 = !flag;
				}
				if (flag3)
				{
					continue;
				}
				num3++;
				Register? register = SourceOfCopy(code, num6, instruction2.Op0Register);
				if (!register.HasValue || register == instruction2.Op0Register)
				{
					continue;
				}
				num4++;
				Instruction? instruction3 = FollowStore(code, instruction2.NextIP, register.Value, Disp(instruction2));
				if (!instruction3.HasValue)
				{
					continue;
				}
				Instruction valueOrDefault = instruction3.GetValueOrDefault();
				if (valueOrDefault.IP < min.IP)
				{
					num5++;
					int clamp;
					int num7 = FindCurrentHp(code, instruction2, register.Value, sp.IP, out clamp);
					if (num7 > 0 && num7 != Disp(valueOrDefault))
					{
						list.Add((instruction2, register.Value, valueOrDefault, num7, clamp));
					}
				}
			}
			stage = 6;
			reason = $"RT06/生命链：差值候选 {num3} → 来源复制 {num4} → 上限写回 {num5} → 当前生命补差/钳制 {list.Count}，最终要求唯一";
			if (list.Count != 1)
			{
				return null;
			}
			(Instruction Sub, Register Source, Instruction Store, int Current, int Clamp) hp = list[0];
			List<Instruction> list2 = new List<Instruction>();
			for (int num8 = 0; num8 < num; num8++)
			{
				Instruction instruction4 = code[num8];
				if (instruction4.IP + 1280 < min.IP || instruction4.Mnemonic != Mnemonic.Divss || instruction4.Op1Kind != OpKind.Register || !IsOne(pe, code, num8, instruction4.Op0Register))
				{
					continue;
				}
				Instruction? instruction5 = Definition(code, num8, instruction4.Op1Register);
				if (!instruction5.HasValue)
				{
					continue;
				}
				Instruction add = instruction5.GetValueOrDefault();
				if (add.Mnemonic != Mnemonic.Addss || add.Op1Kind != OpKind.Register || !IsOne(pe, code, Array.FindIndex(code, (Instruction instruction7) => instruction7.IP == add.IP), add.Op1Register))
				{
					continue;
				}
				Instruction? instruction6 = FollowStore(code, instruction4.NextIP, instruction4.Op0Register);
				if (instruction6.HasValue)
				{
					Instruction valueOrDefault2 = instruction6.GetValueOrDefault();
					if (valueOrDefault2.IP > hp.Store.IP && valueOrDefault2.IP < min.IP && Disp(valueOrDefault2) != Disp(hp.Store))
					{
						list2.Add(valueOrDefault2);
					}
				}
			}
			Instruction i = ((list2.Count == 1) ? list2[0] : default(Instruction));
			Instruction[] array = code.Where((Instruction i2) => i2.IP > hp.Store.IP && i2.IP < min.IP && i2.Mnemonic == Mnemonic.Movlps && i2.Op0Kind == OpKind.Memory && Member(i2, 8)).ToArray();
			stage = 7;
			reason = $"RT07/暴击成对写回：生命写回与限速之间找到 {array.Length} 个支持的 movlps，要求唯一";
			Anchors.AnchorResult anchorResult = new Anchors.AnchorResult
			{
				Shape = 3,
				MainHook = seed,
				MainHookLen = min.Length,
				StoreStart = (uint)sp.IP,
				SpeedReg = X(min.Op0Register),
				SpeedDisp = Disp(sp),
				SpeedCapOfficial = num2,
				MaxHpHook = (uint)hp.Sub.IP,
				MaxHpHookLen = hp.Sub.Length,
				MaxHpReg = X(hp.Sub.Op0Register),
				MaxHpAddReg = X(hp.Source),
				MaxHpClampReg = hp.Clamp,
				MaxHpDisp = Disp(hp.Store),
				CurrentHpDisp = hp.Current,
				HasteDisp = ((i.Length > 0) ? Disp(i) : 0),
				HasteReg = ((i.Length > 0) ? X(i.Op1Register) : (-1)),
				HasteStore = (uint)i.IP,
				HasteStoreLen = i.Length,
				RealtimeBodyStart = body.Start,
				RealtimeBodyEnd = body.End,
				RealtimeRevision = 4
			};
			anchorResult.Fields["speed"] = Field(sp, "speed", 0);
			anchorResult.Fields["maxhp"] = Field(hp.Store, "maxhp", 13);
			bool flag4 = Named("hp", anchorResult.MaxHpDisp) && Named("spd", anchorResult.SpeedDisp) && (anchorResult.HasteDisp == 0 || Named("cd", anchorResult.HasteDisp));
			string text2 = ((names.Reason.Length > 0) ? names.Reason : "RT12/字段交叉验证：面板命名来源与生命/移速/急速计算链不一致");
			if (flag4)
			{
				anchorResult.RealtimeNameEvidence = names.Evidence;
			}
			if (flag4 && array.Length == 1 && Named("crit", Disp(array[0])) && Named("cm", Disp(array[0]) + 4))
			{
				anchorResult.CritDisp = Disp(array[0]);
				anchorResult.CritStore = (uint)array[0].IP;
				anchorResult.CritStoreReg = X(array[0].Op1Register);
				anchorResult.CritStoreLen = array[0].Length;
			}
			else
			{
				anchorResult.RealtimeFailures["crit"] = (flag4 ? "RT07/暴击：命名的暴击/暴伤字段与唯一成对写回不匹配" : text2);
			}
			ulong end = code.FirstOrDefault((Instruction i2) => i2.IP > sp.IP && i2.Mnemonic == Mnemonic.Movss && i2.Op1Kind == OpKind.Memory && Member(i2, 4) && Disp(i2) == hp.Current).IP;
			stage = 8;
			reason = "RT08/写回区边界：未找到后续当前生命读取";
			if (end == 0L)
			{
				return null;
			}
			(string, int, string)[] secondary = Secondary;
			for (int length = 0; length < secondary.Length; length++)
			{
				var (key, cb, text3) = secondary[length];
				if (!flag4)
				{
					anchorResult.RealtimeFailures[key] = text2;
					continue;
				}
				if (!names.Members.TryGetValue(text3, out RealtimeNames.Member named) || named.Integer != (key == "targets"))
				{
					anchorResult.RealtimeFailures[key] = $"RT12/属性类型：{key} ({text3}) 的命名成员或 float32/int32 类型未确认";
					continue;
				}
				Instruction[] array2 = code.Where((Instruction i2) => i2.IP >= hp.Store.IP && i2.IP < end && Disp(i2) == named.Offset && (Store(i2) || (key == "targets" && i2.Mnemonic == Mnemonic.Mov && i2.Op0Kind == OpKind.Memory && i2.Op1Register == Register.EAX && Member(i2, 4) && i2.Length == 6))).ToArray();
				if (array2.Length != 1)
				{
					anchorResult.RealtimeFailures[key] = $"RT09/属性写回：{key} ({text3})，命名成员 +0x{named.Offset:X} 找到 {array2.Length} 个支持的最终写回，要求唯一";
				}
				else
				{
					anchorResult.Fields[key] = Field(array2[0], key, cb);
				}
			}
			ulong lo = hp.Sub.IP;
			ulong hi = Math.Max(end, sp.IP);
			Instruction value = code.FirstOrDefault(delegate(Instruction i2)
			{
				bool flag5 = i2.IP >= lo && i2.IP < hi;
				if (flag5)
				{
					bool flag6 = Writes(i2, Register.RSI);
					if (!flag6)
					{
						FlowControl flowControl = i2.FlowControl;
						bool flag7 = ((flowControl == FlowControl.IndirectBranch || (uint)(flowControl - 5) <= 1u) ? true : false);
						flag6 = flag7;
					}
					flag5 = flag6;
				}
				return flag5;
			});
			stage = 10;
			reason = $"RT10/补丁现场：RVA {value.IP:X} 存在玩家基址 RSI 改写、调用或间接跳转（{value}）";
			if (value.Length > 0)
			{
				return null;
			}
			reason = "";
			return anchorResult;
		}
		return null;
		bool Named(string name, int offset)
		{
			if (names.Members.TryGetValue(name, out RealtimeNames.Member value2) && !value2.Integer)
			{
				return value2.Offset == offset;
			}
			return false;
		}
	}

	private static int FindCurrentHp(Instruction[] c, Instruction sub, Register maximum, ulong speedStore, out int clamp)
	{
		clamp = -1;
		HashSet<int> hashSet = new HashSet<int>();
		foreach (Instruction load in c.Where((Instruction i2) => i2.IP > speedStore && i2.IP < speedStore + 768 && i2.Mnemonic == Mnemonic.Movss && i2.Op1Kind == OpKind.Memory && Member(i2, 4)))
		{
			int num = Array.FindIndex(c, (Instruction instruction2) => instruction2.IP == load.IP);
			Register current = load.Op0Register;
			Instruction[] source = c.Skip(num + 1).Take(12).ToArray();
			Instruction add = source.FirstOrDefault((Instruction instruction2) => instruction2.Mnemonic == Mnemonic.Addss && instruction2.Op0Register == current && instruction2.Op1Register == sub.Op0Register);
			if (add.Length == 0 || source.TakeWhile((Instruction instruction2) => instruction2.IP < add.IP).Any(delegate(Instruction i2)
			{
				bool flag3 = Writes(i2, current);
				if (!flag3)
				{
					FlowControl flowControl2 = i2.FlowControl;
					bool flag4 = (uint)(flowControl2 - 5) <= 1u;
					flag3 = flag4;
				}
				return flag3;
			}))
			{
				continue;
			}
			Instruction? instruction = FollowStore(c, add.NextIP, current, Disp(load));
			if (!instruction.HasValue)
			{
				continue;
			}
			HashSet<Register> hashSet2 = AliasesBefore(c, sub.IP, maximum);
			for (int num2 = Array.FindIndex(c, (Instruction instruction2) => instruction2.IP == sub.IP) + 1; num2 < c.Length && c[num2].IP < load.IP + 256; num2++)
			{
				Instruction i = c[num2];
				if (i.Mnemonic == Mnemonic.Minss && i.Op1Kind == OpKind.Register && hashSet2.Contains(i.Op1Register) && i.IP > instruction.Value.IP)
				{
					int before = Array.FindIndex(c, (Instruction x) => x.IP == i.IP);
					if (SourceOfCopy(c, before, i.Op0Register) == current && ClampWritesBack(c, i, current, Disp(load)))
					{
						hashSet.Add(Disp(load));
						if (i.Op1Register != maximum && AliasesBefore(c, sub.IP, maximum).Contains(i.Op1Register) && !c.Any((Instruction x) => x.IP > sub.IP && x.IP < i.IP && Writes(x, i.Op1Register)))
						{
							clamp = X(i.Op1Register);
						}
					}
					break;
				}
				bool flag = Copy(i) && hashSet2.Contains(i.Op1Register);
				hashSet2.RemoveWhere((Register r) => Writes(i, r));
				if (flag)
				{
					hashSet2.Add(i.Op0Register);
				}
				FlowControl flowControl = i.FlowControl;
				bool flag2 = (uint)(flowControl - 5) <= 1u;
				if (flag2 || Writes(i, Register.RSI))
				{
					break;
				}
			}
		}
		if (hashSet.Count != 1)
		{
			return 0;
		}
		return hashSet.Single();
	}

	private static HashSet<Register> AliasesBefore(Instruction[] code, ulong site, Register value)
	{
		int num = Array.FindIndex(code, (Instruction instruction) => instruction.IP == site);
		int num2 = num;
		while (num2 > 0 && num - num2 < 80 && code[num2 - 1].FlowControl == FlowControl.Next)
		{
			num2--;
		}
		ulong low = code[num2].IP;
		foreach (Instruction item in code.Where(delegate(Instruction instruction)
		{
			FlowControl flowControl = instruction.FlowControl;
			return (flowControl == FlowControl.UnconditionalBranch || flowControl == FlowControl.ConditionalBranch) ? true : false;
		}))
		{
			if (item.NearBranchTarget > low && item.NearBranchTarget < site)
			{
				low = item.NearBranchTarget;
			}
		}
		num2 = Array.FindIndex(code, (Instruction instruction) => instruction.IP == low);
		HashSet<Register> hashSet = new HashSet<Register> { value };
		for (int num3 = num2; num3 < num; num3++)
		{
			Instruction i = code[num3];
			bool flag = Copy(i) && hashSet.Contains(i.Op1Register);
			if (Writes(i, value) && !flag)
			{
				hashSet.Clear();
				hashSet.Add(value);
			}
			else
			{
				hashSet.RemoveWhere((Register r) => Writes(i, r));
			}
			if (flag)
			{
				hashSet.Add(i.Op0Register);
			}
		}
		return hashSet;
	}

	private static bool ClampWritesBack(Instruction[] code, Instruction min, Register current, int field)
	{
		Instruction[] array = new PlayerControlFlow(code).Linear(min.NextIP).Take(7).ToArray();
		if (array.Length != 7)
		{
			return false;
		}
		Instruction i = array[0];
		if (!Copy(i) || i.Op1Register != min.Op0Register)
		{
			return false;
		}
		Register op0Register = i.Op0Register;
		Instruction instruction = array[1];
		if (instruction.Mnemonic != Mnemonic.Cmpss || instruction.Immediate8 != 3 || instruction.Op0Register != op0Register || instruction.Op1Register != min.Op0Register)
		{
			return false;
		}
		Instruction i2 = array[2];
		if (!Copy(i2) || i2.Op1Register != op0Register)
		{
			return false;
		}
		Register op0Register2 = i2.Op0Register;
		if (op0Register != op0Register2 && op0Register != min.Op0Register && op0Register2 != min.Op0Register && RR(array[3], Mnemonic.Andnps, op0Register2, min.Op0Register) && RR(array[4], Mnemonic.Andps, op0Register, current) && RR(array[5], Mnemonic.Orps, op0Register, op0Register2) && Store(array[6]) && array[6].Op1Register == op0Register)
		{
			return Disp(array[6]) == field;
		}
		return false;
		static bool RR(Instruction x, Mnemonic m, Register dst, Register src)
		{
			if (x.Mnemonic == m && x.Op0Kind == OpKind.Register && x.Op1Kind == OpKind.Register && x.Op0Register == dst)
			{
				return x.Op1Register == src;
			}
			return false;
		}
	}
}
