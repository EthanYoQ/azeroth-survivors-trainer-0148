using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Iced.Intel;

namespace AzerothTrainer.Core;

public static class RealtimeNames
{
	public sealed record Evidence(uint Rva, byte[] Bytes);

	public sealed record Member(int Offset, bool Integer);

	public sealed record Result(Dictionary<string, Member> Members, List<Evidence> Evidence, string Reason);

	private readonly record struct Pointer(Register Root, long Offset);

	[ThreadStatic]
	private static InstructionInfoFactory? _info;

	private static readonly string[] Required = new string[3] { "hp", "cd", "spd" };

	private static InstructionInfoFactory Info => _info ?? (_info = new InstructionInfoFactory());

	private static Register Full(Register r)
	{
		return r.GetFullRegister();
	}

	public static Result Read(PeImage pe)
	{
		Dictionary<uint, (string[], int)> dictionary = new Dictionary<uint, (string[], int)>();
		foreach (uint item in pe.FindBytes(new byte[4] { 3, 104, 112, 61 }))
		{
			if (pe.SecOf(item) == ".rdata")
			{
				(string[], int)? tuple = ParseFormat(pe, item);
				if (tuple.HasValue)
				{
					(string[], int) valueOrDefault = tuple.GetValueOrDefault();
					dictionary[item] = valueOrDefault;
				}
			}
		}
		if (dictionary.Count == 0)
		{
			return new Result(new Dictionary<string, Member>(), new List<Evidence>(), "RT12/属性名称：未找到受支持的角色面板格式程序");
		}
		(string, uint, uint, uint, uint) tuple2 = pe.Sections.First<(string, uint, uint, uint, uint)>(((string Name, uint Va, uint VSize, uint Raw, uint RSize) s) => s.Name == ".text");
		List<Result> list = new List<Result>();
		HashSet<uint> hashSet = new HashSet<uint>();
		for (int num = (int)tuple2.Item4; num < (long)tuple2.Item4 + (long)tuple2.Item5 - 7; num++)
		{
			if ((pe.Data[num] != 72 && pe.Data[num] != 76) || pe.Data[num + 1] != 141 || (pe.Data[num + 2] & 0xC7) != 5)
			{
				continue;
			}
			uint ip = (uint)((int)tuple2.Item2 + num) - tuple2.Item4;
			uint num2 = ip + 7 + (uint)BitConverter.ToInt32(pe.Data, num + 3);
			if (!dictionary.TryGetValue(num2, out var value))
			{
				continue;
			}
			RealtimeCodeLocator.Body body = RealtimeCodeLocator.ReadBody(pe, ip);
			if (body == null)
			{
				continue;
			}
			int num3 = Array.FindIndex(body.Code, (Instruction i) => i.IP == ip);
			if (num3 < 0)
			{
				continue;
			}
			Instruction call = body.Code.Skip(num3).Take(12).TakeWhile(delegate(Instruction i)
			{
				FlowControl flowControl = i.FlowControl;
				return (flowControl == FlowControl.Next || flowControl == FlowControl.Call) ? true : false;
			})
				.FirstOrDefault((Instruction i) => i.FlowControl == FlowControl.Call);
			if (call.Length != 0 && hashSet.Add((uint)call.IP))
			{
				Result result = Analyze(pe, body, call, num2, value);
				if (result != null)
				{
					list.Add(result);
				}
			}
		}
		if (list.Count != 1)
		{
			return new Result(new Dictionary<string, Member>(), new List<Evidence>(), $"RT12/属性名称：格式候选 {dictionary.Count}，参数/字段来源完整候选 {list.Count}，要求唯一");
		}
		return list[0];
	}

	private static (string[] Names, int Size)? ParseFormat(PeImage pe, uint rva)
	{
		int num = pe.Rva2Off(rva);
		int num2 = num;
		List<string> list = new List<string>();
		(string, uint, uint, uint, uint) tuple = pe.Sections.First<(string, uint, uint, uint, uint)>(((string Name, uint Va, uint VSize, uint Raw, uint RSize) s) => s.Name == ".rdata" && rva >= s.Va && rva < s.Va + s.RSize);
		long num3 = (long)tuple.Item4 + (long)tuple.Item5;
		for (int num4 = 0; num4 < 80; num4++)
		{
			if (num2 - num >= 2048)
			{
				break;
			}
			if (num2 + 128 >= num3)
			{
				break;
			}
			if (num2 + 128 >= pe.Data.Length)
			{
				break;
			}
			int num5 = pe.Data[num2++];
			if (num5 == 0)
			{
				if (!Required.All(list.Contains) || list.Distinct().Count() != list.Count)
				{
					return null;
				}
				return (list.ToArray(), num2 - num);
			}
			if (num5 > 100)
			{
				return null;
			}
			string input = Encoding.ASCII.GetString(pe.Data, num2, num5);
			num2 += num5;
			Match match = Regex.Match(input, "^;?\\s*([a-z]+)=$", RegexOptions.CultureInvariant);
			if (!match.Success)
			{
				return null;
			}
			list.Add(match.Groups[1].Value);
			byte b = pe.Data[num2++];
			if (b == 192)
			{
				continue;
			}
			bool flag = ((b == 193 || b == 197) ? true : false);
			if (!flag || !((ReadOnlySpan<byte>)pe.Data.AsSpan(num2, 4)).SequenceEqual((ReadOnlySpan<byte>)new byte[4] { 32, 0, 0, 112 }))
			{
				return null;
			}
			num2 += 4;
			if (b == 197)
			{
				if (pe.Data[num2] > 9 || pe.Data[num2 + 1] != 0)
				{
					return null;
				}
				num2 += 2;
			}
		}
		return null;
	}

	private static Result? Analyze(PeImage pe, RealtimeCodeLocator.Body body, Instruction call, uint format, (string[] Names, int Size) program)
	{
		Instruction[] code = body.Code;
		int num = Array.FindIndex(code, (Instruction i) => i.IP == call.IP);
		int num2 = num;
		while (num2 > 0 && num - num2 < 400 && code[num2 - 1].FlowControl == FlowControl.Next)
		{
			num2--;
		}
		ulong low = code[num2].IP;
		foreach (Instruction item in code.Where(delegate(Instruction i)
		{
			FlowControl flowControl = i.FlowControl;
			return (flowControl == FlowControl.UnconditionalBranch || flowControl == FlowControl.ConditionalBranch) ? true : false;
		}))
		{
			if (item.NearBranchTarget > low && item.NearBranchTarget < call.IP)
			{
				low = item.NearBranchTarget;
			}
		}
		num2 = Array.FindIndex(code, (Instruction i) => i.IP == low);
		if (num2 < 0 || num - num2 < 10)
		{
			return null;
		}
		Dictionary<Register, Pointer> regs = new Dictionary<Register, Pointer>();
		Dictionary<Pointer, Pointer> dictionary = new Dictionary<Pointer, Pointer>();
		Register[] array = new Register[16]
		{
			Register.RAX,
			Register.RCX,
			Register.RDX,
			Register.RBX,
			Register.RSP,
			Register.RBP,
			Register.RSI,
			Register.RDI,
			Register.R8,
			Register.R9,
			Register.R10,
			Register.R11,
			Register.R12,
			Register.R13,
			Register.R14,
			Register.R15
		};
		foreach (Register register in array)
		{
			regs[register] = new Pointer(register, 0L);
		}
		for (int num4 = num2; num4 < num; num4++)
		{
			Instruction instruction = code[num4];
			Pointer? pointer = null;
			Pointer? pointer2 = Address(instruction);
			bool flag = instruction.Op0Kind == OpKind.Register && instruction.Op0Register.GetSize() == 8;
			if (flag)
			{
				if (instruction.Mnemonic == Mnemonic.Lea)
				{
					pointer = pointer2;
				}
				else if (instruction.Mnemonic == Mnemonic.Mov)
				{
					if (instruction.Op1Kind == OpKind.Register)
					{
						pointer = Reg(instruction.Op1Register);
					}
					else if (instruction.Op1Kind == OpKind.Memory && pointer2.HasValue)
					{
						Pointer valueOrDefault = pointer2.GetValueOrDefault();
						if (IsStack(valueOrDefault) && dictionary.TryGetValue(valueOrDefault, out var value))
						{
							pointer = value;
						}
					}
				}
				else
				{
					Mnemonic mnemonic = instruction.Mnemonic;
					bool flag2 = ((mnemonic == Mnemonic.Add || mnemonic == Mnemonic.Sub) ? true : false);
					bool flag3 = flag2;
					if (flag3)
					{
						OpKind op1Kind = instruction.Op1Kind;
						bool flag4 = (uint)(op1Kind - 13) <= 1u;
						flag3 = flag4;
					}
					if (flag3)
					{
						Pointer? pointer3 = Reg(instruction.Op0Register);
						if (pointer3.HasValue)
						{
							Pointer valueOrDefault2 = pointer3.GetValueOrDefault();
							pointer = valueOrDefault2 with
							{
								Offset = valueOrDefault2.Offset + (long)((instruction.Mnemonic == Mnemonic.Add) ? 1 : (-1)) * (long)instruction.GetImmediate(1)
							};
						}
					}
				}
			}
			if (instruction.Op0Kind == OpKind.Memory && pointer2.HasValue)
			{
				Pointer dest = pointer2.GetValueOrDefault();
				if (IsStack(dest))
				{
					int size = instruction.MemorySize.GetSize();
					Pointer[] array2 = dictionary.Keys.Where((Pointer k) => k.Root == dest.Root && k.Offset < dest.Offset + size && dest.Offset < k.Offset + 8).ToArray();
					foreach (Pointer key in array2)
					{
						dictionary.Remove(key);
					}
					if (instruction.Mnemonic == Mnemonic.Mov && size == 8 && instruction.Op1Kind == OpKind.Register)
					{
						Pointer? pointer3 = Reg(instruction.Op1Register);
						if (pointer3.HasValue)
						{
							Pointer valueOrDefault3 = pointer3.GetValueOrDefault();
							dictionary[dest] = valueOrDefault3;
						}
					}
				}
			}
			foreach (UsedRegister item2 in Info.GetInfo(in instruction).GetUsedRegisters().Where(delegate(UsedRegister r)
			{
				OpAccess access = r.Access;
				return (uint)(access - 3) <= 3u;
			}))
			{
				regs.Remove(Full(item2.Register));
			}
			if (flag && pointer.HasValue)
			{
				Pointer valueOrDefault4 = pointer.GetValueOrDefault();
				regs[Full(instruction.Op0Register)] = valueOrDefault4;
			}
		}
		if (!(Reg(Register.RDX) != new Pointer(Register.None, format)))
		{
			Pointer? pointer3 = Reg(Register.R8);
			if (pointer3.HasValue)
			{
				Pointer valueOrDefault5 = pointer3.GetValueOrDefault();
				if (IsStack(valueOrDefault5))
				{
					Dictionary<string, Member> dictionary2 = new Dictionary<string, Member>();
					List<Evidence> list = new List<Evidence>
					{
						new Evidence((uint)low, pe.Rd((uint)low, (int)(call.NextIP - low))),
						new Evidence(format, pe.Rd(format, program.Size))
					};
					Register register2 = Register.None;
					for (int num5 = 0; num5 < program.Names.Length; num5++)
					{
						Pointer pointer4 = valueOrDefault5 with
						{
							Offset = valueOrDefault5.Offset + num5 * 16
						};
						if (!dictionary.TryGetValue(pointer4, out var value2) || !dictionary.TryGetValue(pointer4 with
						{
							Offset = pointer4.Offset + 8
						}, out var formatter))
						{
							return null;
						}
						if (value2.Root == Register.None)
						{
							continue;
						}
						if (IsStack(value2))
						{
							if (program.Names[num5] != "arm" || register2 == Register.None)
							{
								continue;
							}
							int? num6 = RealtimeDerivedNames.Resolve(pe, body, low, value2.Root, value2.Offset, register2, list);
							if (!num6.HasValue)
							{
								continue;
							}
							int valueOrDefault6 = num6.GetValueOrDefault();
							value2 = new Pointer(register2, valueOrDefault6);
						}
						long offset = value2.Offset;
						bool flag3 = ((offset < 256 || offset > 65536) ? true : false);
						if (flag3 || value2.Offset % 4 != 0L || formatter.Root != Register.None || formatter.Offset < 0 || formatter.Offset > uint.MaxValue)
						{
							return null;
						}
						if (register2 == Register.None)
						{
							register2 = value2.Root;
						}
						if (register2 != value2.Root)
						{
							return null;
						}
						(bool, int)? tuple = ReadType(pe, (uint)formatter.Offset);
						if (!tuple.HasValue)
						{
							return null;
						}
						dictionary2[program.Names[num5]] = new Member((int)value2.Offset, tuple.Value.Item1);
						if (!list.Any((Evidence e) => e.Rva == formatter.Offset))
						{
							list.Add(new Evidence((uint)formatter.Offset, pe.Rd((uint)formatter.Offset, tuple.Value.Item2)));
						}
					}
					if (!Required.All(dictionary2.ContainsKey) || dictionary2.Values.Select((Member m) => m.Offset).Distinct().Count() != dictionary2.Count)
					{
						return null;
					}
					return new Result(dictionary2, list, "");
				}
			}
		}
		return null;
		Pointer? Address(Instruction i)
		{
			if (!i.IsIPRelativeMemoryOperand)
			{
				if (i.MemoryIndex == Register.None)
				{
					Pointer? pointer5 = Reg(i.MemoryBase);
					if (pointer5.HasValue)
					{
						Pointer valueOrDefault7 = pointer5.GetValueOrDefault();
						return valueOrDefault7 with
						{
							Offset = valueOrDefault7.Offset + (long)i.MemoryDisplacement64
						};
					}
				}
				return null;
			}
			return new Pointer(Register.None, (long)i.IPRelativeMemoryAddress);
		}
		static bool IsStack(Pointer p)
		{
			Register root = p.Root;
			if ((uint)(root - 57) <= 1u)
			{
				return true;
			}
			return false;
		}
		Pointer? Reg(Register r)
		{
			if (!regs.TryGetValue(Full(r), out var value3))
			{
				return null;
			}
			return value3;
		}
	}

	private static (bool Integer, int Length)? ReadType(PeImage pe, uint rva)
	{
		if (pe.SecOf(rva) != ".text")
		{
			return null;
		}
		Iced.Intel.Decoder decoder = Iced.Intel.Decoder.Create(64, new ByteArrayCodeReader(pe.Rd(rva, 96)));
		decoder.IP = rva;
		for (int i = 0; i < 12; i++)
		{
			decoder.Decode(out var instruction);
			if (instruction.IsInvalid || instruction.FlowControl != FlowControl.Next)
			{
				return null;
			}
			if (instruction.Op1Kind == OpKind.Memory && instruction.MemoryBase == Register.RCX && instruction.MemoryIndex == Register.None && instruction.MemoryDisplacement64 == 0L && instruction.MemorySize.GetSize() == 4)
			{
				if (instruction.Mnemonic == Mnemonic.Movss)
				{
					return (false, (int)(instruction.NextIP - rva));
				}
				if (instruction.Mnemonic == Mnemonic.Mov && instruction.Op0Register.GetSize() == 4)
				{
					return (true, (int)(instruction.NextIP - rva));
				}
				return null;
			}
			if (Info.GetInfo(in instruction).GetUsedRegisters().Any(delegate(UsedRegister r)
			{
				bool flag = Full(r.Register) == Register.RCX;
				if (flag)
				{
					OpAccess access = r.Access;
					bool flag2 = (uint)(access - 3) <= 3u;
					flag = flag2;
				}
				return flag;
			}))
			{
				return null;
			}
		}
		return null;
	}
}
