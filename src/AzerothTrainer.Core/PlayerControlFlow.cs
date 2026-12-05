using System;
using System.Collections.Generic;
using System.Linq;
using Iced.Intel;

namespace AzerothTrainer.Core;

internal sealed class PlayerControlFlow
{
	private readonly Dictionary<ulong, Instruction> code;

	public PlayerControlFlow(Instruction[] instructions)
	{
		code = instructions.ToDictionary((Instruction i) => i.IP);
	}

	public static bool Padding(Instruction i)
	{
		if (i.Mnemonic != Mnemonic.Nop)
		{
			if (i.Mnemonic == Mnemonic.Xchg && i.Op0Kind == OpKind.Register && i.Op1Kind == OpKind.Register && i.Op0Register == Register.AX)
			{
				return i.Op1Register == Register.AX;
			}
			return false;
		}
		return true;
	}

	public Instruction? At(ulong ip)
	{
		HashSet<ulong> hashSet = new HashSet<ulong>();
		Instruction value;
		while (code.TryGetValue(ip, out value) && hashSet.Add(ip))
		{
			if (Padding(value))
			{
				ip = value.NextIP;
				continue;
			}
			if (value.FlowControl == FlowControl.UnconditionalBranch && code.ContainsKey(value.NearBranchTarget))
			{
				ip = value.NearBranchTarget;
				continue;
			}
			return value;
		}
		return null;
	}

	public Instruction? Next(Instruction i)
	{
		return At(i.NextIP);
	}

	public IEnumerable<Instruction> Linear(ulong ip)
	{
		HashSet<ulong> seen = new HashSet<ulong>();
		while (true)
		{
			Instruction? instruction = At(ip);
			if (instruction.HasValue)
			{
				Instruction i = instruction.GetValueOrDefault();
				if (seen.Add(i.IP))
				{
					yield return i;
					if (i.FlowControl != FlowControl.Next)
					{
						break;
					}
					ip = i.NextIP;
					continue;
				}
				break;
			}
			break;
		}
	}

	private IEnumerable<ulong> Edges(Instruction i)
	{
		FlowControl flowControl = i.FlowControl;
		if ((flowControl == FlowControl.Next || flowControl == FlowControl.ConditionalBranch || flowControl == FlowControl.Call) ? true : false)
		{
			yield return i.NextIP;
		}
		flowControl = i.FlowControl;
		if ((flowControl == FlowControl.UnconditionalBranch || flowControl == FlowControl.ConditionalBranch) ? true : false)
		{
			yield return i.NearBranchTarget;
		}
	}

	public HashSet<ulong> Reachable(ulong start)
	{
		HashSet<ulong> hashSet = new HashSet<ulong>();
		Stack<ulong> stack = new Stack<ulong>();
		stack.Push(start);
		ulong result;
		while (stack.TryPop(out result))
		{
			if (!code.TryGetValue(result, out var value) || !hashSet.Add(result))
			{
				continue;
			}
			foreach (ulong item in Edges(value))
			{
				stack.Push(item);
			}
		}
		return hashSet;
	}

	public bool UnchangedOnEntry(ulong entry, ulong use, Func<Instruction, bool> changes)
	{
		HashSet<(ulong, bool)> hashSet = new HashSet<(ulong, bool)>();
		Stack<(ulong, bool)> stack = new Stack<(ulong, bool)>();
		stack.Push((entry, false));
		bool result = false;
		(ulong, bool) result2;
		while (stack.TryPop(out result2))
		{
			var (num, flag) = result2;
			if (!code.TryGetValue(num, out var value) || !hashSet.Add(result2))
			{
				continue;
			}
			if (num == use)
			{
				if (flag)
				{
					return false;
				}
				result = true;
				continue;
			}
			bool item = flag || changes(value);
			foreach (ulong item2 in Edges(value))
			{
				stack.Push((item2, item));
			}
		}
		return result;
	}
}
