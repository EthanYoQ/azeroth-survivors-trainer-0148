using System;
using System.Collections.Generic;
using System.Linq;
using Iced.Intel;

namespace AzerothTrainer.Core;

internal static class RealtimeDerivedNames
{
	private sealed record Expr(string Op, Expr? A = null, Expr? B = null, int Offset = 0);

	private static readonly Expr Bonus = new Expr("bonus");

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

	private static bool Copy(Instruction i)
	{
		Mnemonic mnemonic = i.Mnemonic;
		bool flag = ((mnemonic == Mnemonic.Movaps || mnemonic == Mnemonic.Movss || mnemonic == Mnemonic.Movups) ? true : false);
		if (flag && i.Op0Kind == OpKind.Register)
		{
			return i.Op1Kind == OpKind.Register;
		}
		return false;
	}

	private static bool Load(Instruction i, Register owner)
	{
		if (i.Mnemonic == Mnemonic.Movss && i.Op1Kind == OpKind.Memory && i.MemoryBase == owner && i.MemoryIndex == Register.None)
		{
			ulong memoryDisplacement = i.MemoryDisplacement64;
			if (memoryDisplacement >= 256 && memoryDisplacement <= 65536)
			{
				return i.MemoryDisplacement64 % 4 == 0;
			}
		}
		return false;
	}

	public static int? Resolve(PeImage pe, RealtimeCodeLocator.Body caller, ulong before, Register stack, long offset, Register owner, List<RealtimeNames.Evidence> evidence)
	{
		Instruction[] code = caller.Code;
		Instruction[] array = code.Where((Instruction i) => i.IP < before && i.Op0Kind == OpKind.Memory && i.MemoryBase == stack && i.MemoryIndex == Register.None && (long)i.MemoryDisplacement64 < offset + 4 && offset < (long)i.MemoryDisplacement64 + (long)i.MemorySize.GetSize()).ToArray();
		if (array.Length != 1)
		{
			return null;
		}
		Instruction spill = array[0];
		int num = Array.FindIndex(code, (Instruction i) => i.IP == spill.IP);
		if (num < 2 || spill.Mnemonic != Mnemonic.Movss || spill.Op1Kind != OpKind.Register || spill.MemorySize.GetSize() != 4)
		{
			return null;
		}
		if (stack != Register.RSP || offset < 32 || code.Any((Instruction i) => i.IP >= spill.IP && i.IP < before && (Writes(i, owner) || (i.FlowControl != FlowControl.Call && Writes(i, stack)) || (i.Mnemonic == Mnemonic.Lea && i.MemoryBase == stack && i.MemoryDisplacement64 == (ulong)offset))))
		{
			return null;
		}
		if (code.Any(delegate(Instruction i)
		{
			FlowControl flowControl = i.FlowControl;
			bool flag = ((flowControl == FlowControl.UnconditionalBranch || flowControl == FlowControl.ConditionalBranch) ? true : false);
			return flag && i.IP < spill.IP && i.NearBranchTarget > spill.IP && i.NearBranchTarget < before;
		}))
		{
			return null;
		}
		Instruction instruction = code[num - 1];
		Instruction instruction2 = code[num - 2];
		if (instruction.FlowControl != FlowControl.Call)
		{
			int? result = BaseOfCappedBonus(code, owner, spill.Op1Register, spill.IP);
			if (result.HasValue)
			{
				evidence.Add(new RealtimeNames.Evidence(caller.Start, pe.Rd(caller.Start, (int)(caller.End - caller.Start))));
			}
			return result;
		}
		if (spill.Op1Register != Register.XMM0 || instruction.Op0Kind != OpKind.NearBranch64 || instruction2.Mnemonic != Mnemonic.Mov || instruction2.Op0Register != Register.RCX || instruction2.Op1Register != owner)
		{
			return null;
		}
		if (code.Any(delegate(Instruction i)
		{
			FlowControl flowControl = i.FlowControl;
			bool flag = ((flowControl == FlowControl.UnconditionalBranch || flowControl == FlowControl.ConditionalBranch) ? true : false);
			return flag && i.IP < spill.IP && i.NearBranchTarget == spill.IP;
		}))
		{
			return null;
		}
		RealtimeCodeLocator.Body body = RealtimeCodeLocator.ReadBody(pe, (uint)instruction.NearBranchTarget);
		if (body == null || body.Start != instruction.NearBranchTarget || body.End - body.Start > 2048)
		{
			return null;
		}
		int? result2 = BaseOfCappedBonus(body.Code, Register.RCX, Register.XMM0);
		if (result2.HasValue)
		{
			evidence.Add(new RealtimeNames.Evidence(caller.Start, pe.Rd(caller.Start, (int)(caller.End - caller.Start))));
			evidence.Add(new RealtimeNames.Evidence(body.Start, pe.Rd(body.Start, (int)(body.End - body.Start))));
		}
		return result2;
	}

	private static int? BaseOfCappedBonus(Instruction[] c, Register owner, Register output, ulong? spill = null)
	{
		if (!spill.HasValue && (c.Count((Instruction instruction3) => instruction3.FlowControl == FlowControl.Return) != 1 || c.Any(delegate(Instruction i2)
		{
			bool flag4 = Writes(i2, owner);
			if (!flag4)
			{
				FlowControl flowControl = i2.FlowControl;
				bool flag5 = ((flowControl == FlowControl.IndirectBranch || (uint)(flowControl - 5) <= 1u) ? true : false);
				flag4 = flag5;
			}
			return flag4;
		})))
		{
			return null;
		}
		List<int> list = new List<int>();
		for (int num = 2; num < c.Length; num++)
		{
			Instruction branch = c[num];
			Instruction instruction = c[num - 1];
			Instruction instruction2 = c[num - 2];
			bool flag = branch.Mnemonic != Mnemonic.Jbe || instruction.Mnemonic != Mnemonic.Ucomiss || instruction.Op1Kind != OpKind.Register;
			if (!flag)
			{
				Mnemonic mnemonic = instruction2.Mnemonic;
				bool flag2 = ((mnemonic == Mnemonic.Pxor || mnemonic == Mnemonic.Xorps) ? true : false);
				flag = !flag2;
			}
			if (flag || instruction2.Op0Register != instruction2.Op1Register || instruction.Op1Register != instruction2.Op0Register)
			{
				continue;
			}
			int fallback = Array.FindIndex(c, (Instruction instruction3) => instruction3.IP == branch.NearBranchTarget);
			if (fallback <= num || fallback - num > 32 || !Load(c[fallback], owner) || c[fallback].Op0Register != output || (spill.HasValue && c[fallback].NextIP != spill.Value) || c[fallback - 1].FlowControl != FlowControl.UnconditionalBranch || c[fallback - 1].NearBranchTarget != c[fallback].NextIP)
			{
				continue;
			}
			int member = (int)c[fallback].MemoryDisplacement64;
			Expr b = new Expr("field", null, null, member);
			Dictionary<Register, Expr> regs = new Dictionary<Register, Expr> { { instruction.Op0Register, Bonus } };
			bool flag3 = true;
			ulong epilogue = c[fallback].NextIP;
			for (int num2 = num + 1; num2 < fallback; num2++)
			{
				Instruction i = c[num2];
				if (i.FlowControl == FlowControl.UnconditionalBranch && num2 == fallback - 1 && i.NearBranchTarget == epilogue)
				{
					continue;
				}
				if (i.FlowControl != FlowControl.Next || i.Op0Kind != OpKind.Register)
				{
					flag3 = false;
					break;
				}
				Expr expr = null;
				Expr expr2 = Read(i.Op0Register);
				Expr expr3 = Read(i.Op1Register);
				string text;
				if (Load(i, owner))
				{
					expr = new Expr("field", null, null, (int)i.MemoryDisplacement64);
				}
				else if (Copy(i))
				{
					expr = expr3;
				}
				else if (expr2 != null && expr3 != null)
				{
					Mnemonic mnemonic = i.Mnemonic;
					if (mnemonic <= Mnemonic.Andps)
					{
						if (mnemonic != Mnemonic.Addss)
						{
							if (mnemonic != Mnemonic.Andnps)
							{
								if (mnemonic != Mnemonic.Andps)
								{
									goto IL_04b0;
								}
								text = "and";
							}
							else
							{
								text = "andnot";
							}
						}
						else
						{
							text = "add";
						}
					}
					else if (mnemonic <= Mnemonic.Maxss)
					{
						if (mnemonic != Mnemonic.Cmpss)
						{
							if (mnemonic != Mnemonic.Maxss)
							{
								goto IL_04b0;
							}
							text = "max";
						}
						else
						{
							if (i.Immediate8 != 3)
							{
								goto IL_04b0;
							}
							text = "unord";
						}
					}
					else if (mnemonic != Mnemonic.Minss)
					{
						if (mnemonic != Mnemonic.Orps)
						{
							goto IL_04b0;
						}
						text = "or";
					}
					else
					{
						text = "min";
					}
					goto IL_04b3;
				}
				goto IL_04ce;
				IL_04ce:
				if (expr == null)
				{
					flag3 = false;
					break;
				}
				regs[i.Op0Register] = expr;
				continue;
				IL_04b0:
				text = null;
				goto IL_04b3;
				IL_04b3:
				string text2 = text;
				if (text2 != null)
				{
					expr = Simplify(new Expr(text2, expr2, expr3));
				}
				goto IL_04ce;
			}
			if (!flag3)
			{
				continue;
			}
			Expr expr4 = Read(output);
			if ((object)expr4 == null || c.Any(delegate(Instruction instruction3)
			{
				FlowControl flowControl = instruction3.FlowControl;
				return ((flowControl == FlowControl.UnconditionalBranch || flowControl == FlowControl.ConditionalBranch) ? true : false) && ((instruction3.NearBranchTarget >= branch.NextIP && instruction3.NearBranchTarget < c[fallback].IP) || (((!spill.HasValue) ? (instruction3.NearBranchTarget >= epilogue) : (instruction3.NearBranchTarget == epilogue)) && instruction3.IP != c[fallback - 1].IP));
			}) || (!spill.HasValue && c.Skip(fallback + 1).Any(delegate(Instruction i2)
			{
				bool flag4 = Writes(i2, output);
				if (!flag4)
				{
					FlowControl flowControl = i2.FlowControl;
					bool flag5 = ((flowControl == FlowControl.Next || flowControl == FlowControl.Return) ? true : false);
					flag4 = !flag5;
				}
				return flag4;
			})))
			{
				continue;
			}
			Expr[] array = (from instruction3 in c.Skip(num + 1).Take(fallback - num - 1)
				where Load(instruction3, owner)
				select new Expr("field", null, null, (int)instruction3.MemoryDisplacement64) into e
				where e.Offset != member
				select e).Distinct().ToArray();
			foreach (Expr expr5 in array)
			{
				Expr expr6 = new Expr("add", Bonus, b);
				Expr b2 = new Expr("nan", new Expr("max", expr5, b), expr5);
				Expr expr7 = new Expr("nan", new Expr("min", expr6, b2), expr6);
				if (expr4 == expr7)
				{
					list.Add(member);
				}
			}
			Expr? Read(Register r)
			{
				return regs.GetValueOrDefault(r);
			}
		}
		if (list.Count != 1)
		{
			return null;
		}
		return list[0];
	}

	private static Expr Simplify(Expr e)
	{
		if (e.Op == "or")
		{
			(Expr, Expr)[] array = new(Expr, Expr)[2]
			{
				(e.A, e.B),
				(e.B, e.A)
			};
			for (int i = 0; i < array.Length; i++)
			{
				var (expr, expr2) = array[i];
				if ((object)expr == null || !(expr.Op == "and") || (object)expr2 == null || !(expr2.Op == "andnot"))
				{
					continue;
				}
				Expr a = expr2.A;
				if ((object)a == null || !(a.Op == "unord"))
				{
					continue;
				}
				Expr a2 = a.A;
				Expr b = a.B;
				Expr b2 = expr2.B;
				if (a2 == b && b2 == a2)
				{
					if (expr.B == a)
					{
						return new Expr("nan", b2, expr.A);
					}
					if (expr.A == a)
					{
						return new Expr("nan", b2, expr.B);
					}
				}
			}
		}
		return e;
	}
}
