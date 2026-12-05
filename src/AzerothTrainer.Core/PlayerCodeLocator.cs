using System;
using System.Collections.Generic;
using System.Linq;
using Iced.Intel;

namespace AzerothTrainer.Core;

public static class PlayerCodeLocator
{
	public sealed record Proof(uint Rva, byte[] Bytes);

	public sealed record Field(int Offset, string Reason, IReadOnlyList<Proof> Proofs);

	public sealed class Result
	{
		public Dictionary<string, Field> Fields { get; } = new Dictionary<string, Field>();

		public List<string> Diagnostics { get; } = new List<string>();
	}

	private sealed record Body(uint Start, uint End, Instruction[] Code);

	private sealed record Action(Body Body, int Count, int Mode, int Selection, uint Dispatch, int Gold);

	private static readonly int[] ActionSeed = new int[7] { 128, 185, -1, -1, -1, -1, 2 };

	public static Result Locate(PeImage pe, int hp, IReadOnlySet<int>? protectedOffsets = null)
	{
		Result result = new Result();
		string[] array = new string[3] { "gold", "reroll", "banish" };
		int i;
		for (i = 0; i < array.Length; i++)
		{
			string key = array[i];
			result.Fields[key] = new Field(0, "代码关系未确认，可使用备用校准", Array.Empty<Proof>());
		}
		(string Name, uint Va, uint VSize, uint Raw, uint RSize) text = pe.Sections.FirstOrDefault<(string, uint, uint, uint, uint)>(((string Name, uint Va, uint VSize, uint Raw, uint RSize) s) => s.Name == ".text");
		(string, uint, uint, uint, uint) tuple = pe.Sections.FirstOrDefault<(string, uint, uint, uint, uint)>(((string Name, uint Va, uint VSize, uint Raw, uint RSize) s) => s.Name == ".pdata");
		if (text.RSize == 0 || tuple.Item5 == 0)
		{
			return result;
		}
		int num = BitConverter.ToInt32(pe.Data, 60) + 24;
		if (num + 144 > pe.Data.Length || BitConverter.ToUInt16(pe.Data, num) != 523)
		{
			return result;
		}
		uint num2 = BitConverter.ToUInt32(pe.Data, num + 112 + 24);
		uint num3 = BitConverter.ToUInt32(pe.Data, num + 116 + 24);
		int num4 = pe.Rva2Off(num2);
		if (num4 < 0 || num3 % 12 != 0 || num3 > tuple.Item5 || num2 < tuple.Item2 || (ulong)((long)num2 + (long)num3) > (ulong)((long)tuple.Item2 + (long)tuple.Item5) || (ulong)(num4 + num3) > (ulong)pe.Data.Length)
		{
			return result;
		}
		List<(uint Start, uint End)> ranges = new List<(uint, uint)>();
		for (int num5 = 0; num5 < num3; num5 += 12)
		{
			uint num6 = BitConverter.ToUInt32(pe.Data, num4 + num5);
			uint num7 = BitConverter.ToUInt32(pe.Data, num4 + num5 + 4);
			if (num6 >= text.Va && num7 > num6 && num7 - num6 <= 4096 && (ulong)num7 <= (ulong)((long)text.Va + (long)Math.Min(text.RSize, text.VSize)))
			{
				ranges.Add((num6, num7));
			}
		}
		Dictionary<uint, Body> cache = new Dictionary<uint, Body>();
		List<Body> source = Find(ActionSeed);
		Action[] array2 = (from a in source.Select(Reroll)
			where a != null
			select a).Cast<Action>().ToArray();
		Action[] array3 = (from a in source.Select(Banish)
			where a != null
			select a).Cast<Action>().ToArray();
		result.Diagnostics.Add($"重抽处理函数候选={array2.Length}；放逐处理函数候选={array3.Length}");
		if (array2.Length != 1 || array3.Length != 1)
		{
			return result;
		}
		Action action = array2[0];
		Action action2 = array3[0];
		if (action.Mode != action2.Mode || action.Selection != action2.Selection || action.Dispatch != action2.Dispatch || action.Body.Start == action2.Body.Start || pe.SecOf(action.Dispatch) != ".text")
		{
			result.Diagnostics.Add("处理函数的状态字段或选牌入口不一致，拒绝自动定位");
			return result;
		}
		Proof[] proofs = new Proof[2]
		{
			new Proof(action.Body.Start, pe.Rd(action.Body.Start, (int)(action.Body.End - action.Body.Start))),
			new Proof(action2.Body.Start, pe.Rd(action2.Body.Start, (int)(action2.Body.End - action2.Body.Start)))
		};
		Dictionary<string, int> dictionary = new Dictionary<string, int>
		{
			{ "gold", action.Gold },
			{ "reroll", action.Count },
			{ "banish", action2.Count }
		};
		foreach (KeyValuePair<string, int> item in dictionary)
		{
			item.Deconstruct(out var key2, out i);
			string key3 = key2;
			int offset = i;
			bool num8;
			if (protectedOffsets != null)
			{
				if (hp <= 0 || offset < 256 || offset > 65536 || offset % 4 != 0)
				{
					goto IL_0598;
				}
				num8 = !protectedOffsets.Contains(offset);
			}
			else
			{
				num8 = ValidOffset(offset, hp);
			}
			if (num8 && dictionary.Count((KeyValuePair<string, int> p) => p.Value == offset) == 1 && offset != action.Mode && offset != action.Selection)
			{
				result.Fields[key3] = new Field(offset, $"自动定位 · 执行路径交叉验证（RVA {action.Body.Start:X}/{action2.Body.Start:X}）", proofs);
				continue;
			}
			goto IL_0598;
			IL_0598:
			result.Fields[key3] = new Field(0, $"字段 +0x{offset:X} 与已识别属性/状态冲突、越界或重复，拒绝写入", Array.Empty<Proof>());
		}
		return result;
		List<Body> Find(int[] pattern)
		{
			Dictionary<uint, Body> dictionary2 = new Dictionary<uint, Body>();
			foreach (uint hit in pe.FindMasked(pattern, text.Va, text.Va + Math.Min(text.RSize, text.VSize)))
			{
				(uint, uint)[] array4 = ranges.Where(((uint Start, uint End) r) => r.Start <= hit && hit < r.End).ToArray();
				if (array4.Length == 1)
				{
					(uint Start, uint End) range = array4[0];
					if (!cache.TryGetValue(range.Start, out Body value))
					{
						Decoder decoder = Decoder.Create(64, new ByteArrayCodeReader(pe.Rd(range.Start, (int)(range.End - range.Start))));
						decoder.IP = range.Start;
						List<Instruction> list = new List<Instruction>();
						bool flag = true;
						while (decoder.IP < range.End)
						{
							decoder.Decode(out var instruction);
							if (instruction.IsInvalid || instruction.NextIP > range.End)
							{
								flag = false;
								break;
							}
							list.Add(instruction);
						}
						HashSet<ulong> ips = list.Select((Instruction instruction2) => instruction2.IP).ToHashSet();
						if (!flag || list.Any(delegate(Instruction instruction2)
						{
							FlowControl flowControl = instruction2.FlowControl;
							bool flag2 = ((flowControl == FlowControl.UnconditionalBranch || flowControl == FlowControl.ConditionalBranch) ? true : false);
							return flag2 && instruction2.NearBranchTarget >= range.Start && instruction2.NearBranchTarget < range.End && !ips.Contains(instruction2.NearBranchTarget);
						}))
						{
							continue;
						}
						value = new Body(range.Start, range.End, list.ToArray());
						cache[range.Start] = value;
					}
					if (value.Code.Any((Instruction instruction2) => instruction2.IP == hit))
					{
						dictionary2[value.Start] = value;
					}
				}
			}
			return dictionary2.Values.ToList();
		}
	}

	public static bool ValidOffset(int offset, int hp)
	{
		if (hp > 0 && offset >= 256 && offset <= 65536 && offset % 4 == 0)
		{
			if (offset >= hp - 64)
			{
				return offset > hp + 116;
			}
			return true;
		}
		return false;
	}

	private static bool Mem(Instruction i, Register b, int bytes)
	{
		if (i.MemoryBase == b && i.MemoryIndex == Register.None && i.MemorySize.GetSize() == bytes)
		{
			return i.MemoryDisplacement64 <= 65536;
		}
		return false;
	}

	private static int Disp(Instruction i)
	{
		return (int)i.MemoryDisplacement64;
	}

	private static bool RR(Instruction i, Mnemonic m, Register a, Register b)
	{
		if (i.Mnemonic == m && i.Op0Kind == OpKind.Register && i.Op1Kind == OpKind.Register && i.Op0Register == a)
		{
			return i.Op1Register == b;
		}
		return false;
	}

	private static bool Load(Instruction i, Register reg, Register b, int bytes)
	{
		if (i.Mnemonic == Mnemonic.Mov && i.Op0Kind == OpKind.Register && i.Op0Register == reg && i.Op1Kind == OpKind.Memory)
		{
			return Mem(i, b, bytes);
		}
		return false;
	}

	private static bool Store(Instruction i, Register reg, Register b, int bytes)
	{
		if (i.Mnemonic == Mnemonic.Mov && i.Op0Kind == OpKind.Memory && i.Op1Kind == OpKind.Register && i.Op1Register == reg)
		{
			return Mem(i, b, bytes);
		}
		return false;
	}

	private static bool Imm(Instruction i, int op, ulong n)
	{
		bool flag;
		switch (i.GetOpKind(op))
		{
		case OpKind.Immediate8:
		case OpKind.Immediate16:
		case OpKind.Immediate32:
		case OpKind.Immediate8to32:
		case OpKind.Immediate8to64:
		case OpKind.Immediate32to64:
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return i.GetImmediate(op) == n;
		}
		return false;
	}

	private static bool RegImm(Instruction i, Mnemonic m, Register r, ulong n)
	{
		if (i.Mnemonic == m && i.Op0Kind == OpKind.Register && i.Op0Register == r)
		{
			return Imm(i, 1, n);
		}
		return false;
	}

	private static bool Unary(Instruction i, Mnemonic m, Register r)
	{
		if (i.Mnemonic == m && i.Op0Kind == OpKind.Register)
		{
			return i.Op0Register == r;
		}
		return false;
	}

	private static Instruction? Single(IEnumerable<Instruction> code, Func<Instruction, bool> match)
	{
		Instruction[] array = code.Where(match).ToArray();
		if (array.Length != 1)
		{
			return null;
		}
		return array[0];
	}

	private static bool Writes(Instruction i, Register root)
	{
		InstructionInfo info = new InstructionInfoFactory().GetInfo(in i);
		return info.GetUsedRegisters().Any(delegate(UsedRegister r)
		{
			bool flag = r.Register.GetFullRegister() == root;
			if (flag)
			{
				OpAccess access = r.Access;
				bool flag2 = (uint)(access - 3) <= 3u;
				flag = flag2;
			}
			return flag;
		});
	}

	private static (int Mode, int Selection, uint Dispatch)? Context(Body body)
	{
		Instruction[] code = body.Code;
		Instruction? instruction = Single(code, (Instruction i) => i.Mnemonic == Mnemonic.Cmp && i.Op0Kind == OpKind.Memory && Mem(i, Register.RCX, 1) && Imm(i, 1, 2uL));
		Instruction? instruction2 = Single(code, (Instruction i) => i.Mnemonic == Mnemonic.Movzx && i.Op0Register == Register.EBX && i.Op1Kind == OpKind.Memory && Mem(i, Register.RCX, 1));
		(Instruction i, int n)[] tails = (from x in code.Select((Instruction i, int n) => (i: i, n: n))
			where x.i.FlowControl == FlowControl.UnconditionalBranch && (x.i.NearBranchTarget < body.Start || x.i.NearBranchTarget >= body.End)
			select x).ToArray();
		if (!instruction.HasValue || !instruction2.HasValue || tails.Length != 1 || !code.Any((Instruction i) => RegImm(i, Mnemonic.Cmp, Register.BL, 255uL)))
		{
			return null;
		}
		PlayerControlFlow flow = new PlayerControlFlow(code);
		if (!code.Any((Instruction i) => Dispatch(flow, i.IP, (uint)tails[0].i.NearBranchTarget)))
		{
			return null;
		}
		if (Disp(instruction.Value) == Disp(instruction2.Value))
		{
			return null;
		}
		return (Disp(instruction.Value), Disp(instruction2.Value), (uint)tails[0].i.NearBranchTarget);
	}

	private static bool Cleanup(Instruction i)
	{
		bool flag = i.Mnemonic == Mnemonic.Pop && i.Op0Kind == OpKind.Register;
		if (flag)
		{
			bool flag2;
			switch (i.Op0Register)
			{
			case Register.RBX:
			case Register.RBP:
			case Register.RSI:
			case Register.RDI:
			case Register.R12:
			case Register.R13:
			case Register.R14:
			case Register.R15:
				flag2 = true;
				break;
			default:
				flag2 = false;
				break;
			}
			flag = flag2;
		}
		bool flag3 = flag;
		if (!flag3)
		{
			bool flag2 = i.Mnemonic == Mnemonic.Add && i.Op0Register == Register.RSP;
			if (flag2)
			{
				OpKind op1Kind = i.Op1Kind;
				bool flag4 = (uint)(op1Kind - 13) <= 1u;
				flag2 = flag4;
			}
			flag3 = flag2 && (long)i.GetImmediate(1) > 0L;
		}
		return flag3;
	}

	private static bool Zero(Instruction i, Register r)
	{
		if (!RR(i, Mnemonic.Xor, r, r) && !RR(i, Mnemonic.Sub, r, r))
		{
			return RegImm(i, Mnemonic.Mov, r, 0uL);
		}
		return true;
	}

	private static bool MinusOne(Instruction i, Register r)
	{
		if (!Unary(i, Mnemonic.Dec, r) && !RegImm(i, Mnemonic.Sub, r, 1uL) && !RegImm(i, Mnemonic.Add, r, 4294967295uL))
		{
			return RegImm(i, Mnemonic.Add, r, ulong.MaxValue);
		}
		return true;
	}

	private static bool Dispatch(PlayerControlFlow flow, ulong start, uint target)
	{
		bool flag = false;
		bool flag2 = false;
		bool flag3 = false;
		foreach (Instruction item in flow.Linear(start))
		{
			if (RR(item, Mnemonic.Mov, Register.EDX, Register.EBX) && !flag && !flag3)
			{
				flag = true;
				continue;
			}
			if (Zero(item, Register.R8D) && !flag2)
			{
				flag2 = true;
				continue;
			}
			if (Cleanup(item))
			{
				if (item.Mnemonic == Mnemonic.Pop && item.Op0Register == Register.RBX)
				{
					flag3 = true;
				}
				continue;
			}
			return flag && flag2 && item.FlowControl == FlowControl.UnconditionalBranch && item.NearBranchTarget == target;
		}
		return false;
	}

	private static bool Returns(PlayerControlFlow flow, ulong start)
	{
		foreach (Instruction item in flow.Linear(start))
		{
			if (!Cleanup(item))
			{
				return item.Mnemonic == Mnemonic.Ret;
			}
		}
		return false;
	}

	private static Action? Reroll(Body b)
	{
		(int, int, uint)? tuple = Context(b);
		if (!tuple.HasValue)
		{
			return null;
		}
		Instruction[] code = b.Code;
		PlayerControlFlow playerControlFlow = new PlayerControlFlow(code);
		List<(int, ulong, Instruction)> list = new List<(int, ulong, Instruction)>();
		Instruction[] array = code;
		Instruction valueOrDefault2 = default(Instruction);
		for (int i = 0; i < array.Length; i++)
		{
			Instruction load = array[i];
			Register op0Register = load.Op0Register;
			bool flag = ((op0Register == Register.EAX || op0Register == Register.EDX || (uint)(op0Register - 45) <= 3u) ? true : false);
			if (!flag || !Load(load, op0Register, Register.RCX, 4) || !playerControlFlow.UnchangedOnEntry(b.Start, load.IP, ChangesPlayer))
			{
				continue;
			}
			Instruction? instruction = playerControlFlow.Next(load);
			int num2;
			if (instruction.HasValue)
			{
				Instruction valueOrDefault = instruction.GetValueOrDefault();
				if (RR(valueOrDefault, Mnemonic.Test, op0Register, op0Register) || RegImm(valueOrDefault, Mnemonic.Cmp, op0Register, 0uL))
				{
					instruction = playerControlFlow.Next(valueOrDefault);
					int num;
					if (instruction.HasValue)
					{
						valueOrDefault2 = instruction.GetValueOrDefault();
						num = 1;
					}
					else
					{
						num = 0;
					}
					num2 = ((num == 0) ? 1 : 0);
					goto IL_012f;
				}
			}
			num2 = 1;
			goto IL_012f;
			IL_012f:
			flag = (byte)num2 != 0;
			if (!flag)
			{
				Mnemonic mnemonic = valueOrDefault2.Mnemonic;
				bool flag2 = ((mnemonic == Mnemonic.Je || mnemonic == Mnemonic.Jne) ? true : false);
				flag = !flag2;
			}
			if (flag)
			{
				continue;
			}
			ulong ip = ((valueOrDefault2.Mnemonic == Mnemonic.Je) ? valueOrDefault2.NextIP : valueOrDefault2.NearBranchTarget);
			ulong num3 = ((valueOrDefault2.Mnemonic == Mnemonic.Je) ? valueOrDefault2.NearBranchTarget : valueOrDefault2.NextIP);
			instruction = playerControlFlow.At(ip);
			if (!instruction.HasValue)
			{
				continue;
			}
			Instruction valueOrDefault3 = instruction.GetValueOrDefault();
			if (!MinusOne(valueOrDefault3, op0Register))
			{
				continue;
			}
			instruction = playerControlFlow.Next(valueOrDefault3);
			if (!instruction.HasValue)
			{
				continue;
			}
			Instruction valueOrDefault4 = instruction.GetValueOrDefault();
			if (!Store(valueOrDefault4, op0Register, Register.RCX, 4) || Disp(valueOrDefault4) != Disp(load) || !Dispatch(playerControlFlow, valueOrDefault4.NextIP, tuple.Value.Item3))
			{
				continue;
			}
			instruction = playerControlFlow.At(num3);
			if (!instruction.HasValue)
			{
				continue;
			}
			Instruction valueOrDefault5 = instruction.GetValueOrDefault();
			if (Load(valueOrDefault5, Register.R9D, Register.RCX, 4) && Disp(valueOrDefault5) != Disp(load))
			{
				HashSet<ulong> reachable = playerControlFlow.Reachable(num3);
				if (!reachable.Contains(valueOrDefault4.IP) && code.Any((Instruction i3) => reachable.Contains(i3.IP) && RegImm(i3, Mnemonic.Mov, Register.EAX, 3uL)) && code.Any((Instruction i3) => reachable.Contains(i3.IP) && RegImm(i3, Mnemonic.Mov, Register.EDX, 100uL)) && code.Any((Instruction i3) => reachable.Contains(i3.IP) && Unary(i3, Mnemonic.Mul, Register.EDX)) && code.Count((Instruction i3) => i3.Op0Kind == OpKind.Memory && Mem(i3, Register.RCX, 4) && Disp(i3) == Disp(load)) == 1)
				{
					list.Add((Disp(load), num3, valueOrDefault5));
				}
			}
		}
		if (list.Count != 1)
		{
			return null;
		}
		(int Offset, ulong Paid, Instruction History) count = list[0];
		HashSet<ulong> paidReachable = playerControlFlow.Reachable(count.Paid);
		int gold = 0;
		Instruction[] array2 = code.Where((Instruction i3) => Store(i3, Register.EAX, Register.RCX, 4) && Disp(i3) != count.Offset).ToArray();
		if (array2.Length == 1)
		{
			Instruction i2 = array2[0];
			int d = Disp(i2);
			int num4 = 0;
			Instruction valueOrDefault7 = default(Instruction);
			foreach (Instruction item in code.Where((Instruction i3) => paidReachable.Contains(i3.IP) && Load(i3, Register.EAX, Register.RCX, 4) && Disp(i3) == d))
			{
				Instruction? instruction = playerControlFlow.Next(item);
				int num6;
				if (instruction.HasValue)
				{
					Instruction valueOrDefault6 = instruction.GetValueOrDefault();
					if (RR(valueOrDefault6, Mnemonic.Sub, Register.EAX, Register.R8D))
					{
						instruction = playerControlFlow.Next(valueOrDefault6);
						int num5;
						if (instruction.HasValue)
						{
							valueOrDefault7 = instruction.GetValueOrDefault();
							num5 = 1;
						}
						else
						{
							num5 = 0;
						}
						num6 = ((num5 == 0) ? 1 : 0);
						goto IL_043b;
					}
				}
				num6 = 1;
				goto IL_043b;
				IL_043b:
				bool flag = (byte)num6 != 0;
				if (!flag)
				{
					Mnemonic mnemonic = valueOrDefault7.Mnemonic;
					bool flag2 = (uint)(mnemonic - 298) <= 1u;
					flag = !flag2;
				}
				if (!flag)
				{
					ulong ip2 = ((valueOrDefault7.Mnemonic == Mnemonic.Jae) ? valueOrDefault7.NearBranchTarget : valueOrDefault7.NextIP);
					ulong start = ((valueOrDefault7.Mnemonic == Mnemonic.Jae) ? valueOrDefault7.NextIP : valueOrDefault7.NearBranchTarget);
					if (playerControlFlow.At(ip2)?.IP == i2.IP && Returns(playerControlFlow, start))
					{
						num4++;
					}
				}
			}
			if (num4 == 2 && playerControlFlow.UnchangedOnEntry(b.Start, i2.IP, ChangesPlayer))
			{
				Instruction? instruction = playerControlFlow.Next(i2);
				if (instruction.HasValue)
				{
					Instruction valueOrDefault8 = instruction.GetValueOrDefault();
					if (Unary(valueOrDefault8, Mnemonic.Inc, Register.R9D))
					{
						instruction = playerControlFlow.Next(valueOrDefault8);
						if (instruction.HasValue)
						{
							Instruction valueOrDefault9 = instruction.GetValueOrDefault();
							if (Store(valueOrDefault9, Register.R9D, Register.RCX, 4) && Disp(valueOrDefault9) == Disp(count.History))
							{
								gold = d;
							}
						}
					}
				}
			}
		}
		return new Action(b, count.Offset, tuple.Value.Item1, tuple.Value.Item2, tuple.Value.Item3, gold);
		static bool ChangesPlayer(Instruction i3)
		{
			bool flag3 = Writes(i3, Register.RCX);
			if (!flag3)
			{
				FlowControl flowControl = i3.FlowControl;
				bool flag4 = (uint)(flowControl - 5) <= 1u;
				flag3 = flag4;
			}
			return flag3;
		}
	}

	private static Action? Banish(Body b)
	{
		(int Mode, int Selection, uint Dispatch)? ctx = Context(b);
		if (!ctx.HasValue)
		{
			return null;
		}
		Instruction[] code = b.Code;
		PlayerControlFlow flow = new PlayerControlFlow(code);
		Instruction? instruction = Single(code, (Instruction i2) => Load(i2, Register.EDI, Register.RCX, 4));
		Instruction? write = Single(code, (Instruction i2) => Store(i2, Register.EDI, Register.RSI, 4));
		if (!instruction.HasValue || !write.HasValue || Disp(instruction.Value) != Disp(write.Value))
		{
			return null;
		}
		Instruction? instruction2 = Single(code, (Instruction i2) => i2.Mnemonic == Mnemonic.Cmp && i2.Op0Kind == OpKind.Memory && Mem(i2, Register.RCX, 1) && Disp(i2) == ctx.Value.Mode);
		if (instruction2.HasValue)
		{
			Instruction? instruction3 = flow.Next(instruction2.Value);
			if (instruction3.HasValue)
			{
				Instruction valueOrDefault = instruction3.GetValueOrDefault();
				if (Unary(valueOrDefault, Mnemonic.Sete, Register.AL) && flow.Next(valueOrDefault)?.IP == instruction.Value.IP)
				{
					Instruction[] array = flow.Linear(instruction.Value.NextIP).ToArray();
					bool flag = array.Length != 5 || !RR(array[0], Mnemonic.Test, Register.EDI, Register.EDI) || !Unary(array[1], Mnemonic.Setne, Register.R8L) || !RR(array[2], Mnemonic.And, Register.R8L, Register.AL) || !RegImm(array[3], Mnemonic.Cmp, Register.R8L, 1uL);
					if (!flag)
					{
						Mnemonic mnemonic = array[4].Mnemonic;
						bool flag2 = ((mnemonic == Mnemonic.Je || mnemonic == Mnemonic.Jne) ? true : false);
						flag = !flag2;
					}
					if (flag)
					{
						return null;
					}
					Instruction instruction4 = array[4];
					ulong num = ((instruction4.Mnemonic == Mnemonic.Jne) ? instruction4.NextIP : instruction4.NearBranchTarget);
					ulong start = ((instruction4.Mnemonic == Mnemonic.Jne) ? instruction4.NearBranchTarget : instruction4.NextIP);
					if (!Returns(flow, start) || !flow.UnchangedOnEntry(b.Start, instruction.Value.IP, delegate(Instruction i2)
					{
						bool flag5 = Writes(i2, Register.RCX);
						if (!flag5)
						{
							FlowControl flowControl2 = i2.FlowControl;
							bool flag6 = (uint)(flowControl2 - 5) <= 1u;
							flag5 = flag6;
						}
						return flag5;
					}))
					{
						return null;
					}
					Instruction? instruction5 = Single(code, (Instruction i2) => MinusOne(i2, Register.EDI) && flow.Next(i2)?.IP == write.Value.IP);
					if (!instruction5.HasValue)
					{
						return null;
					}
					List<Instruction> list = new List<Instruction>();
					HashSet<ulong> hashSet = new HashSet<ulong>();
					HashSet<int> hashSet2 = new HashSet<int>();
					ulong ip = num;
					bool flag3 = false;
					while (true)
					{
						instruction3 = flow.At(ip);
						if (!instruction3.HasValue)
						{
							break;
						}
						Instruction valueOrDefault2 = instruction3.GetValueOrDefault();
						if (!hashSet.Add(valueOrDefault2.IP))
						{
							break;
						}
						if (valueOrDefault2.IP == instruction5.Value.IP)
						{
							flag3 = true;
							break;
						}
						if (valueOrDefault2.FlowControl == FlowControl.ConditionalBranch)
						{
							if (list.Count == 0)
							{
								return null;
							}
							Instruction i = list[list.Count - 1];
							flag = RegImm(i, Mnemonic.Cmp, Register.BL, 255uL);
							if (flag)
							{
								Mnemonic mnemonic = valueOrDefault2.Mnemonic;
								bool flag2 = ((mnemonic == Mnemonic.Je || mnemonic == Mnemonic.Jne) ? true : false);
								flag = flag2;
							}
							int item;
							bool flag4;
							if (flag)
							{
								item = 1;
								flag4 = valueOrDefault2.Mnemonic == Mnemonic.Je;
							}
							else
							{
								flag = i.Mnemonic == Mnemonic.Cmp && i.Op0Register == Register.RDX && i.Op1Kind == OpKind.Memory && Mem(i, Register.RCX, 8);
								if (flag)
								{
									Mnemonic mnemonic = valueOrDefault2.Mnemonic;
									bool flag2 = (uint)(mnemonic - 298) <= 1u;
									flag = flag2;
								}
								if (flag)
								{
									item = 2;
									flag4 = valueOrDefault2.Mnemonic == Mnemonic.Jae;
								}
								else
								{
									flag = RegImm(i, Mnemonic.Cmp, Register.RAX, ulong.MaxValue);
									if (flag)
									{
										Mnemonic mnemonic = valueOrDefault2.Mnemonic;
										bool flag2 = ((mnemonic == Mnemonic.Je || mnemonic == Mnemonic.Jne) ? true : false);
										flag = flag2;
									}
									if (!flag)
									{
										return null;
									}
									item = 3;
									flag4 = valueOrDefault2.Mnemonic == Mnemonic.Je;
								}
							}
							if (!hashSet2.Add(item) || !Returns(flow, flag4 ? valueOrDefault2.NearBranchTarget : valueOrDefault2.NextIP))
							{
								return null;
							}
							ip = (flag4 ? valueOrDefault2.NextIP : valueOrDefault2.NearBranchTarget);
						}
						else
						{
							FlowControl flowControl = valueOrDefault2.FlowControl;
							if ((flowControl != FlowControl.Next && flowControl != FlowControl.Call) || 1 == 0)
							{
								return null;
							}
							ip = valueOrDefault2.NextIP;
						}
						list.Add(valueOrDefault2);
					}
					if (!flag3 || hashSet2.Count != 3)
					{
						return null;
					}
					if (list.Count((Instruction i2) => RR(i2, Mnemonic.Mov, Register.RSI, Register.RCX)) != 1 || !list.Any((Instruction i2) => RR(i2, Mnemonic.Mov, Register.RDX, Register.RSI)) || list.Count((Instruction instruction6) => instruction6.FlowControl == FlowControl.Call) != 1 || !list.Any((Instruction i2) => RegImm(i2, Mnemonic.Cmp, Register.RAX, ulong.MaxValue)))
					{
						return null;
					}
					if (list.Any((Instruction i2) => Writes(i2, Register.RDI)) || list.Any((Instruction i2) => Writes(i2, Register.RSI) && !RR(i2, Mnemonic.Mov, Register.RSI, Register.RCX)))
					{
						return null;
					}
					HashSet<ulong> reachable = flow.Reachable(write.Value.NextIP);
					Instruction[] source = code.Where((Instruction instruction6) => reachable.Contains(instruction6.IP)).ToArray();
					if (!source.Any((Instruction i2) => Unary(i2, Mnemonic.Inc, Register.RDI)) || source.Count((Instruction instruction6) => instruction6.Mnemonic == Mnemonic.Mov && instruction6.Op0Kind == OpKind.Memory && instruction6.MemoryBase == Register.RAX && instruction6.MemoryIndex == Register.RDX && instruction6.MemoryIndexScale == 8 && instruction6.MemorySize.GetSize() == 8) != 3 || !source.Any((Instruction instruction6) => Dispatch(flow, instruction6.IP, ctx.Value.Dispatch)))
					{
						return null;
					}
					return new Action(b, Disp(instruction.Value), ctx.Value.Mode, ctx.Value.Selection, ctx.Value.Dispatch, 0);
				}
			}
		}
		return null;
	}
}
