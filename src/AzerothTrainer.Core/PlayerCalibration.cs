using System;
using System.Collections.Generic;
using System.Linq;

namespace AzerothTrainer.Core;

public sealed class PlayerCalibration
{
	public const int Span = 4096;

	private PlayerSnapshot? _first;

	private HashSet<int> _candidates = new HashSet<int>();

	public string Field { get; }

	public List<int> Values { get; } = new List<int>();

	public int Samples => Values.Count;

	public int CandidateCount => _candidates.Count;

	public PlayerCalibration(string field)
	{
		bool flag;
		switch (field)
		{
		case "gold":
		case "reroll":
		case "banish":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (!flag)
		{
			throw new ArgumentException("未知字段");
		}
		Field = field;
	}

	public static bool ValidOffset(int offset, int hp)
	{
		if (offset >= 1024 && offset <= 4092 && offset % 4 == 0)
		{
			if (offset >= hp - 64)
			{
				return offset > hp + 116;
			}
			return true;
		}
		return false;
	}

	public int? Observe(PlayerSnapshot sample, int value)
	{
		if (sample.Data.Length != 4096 || sample.Address < 65536 || sample.Pid <= 0 || sample.Started <= 0)
		{
			throw new InvalidOperationException("无效采样，请重新进入冒险。");
		}
		if (value < 0 || value > ((Field == "gold") ? 1000000000 : 65535))
		{
			throw new ArgumentOutOfRangeException("value");
		}
		if (_first != null && (_first.Sha != sample.Sha || _first.Pid != sample.Pid || _first.Started != sample.Started || _first.Address != sample.Address || _first.MaxHp != sample.MaxHp))
		{
			throw new InvalidOperationException("游戏进程或玩家已变化，请重新开始校准。");
		}
		if (Values.Contains(value))
		{
			throw new InvalidOperationException("请先让游戏里的实际数值发生变化，再采集新的数值。");
		}
		if (Samples >= 3)
		{
			throw new InvalidOperationException("本轮采样已完成，请重新开始。");
		}
		HashSet<int> hashSet = new HashSet<int>();
		for (int i = 1024; i <= 4092; i += 4)
		{
			if (ValidOffset(i, sample.MaxHp) && (Samples == 0 || _candidates.Contains(i)) && BitConverter.ToInt32(sample.Data, i) == value)
			{
				hashSet.Add(i);
			}
		}
		if (hashSet.Count == 0)
		{
			throw new InvalidOperationException("没有一致的候选。请核对填入的界面数值，并重新开始校准。");
		}
		if ((object)_first == null)
		{
			_first = sample;
		}
		_candidates = hashSet;
		Values.Add(value);
		if (Samples < 3)
		{
			return null;
		}
		if (hashSet.Count != 1)
		{
			throw new InvalidOperationException($"仍有 {hashSet.Count} 个候选，未保存。请换一组数值重新校准。");
		}
		return hashSet.Single();
	}
}
