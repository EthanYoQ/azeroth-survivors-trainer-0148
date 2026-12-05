using System;
using System.Collections.Generic;
using System.Linq;
using Iced.Intel;

namespace AzerothTrainer.Core;

public static class PlayerLayout
{
	public const string Game0121Sha = "22F7938EB4F99F2857DC091B1C57C147BD848EAABFEAA81E444C0A3393CA8150";

	public const string Game0122Sha = "EC3A5B15FA39FED63CE4516C4FC159BDAC92691CA44F88BEFC849010338D14F7";

	public const int Revision = 7;

	public static bool Is0121(string sha)
	{
		return string.Equals(sha, "22F7938EB4F99F2857DC091B1C57C147BD848EAABFEAA81E444C0A3393CA8150", StringComparison.OrdinalIgnoreCase);
	}

	public static bool IsKnown(string sha)
	{
		if (!Is0121(sha))
		{
			return string.Equals(sha, "EC3A5B15FA39FED63CE4516C4FC159BDAC92691CA44F88BEFC849010338D14F7", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	public static int Offset(Anchors.AnchorResult a, string field)
	{
		return field switch
		{
			"gold" => a.PlayerGoldDisp, 
			"reroll" => a.PlayerRerollDisp, 
			"banish" => a.PlayerBanishDisp, 
			_ => 0, 
		};
	}

	public static void Set(Anchors.AnchorResult a, string field, int offset)
	{
		switch (field)
		{
		case "gold":
			a.PlayerGoldDisp = offset;
			break;
		case "reroll":
			a.PlayerRerollDisp = offset;
			break;
		case "banish":
			a.PlayerBanishDisp = offset;
			break;
		default:
			throw new ArgumentException("未知字段");
		}
	}

	public static void Configure(Anchors.AnchorResult a, PeImage? pe = null)
	{
		a.PlayerGoldDisp = (a.PlayerRerollDisp = (a.PlayerBanishDisp = 0));
		a.PlayerLayoutRevision = 7;
		PlayerCodeLocator.Result result = ((pe == null) ? null : PlayerCodeLocator.Locate(pe, a.MaxHpDisp, ProtectedOffsets(a)));
		a.PlayerFields = result?.Fields ?? new Dictionary<string, PlayerCodeLocator.Field>();
		if (result != null && result.Diagnostics.Count > 0)
		{
			string[] array = a.PlayerFields.Keys.ToArray();
			foreach (string key in array)
			{
				if (a.PlayerFields[key].Offset == 0)
				{
					a.PlayerFields[key] = a.PlayerFields[key]with
					{
						Reason = a.PlayerFields[key].Reason + "；" + string.Join("；", result.Diagnostics)
					};
				}
			}
		}
		foreach (KeyValuePair<string, PlayerCodeLocator.Field> playerField in a.PlayerFields)
		{
			if (playerField.Value.Offset > 0)
			{
				Set(a, playerField.Key, playerField.Value.Offset);
			}
		}
		foreach (PlayerCalibrationStore.Entry e in PlayerCalibrationStore.Load(a.Sha256, a.MaxHpDisp))
		{
			if (Offset(a, e.Field) == 0 && !new string[3] { "gold", "reroll", "banish" }.Any((string k) => k != e.Field && Offset(a, k) == e.Offset))
			{
				Set(a, e.Field, e.Offset);
				a.PlayerFields[e.Field] = new PlayerCodeLocator.Field(e.Offset, "已保存的三次数值校准", Array.Empty<PlayerCodeLocator.Proof>());
			}
		}
	}

	public static string Report(Anchors.AnchorResult a)
	{
		PlayerCodeLocator.Field value;
		return string.Join("\r\n", new(string, string)[3]
		{
			("gold", "金币"),
			("reroll", "重抽"),
			("banish", "放逐")
		}.Select(((string, string) p) => $"{p.Item2}：{((Offset(a, p.Item1) > 0) ? $"+0x{Offset(a, p.Item1):X}" : "未定位")} · {(a.PlayerFields.TryGetValue(p.Item1, out value) ? value.Reason : "未准备")}"));
	}

	public static IReadOnlySet<int>? ProtectedOffsets(Anchors.AnchorResult a)
	{
		if (!RealtimeSupport.SupportsImmediate(a) || a.Fields.Count != 11 || a.CritDisp <= 0 || a.HasteDisp <= 0 || a.RealtimeFailures.Count != 0)
		{
			return null;
		}
		HashSet<int> hashSet = a.Fields.Values.Select((Anchors.FieldStore f) => f.Disp).ToHashSet();
		hashSet.UnionWith(new int[5]
		{
			a.MaxHpDisp,
			a.CurrentHpDisp,
			a.HasteDisp,
			a.CritDisp,
			a.CritDisp + 4
		});
		Decoder decoder = Decoder.Create(64, new ByteArrayCodeReader(a.RealtimeBodyBytes));
		decoder.IP = a.RealtimeBodyStart;
		while (decoder.IP < a.RealtimeBodyEnd)
		{
			decoder.Decode(out var instruction);
			if (instruction.IsInvalid)
			{
				return null;
			}
			if (instruction.Op0Kind != OpKind.Memory || instruction.MemoryBase != Register.RSI || instruction.MemoryIndex != Register.None)
			{
				continue;
			}
			int size = instruction.MemorySize.GetSize();
			for (long num = (long)instruction.MemoryDisplacement64 & -4L; num < (long)instruction.MemoryDisplacement64 + (long)size; num += 4)
			{
				if (num >= 256 && num <= 65536)
				{
					hashSet.Add((int)num);
				}
			}
		}
		return hashSet;
	}
}
