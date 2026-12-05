using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Iced.Intel;

namespace AzerothTrainer.Core;

public static class Profiles
{
	public sealed class FieldDto
	{
		public string K { get; set; } = "";

		public uint Site { get; set; }

		public int Reg { get; set; }

		public int Disp { get; set; }

		public int Len { get; set; }

		public bool Slot { get; set; }

		public int Cb { get; set; }
	}

	public sealed class Entry
	{
		public string Sha { get; set; } = "";

		public string FullSha { get; set; } = "";

		public string CodeProof { get; set; } = "";

		public long Size { get; set; }

		public string Label { get; set; } = "";

		public string FirstSeen { get; set; } = "";

		public string LastSeen { get; set; } = "";

		public bool Verified { get; set; }

		public string Note { get; set; } = "";

		public int Shape { get; set; }

		public int RealtimeRevision { get; set; }

		public int CurrentHpDisp { get; set; }

		public int CritDisp { get; set; }

		public uint RealtimeBodyStart { get; set; }

		public uint RealtimeBodyEnd { get; set; }

		public uint StoreStart { get; set; }

		public uint MainHook { get; set; }

		public int MainHookLen { get; set; }

		public int SpeedReg { get; set; }

		public string SpeedCopyHex { get; set; } = "";

		public int SpeedDisp { get; set; }

		public float SpeedCapOfficial { get; set; }

		public uint MaxHpHook { get; set; }

		public int MaxHpHookLen { get; set; }

		public int? MaxHpReg { get; set; }

		public int MaxHpAddReg { get; set; }

		public int MaxHpClampReg { get; set; } = -1;

		public uint TalxpHook { get; set; }

		public uint TalxpCall { get; set; }

		public string CritMode { get; set; } = "redirect";

		public uint CritStore { get; set; }

		public int CritStoreReg { get; set; }

		public int CritStoreLen { get; set; }

		public List<uint> CritLoads { get; set; } = new List<uint>();

		public List<int> CritLoadLengths { get; set; } = new List<int>();

		public uint DropTable { get; set; }

		public uint RarityTable { get; set; }

		public uint ClassTable { get; set; }

		public uint JewelryGoldValue { get; set; }

		public uint RaceTable { get; set; }

		public uint PlayerHook { get; set; }

		public int PlayerGoldDisp { get; set; }

		public int PlayerRerollDisp { get; set; }

		public int PlayerLayoutRevision { get; set; }

		public int PlayerBanishDisp { get; set; }

		public uint CaveRva { get; set; }

		public bool CaveAlloc { get; set; }

		public int HasteDisp { get; set; }

		public uint HasteStore { get; set; }

		public int HasteStoreLen { get; set; }

		public int HasteReg { get; set; } = -1;

		public List<FieldDto> Fields { get; set; } = new List<FieldDto>();
	}

	private sealed class Root
	{
		public List<Entry> Profiles { get; set; } = new List<Entry>();
	}

	private static readonly JsonSerializerOptions JsonOpt = new JsonSerializerOptions
	{
		WriteIndented = true,
		Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
		DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
	};

	public static string FilePath => Path.Combine(Features.SettingsDir, "profiles.json");

	public static List<Entry> Load()
	{
		try
		{
			if (!File.Exists(FilePath))
			{
				return new List<Entry>();
			}
			return JsonSerializer.Deserialize<Root>(File.ReadAllText(FilePath), JsonOpt)?.Profiles ?? new List<Entry>();
		}
		catch
		{
			return new List<Entry>();
		}
	}

	public static void SaveAll(List<Entry> list)
	{
		try
		{
			Directory.CreateDirectory(Features.SettingsDir);
			File.WriteAllText(FilePath, JsonSerializer.Serialize(new Root
			{
				Profiles = list
			}, JsonOpt));
		}
		catch
		{
		}
	}

	private static string Short(string sha)
	{
		if (sha.Length < 16)
		{
			return sha;
		}
		return sha.Substring(0, 16);
	}

	public static Anchors.AnchorResult? TryRestore(PeImage pe)
	{
		try
		{
			return RestoreChecked(pe);
		}
		catch
		{
			return null;
		}
	}

	private static Anchors.AnchorResult? RestoreChecked(PeImage pe)
	{
		string sha = Short(pe.Sha256);
		Entry entry = Load().FirstOrDefault((Entry x) => x.Sha.Equals(sha, StringComparison.OrdinalIgnoreCase));
		if (entry == null || entry.StoreStart == 0 || entry.MainHook == 0)
		{
			return null;
		}
		if (!Validate(pe, entry, out Anchors.AnchorResult semantic))
		{
			return null;
		}
		Anchors.AnchorResult anchorResult = new Anchors.AnchorResult
		{
			Sha256 = pe.Sha256,
			FromProfile = true,
			RealtimeFailures = semantic.RealtimeFailures,
			RealtimeNameEvidence = semantic.RealtimeNameEvidence,
			Shape = entry.Shape,
			RealtimeRevision = entry.RealtimeRevision,
			CurrentHpDisp = entry.CurrentHpDisp,
			CritDisp = entry.CritDisp,
			RealtimeBodyStart = entry.RealtimeBodyStart,
			RealtimeBodyEnd = entry.RealtimeBodyEnd,
			StoreStart = entry.StoreStart,
			MainHook = entry.MainHook,
			MainHookLen = entry.MainHookLen,
			SpeedDisp = entry.SpeedDisp,
			SpeedCapOfficial = entry.SpeedCapOfficial,
			MaxHpHook = entry.MaxHpHook,
			MaxHpHookLen = entry.MaxHpHookLen,
			MaxHpReg = entry.MaxHpReg.Value,
			MaxHpAddReg = entry.MaxHpAddReg,
			MaxHpClampReg = entry.MaxHpClampReg,
			TalxpHook = entry.TalxpHook,
			TalxpCall = entry.TalxpCall,
			CritMode = entry.CritMode,
			CritStore = entry.CritStore,
			CritStoreReg = entry.CritStoreReg,
			CritStoreLen = entry.CritStoreLen,
			DropTable = entry.DropTable,
			RarityTable = entry.RarityTable,
			ClassTable = entry.ClassTable,
			JewelryGoldValue = entry.JewelryGoldValue,
			RaceTable = entry.RaceTable,
			PlayerHook = entry.PlayerHook,
			PlayerGoldDisp = entry.PlayerGoldDisp,
			CaveRva = entry.CaveRva,
			CaveAlloc = entry.CaveAlloc
		};
		if (entry.SpeedCopyHex.Length > 0)
		{
			anchorResult.SpeedCopy = Convert.FromHexString(entry.SpeedCopyHex);
		}
		for (int num = 0; num < entry.CritLoads.Count; num++)
		{
			anchorResult.CritLoads.Add((entry.CritLoads[num], entry.CritLoadLengths[num]));
		}
		anchorResult.CritLoad = ((anchorResult.CritLoads.Count > 0) ? anchorResult.CritLoads[0].Site : 0u);
		foreach (FieldDto field in entry.Fields)
		{
			anchorResult.Fields[field.K] = new Anchors.FieldStore
			{
				Key = field.K,
				Site = field.Site,
				Reg = field.Reg,
				Disp = field.Disp,
				Len = field.Len,
				FromSlot = field.Slot,
				CbIdx = field.Cb
			};
		}
		string[] array = new string[2] { "speed", "maxhp" };
		foreach (string key in array)
		{
			if (!anchorResult.Fields.ContainsKey(key))
			{
				return null;
			}
		}
		anchorResult.SpeedReg = entry.SpeedReg;
		anchorResult.RealtimeBodyBytes = pe.Rd(entry.RealtimeBodyStart, checked((int)(entry.RealtimeBodyEnd - entry.RealtimeBodyStart)));
		anchorResult.MaxHpDisp = anchorResult.Fields["maxhp"].Disp;
		anchorResult.HasteDisp = entry.HasteDisp;
		anchorResult.HasteStore = entry.HasteStore;
		anchorResult.HasteStoreLen = entry.HasteStoreLen;
		anchorResult.HasteReg = entry.HasteReg;
		PlayerLayout.Configure(anchorResult, pe);
		return anchorResult;
	}

	private static bool Validate(PeImage pe, Entry e, out Anchors.AnchorResult semantic)
	{
		Anchors.AnchorResult proof = (semantic = new Anchors.AnchorResult());
		if (e.FullSha != pe.Sha256 || e.CodeProof.Length == 0 || e.CodeProof != MakeCodeProof(pe, e))
		{
			return false;
		}
		if (e.RealtimeRevision != 4 || e.Shape != 3)
		{
			return false;
		}
		if (!RealtimeCodeLocator.Locate(pe, proof, e.MainHook) || proof.CritStore != e.CritStore || proof.CritStoreReg != e.CritStoreReg || proof.CritStoreLen != e.CritStoreLen || e.CritMode != "additive" || proof.CurrentHpDisp != e.CurrentHpDisp || proof.CritDisp != e.CritDisp || proof.MaxHpHook != e.MaxHpHook || proof.MaxHpHookLen != e.MaxHpHookLen || proof.MaxHpReg != e.MaxHpReg || proof.MaxHpAddReg != e.MaxHpAddReg || proof.MaxHpClampReg != e.MaxHpClampReg || proof.SpeedReg != e.SpeedReg || proof.SpeedDisp != e.SpeedDisp || proof.StoreStart != e.StoreStart || proof.MainHookLen != e.MainHookLen || proof.SpeedCapOfficial != e.SpeedCapOfficial || proof.HasteDisp != e.HasteDisp || proof.HasteStore != e.HasteStore || proof.HasteReg != e.HasteReg || proof.HasteStoreLen != e.HasteStoreLen || proof.RealtimeBodyStart != e.RealtimeBodyStart || proof.RealtimeBodyEnd != e.RealtimeBodyEnd || proof.Fields.Count != e.Fields.Count || e.Fields.Any((FieldDto f) => !proof.Fields.TryGetValue(f.K, out Anchors.FieldStore value) || value.Site != f.Site || value.Disp != f.Disp || value.Reg != f.Reg || value.Len != f.Len || value.CbIdx != f.Cb || value.FromSlot != f.Slot))
		{
			return false;
		}
		bool flag;
		switch (e.MaxHpReg)
		{
		default:
			flag = true;
			break;
		case 0:
		case 1:
		case 2:
		case 3:
		case 4:
		case 5:
		case 6:
		case 7:
		case 8:
		case 9:
		case 10:
		case 11:
		case 12:
		case 13:
		case 14:
		case 15:
			flag = false;
			break;
		}
		if (flag)
		{
			return false;
		}
		if (e.CritLoadLengths.Count != e.CritLoads.Count || e.CritLoadLengths.Any(delegate(int len)
		{
			bool flag2 = (uint)(len - 8) <= 1u;
			return !flag2;
		}))
		{
			return false;
		}
		byte[] d = pe.Data;
		if (InstructionIs(e.MainHook, Mnemonic.Minss) && InstructionIs(e.MaxHpHook, Mnemonic.Subss) && !(pe.SecOf(e.TalxpHook) != ".text"))
		{
			byte[] array = pe.Rd(e.TalxpHook, 5);
			if (array != null && array.Length == 5 && array[0] == 232 && e.TalxpCall == (uint)((int)(e.TalxpHook + 5) + pe.I32(e.TalxpHook + 1)) && !(pe.SecOf(e.TalxpCall) != ".text"))
			{
				FieldDto fieldDto = e.Fields.FirstOrDefault((FieldDto f) => f.K == "speed");
				if (fieldDto == null || !StoreOk(fieldDto))
				{
					return false;
				}
				foreach (FieldDto field in e.Fields)
				{
					if (!StoreOk(field))
					{
						return false;
					}
				}
				if (e.HasteStore != 0)
				{
					int hasteStoreLen = e.HasteStoreLen;
					if ((hasteStoreLen < 8 || hasteStoreLen > 9) ? true : false)
					{
						return false;
					}
					int num = pe.Rva2Off(e.HasteStore);
					int num2 = num + e.HasteStoreLen - 5;
					if (num < 0 || num2 + 5 > d.Length)
					{
						return false;
					}
					if (d[num] != 243 || d[num2 - 1] != 17 || (d[num2] & 0xC7) != 134)
					{
						return false;
					}
					if (BitConverter.ToInt32(d, num2 + 1) != e.HasteDisp)
					{
						return false;
					}
				}
				if (!DataTablesOk(pe, e))
				{
					return false;
				}
				return true;
			}
		}
		return false;
		bool InstructionIs(uint rva, Mnemonic expected)
		{
			int num3 = pe.Rva2Off(rva);
			if (num3 < 0 || num3 + 15 > d.Length)
			{
				return false;
			}
			Iced.Intel.Decoder.Create(64, new ByteArrayCodeReader(d, num3, 15)).Decode(out var instruction);
			return instruction.Mnemonic == expected;
		}
		bool StoreOk(FieldDto f)
		{
			int num3 = pe.Rva2Off(f.Site);
			if (num3 < 0 || num3 + f.Len > d.Length)
			{
				return false;
			}
			if (f.Reg < 0)
			{
				if (f.Len == 6 && d[num3] == 137 && d[num3 + 1] == 134)
				{
					return BitConverter.ToInt32(d, num3 + 2) == f.Disp;
				}
				return false;
			}
			if (d[num3] != 243)
			{
				return false;
			}
			int num4 = num3 + f.Len - 5;
			if (num4 < 0 || (d[num4] & 0xC7) != 134)
			{
				return false;
			}
			return BitConverter.ToInt32(d, num3 + f.Len - 4) == f.Disp;
		}
	}

	private static bool DataTablesOk(PeImage pe, Entry e)
	{
		if (e.DropTable != 0 && !DropTableLocator.IsValid(pe, e.DropTable))
		{
			return false;
		}
		if (e.RarityTable != 0)
		{
			float[] array = new float[6] { 1f, 1.7f, 2.5f, 3.5f, 4.6f, 4f };
			int num = 0;
			while (num < 6)
			{
				float? num2 = pe.F32(e.RarityTable + (uint)(num * 4));
				if (num2.HasValue)
				{
					float valueOrDefault = num2.GetValueOrDefault();
					if (!(Math.Abs(valueOrDefault - array[num]) > 0.0001f))
					{
						num++;
						continue;
					}
				}
				return false;
			}
		}
		if (e.ClassTable != 0)
		{
			byte[] array2 = new byte[9] { 1, 2, 3, 4, 5, 7, 8, 9, 11 };
			int num3 = pe.Rva2Off(e.ClassTable);
			if (num3 < 0 || num3 + 1296 > pe.Data.Length)
			{
				return false;
			}
			for (int i = 0; i < 9; i++)
			{
				if (pe.Data[num3 + i * 144 + 140] != array2[i])
				{
					return false;
				}
			}
		}
		if (e.JewelryGoldValue != 0)
		{
			float? num2 = pe.F32(e.JewelryGoldValue);
			if (num2.HasValue)
			{
				float valueOrDefault2 = num2.GetValueOrDefault();
				if (!(valueOrDefault2 <= 0f) && !(valueOrDefault2 > 100f))
				{
					goto IL_0123;
				}
			}
			return false;
		}
		goto IL_0123;
		IL_0123:
		return true;
	}

	public static void Record(PeImage pe, Anchors.AnchorResult a)
	{
		try
		{
			List<Entry> list = Load();
			string sha = Short(pe.Sha256);
			Entry entry = list.FirstOrDefault((Entry x) => x.Sha.Equals(sha, StringComparison.OrdinalIgnoreCase));
			bool num = entry == null;
			if (entry == null)
			{
				entry = new Entry
				{
					Sha = sha,
					FirstSeen = DateTime.Now.ToString("yyyy-MM-dd")
				};
				list.Add(entry);
			}
			entry.Size = pe.Size;
			entry.LastSeen = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
			if (entry.Label.Length == 0)
			{
				entry.Label = GuessLabel(pe);
			}
			entry.Shape = a.Shape;
			entry.RealtimeRevision = a.RealtimeRevision;
			entry.CurrentHpDisp = a.CurrentHpDisp;
			entry.CritDisp = a.CritDisp;
			entry.RealtimeBodyStart = a.RealtimeBodyStart;
			entry.RealtimeBodyEnd = a.RealtimeBodyEnd;
			entry.StoreStart = a.StoreStart;
			entry.MainHook = a.MainHook;
			entry.MainHookLen = a.MainHookLen;
			entry.SpeedReg = a.SpeedReg;
			entry.SpeedCopyHex = ((a.SpeedCopy.Length != 0) ? Convert.ToHexString(a.SpeedCopy) : "");
			entry.SpeedDisp = a.SpeedDisp;
			entry.SpeedCapOfficial = a.SpeedCapOfficial;
			entry.MaxHpHook = a.MaxHpHook;
			entry.MaxHpHookLen = a.MaxHpHookLen;
			entry.MaxHpReg = a.MaxHpReg;
			entry.MaxHpAddReg = a.MaxHpAddReg;
			entry.MaxHpClampReg = a.MaxHpClampReg;
			entry.TalxpHook = a.TalxpHook;
			entry.TalxpCall = a.TalxpCall;
			entry.CritMode = a.CritMode;
			entry.CritStore = a.CritStore;
			entry.CritStoreReg = a.CritStoreReg;
			entry.CritStoreLen = a.CritStoreLen;
			entry.CritLoads = a.CritLoads.Select(((uint Site, int Len) c) => c.Site).ToList();
			entry.CritLoadLengths = a.CritLoads.Select(((uint Site, int Len) c) => c.Len).ToList();
			entry.DropTable = a.DropTable;
			entry.RarityTable = a.RarityTable;
			entry.ClassTable = a.ClassTable;
			entry.JewelryGoldValue = a.JewelryGoldValue;
			entry.RaceTable = a.RaceTable;
			entry.PlayerHook = a.PlayerHook;
			entry.PlayerGoldDisp = a.PlayerGoldDisp;
			entry.PlayerRerollDisp = a.PlayerRerollDisp;
			entry.PlayerLayoutRevision = a.PlayerLayoutRevision;
			entry.PlayerBanishDisp = a.PlayerBanishDisp;
			entry.CaveRva = a.CaveRva;
			entry.CaveAlloc = a.CaveAlloc;
			entry.HasteDisp = a.HasteDisp;
			entry.HasteStore = a.HasteStore;
			entry.HasteStoreLen = a.HasteStoreLen;
			entry.HasteReg = a.HasteReg;
			entry.Fields = (from f in a.Fields.Values
				select new FieldDto
				{
					K = f.Key,
					Site = f.Site,
					Reg = f.Reg,
					Disp = f.Disp,
					Len = f.Len,
					Slot = f.FromSlot,
					Cb = f.CbIdx
				} into f
				orderby f.Disp
				select f).ToList();
			entry.FullSha = pe.Sha256;
			entry.CodeProof = MakeCodeProof(pe, entry);
			if (num)
			{
				entry.Note = "自动登记";
			}
			SaveAll(list);
		}
		catch
		{
		}
	}

	private static string MakeCodeProof(PeImage pe, Entry e)
	{
		IOrderedEnumerable<uint> source = from v in (from v in new uint[5] { e.MainHook, e.MaxHpHook, e.TalxpHook, e.CritStore, e.HasteStore }.Concat(e.CritLoads).Concat(e.Fields.Select((FieldDto f) => f.Site))
				where v != 0
				select v).Distinct()
			orderby v
			select v;
		return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
		{
			Shape = e.Shape,
			RealtimeRevision = e.RealtimeRevision,
			CurrentHpDisp = e.CurrentHpDisp,
			CritDisp = e.CritDisp,
			RealtimeBodyStart = e.RealtimeBodyStart,
			RealtimeBodyEnd = e.RealtimeBodyEnd,
			MainHook = e.MainHook,
			MainHookLen = e.MainHookLen,
			SpeedReg = e.SpeedReg,
			StoreStart = e.StoreStart,
			SpeedCopyHex = e.SpeedCopyHex,
			SpeedDisp = e.SpeedDisp,
			SpeedCapOfficial = e.SpeedCapOfficial,
			MaxHpHook = e.MaxHpHook,
			MaxHpHookLen = e.MaxHpHookLen,
			MaxHpReg = e.MaxHpReg,
			MaxHpAddReg = e.MaxHpAddReg,
			MaxHpClampReg = e.MaxHpClampReg,
			TalxpHook = e.TalxpHook,
			TalxpCall = e.TalxpCall,
			CritMode = e.CritMode,
			CritStore = e.CritStore,
			CritStoreReg = e.CritStoreReg,
			CritStoreLen = e.CritStoreLen,
			CritLoads = e.CritLoads,
			CritLoadLengths = e.CritLoadLengths,
			HasteDisp = e.HasteDisp,
			HasteStore = e.HasteStore,
			HasteStoreLen = e.HasteStoreLen,
			HasteReg = e.HasteReg,
			Fields = e.Fields,
			CaveRva = e.CaveRva,
			CaveAlloc = e.CaveAlloc,
			Bytes = source.Select((uint v) => new
			{
				Rva = v,
				Data = Convert.ToHexString(pe.Rd(v, 16))
			}).ToArray()
		})));
	}

	public static string MarkVerified(PeImage pe, string note)
	{
		List<Entry> list = Load();
		string sha = Short(pe.Sha256);
		Entry entry = list.FirstOrDefault((Entry x) => x.Sha.Equals(sha, StringComparison.OrdinalIgnoreCase));
		if (entry == null)
		{
			return "还没有这个版本的档案, 先跑一次 --plan";
		}
		entry.Verified = true;
		entry.Note = (string.IsNullOrWhiteSpace(note) ? ("实测通过 " + DateTime.Now.ToString("yyyy-MM-dd")) : note);
		entry.LastSeen = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
		SaveAll(list);
		return $"已标记 {entry.Label}({entry.Sha}) 为实测通过: {entry.Note}";
	}

	private static string GuessLabel(PeImage pe)
	{
		try
		{
			byte[] data = pe.Data;
			byte[] bytes = Encoding.ASCII.GetBytes("0.1");
			for (int i = 0; i + 8 < data.Length; i++)
			{
				if (data[i] == bytes[0] && data[i + 1] == bytes[1] && data[i + 2] == bytes[2])
				{
					int j;
					for (j = i; j < data.Length && (char.IsDigit((char)data[j]) || data[j] == 46); j++)
					{
					}
					string text = Encoding.ASCII.GetString(data, i, j - i);
					string[] array = text.Split('.');
					if (array.Length == 3 && array[1].Length >= 2 && int.TryParse(array[1], out var result) && result >= 100)
					{
						return text;
					}
				}
			}
		}
		catch
		{
		}
		return $"{pe.Size / 1024 / 1024}MB";
	}
}
