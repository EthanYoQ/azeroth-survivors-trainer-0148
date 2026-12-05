using System;
using System.Collections.Generic;

namespace AzerothTrainer.Core;

public sealed class PlayerValueGate
{
	private sealed class State
	{
		public ulong Player;

		public int Offset;

		public int Bad;

		public int Good;

		public bool Review;
	}

	private readonly Dictionary<string, State> _states = new Dictionary<string, State>();

	public static int Maximum(Feature f)
	{
		if (!(f.Key == "gold"))
		{
			return 65535;
		}
		return 1000000000;
	}

	public static bool Valid(Feature f, int value)
	{
		if (value >= 0)
		{
			return value <= Maximum(f);
		}
		return false;
	}

	public bool Observe(Feature f, ulong player, int offset, int? value)
	{
		if (!_states.TryGetValue(f.Key, out State value2))
		{
			value2 = (_states[f.Key] = new State());
		}
		if (value2.Player != player || value2.Offset != offset)
		{
			value2.Player = player;
			value2.Offset = offset;
			value2.Bad = (value2.Good = 0);
		}
		if (!value.HasValue || !Valid(f, value.Value))
		{
			value2.Review = true;
			value2.Good = 0;
			value2.Bad = Math.Min(value2.Bad + 1, 3);
			f.PlayerDataHint = $"{(value.HasValue ? $"读取值 {value.Value}（0x{value.Value:X8}），允许 0～{Maximum(f)}" : "读取失败")}；玩家 0x{player:X}，字段 +0x{offset:X}。" + ((value2.Bad >= 3) ? "连续异常，已暂停写入；保留开关选择，连续两次正常后按开关状态自动恢复，可随时关闭。" : "暂缓写入，等待连续两次正常读数；无需立即校准。");
			f.LiveText = ((value2.Bad >= 3) ? "异常" : "复核");
			if (value2.Bad >= 3)
			{
				f.PlayerDataBlocked = true;
			}
			return false;
		}
		value2.Bad = 0;
		if (value2.Review && ++value2.Good < 2)
		{
			f.PlayerDataHint = "读数已回到允许范围，等待第 2 次正常采样确认；尚未写入。";
			f.LiveText = "复核";
			return false;
		}
		value2.Review = false;
		value2.Good = 0;
		f.PlayerDataHint = "";
		f.PlayerDataBlocked = false;
		return true;
	}

	public void Reset(Feature f)
	{
		_states.Remove(f.Key);
		f.PlayerDataBlocked = false;
		f.PlayerDataHint = "";
	}
}
