using System;
using System.Collections.Generic;
using System.Linq;

namespace AzerothTrainer.Core;

public static class CodePatchTransaction
{
	public sealed record Patch(ulong Address, byte[] Before, byte[] After, string Name);

	public static bool ContainsInstruction(ulong ip, IEnumerable<(ulong Start, int Length)> ranges)
	{
		return ranges.Any(((ulong Start, int Length) r) => ip >= r.Start && ip - r.Start < (ulong)r.Length);
	}

	public static void Apply(IReadOnlyList<Patch> patches, Func<ulong, int, byte[]> read, Action<ulong, byte[]> write, Action flush, Action verify)
	{
		foreach (Patch patch2 in patches)
		{
			if (patch2.Before.Length != patch2.After.Length || !((ReadOnlySpan<byte>)read(patch2.Address, patch2.Before.Length)).SequenceEqual((ReadOnlySpan<byte>)patch2.Before))
			{
				throw new InvalidOperationException(patch2.Name + "原始字节不匹配，可能已有其他补丁；未安装修改器补丁");
			}
		}
		int num = 0;
		try
		{
			foreach (Patch patch3 in patches)
			{
				num++;
				write(patch3.Address, patch3.After);
				if (!((ReadOnlySpan<byte>)read(patch3.Address, patch3.After.Length)).SequenceEqual((ReadOnlySpan<byte>)patch3.After))
				{
					throw new InvalidOperationException(patch3.Name + "写入回读不一致");
				}
			}
			flush();
			verify();
		}
		catch (Exception ex)
		{
			List<string> list = new List<string>();
			for (int num2 = num - 1; num2 >= 0; num2--)
			{
				try
				{
					Patch patch = patches[num2];
					write(patch.Address, patch.Before);
					if (!((ReadOnlySpan<byte>)read(patch.Address, patch.Before.Length)).SequenceEqual((ReadOnlySpan<byte>)patch.Before))
					{
						throw new Exception("回读不一致");
					}
				}
				catch (Exception ex2)
				{
					list.Add(patches[num2].Name + ": " + ex2.Message);
				}
			}
			try
			{
				flush();
			}
			catch (Exception ex3)
			{
				list.Add("刷新指令缓存: " + ex3.Message);
			}
			throw new InvalidOperationException((list.Count == 0) ? ("附加安装失败，已恢复原始字节：" + ex.Message) : ("附加安装失败且回退不完整，请立即关闭游戏：" + ex.Message + "\n" + string.Join("\n", list)), ex);
		}
	}
}
