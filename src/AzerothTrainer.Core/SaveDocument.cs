using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace AzerothTrainer.Core;

public sealed class SaveDocument
{
	public List<string> Lines = new List<string>();

	public string SourcePath = "";

	public string[] RepairExcessCompanionInstincts()
	{
		string[] removed = CompanionRules.Excess(GetPerks());
		if (removed.Length == 0)
		{
			return removed;
		}
		int index = LineIndex("perk");
		string text = Lines[index];
		bool flag = text.EndsWith('\r');
		string[] array = text.TrimEnd('\r').Split('|');
		array[1] = string.Join(',', from token in array[1].Split(',')
			where !((ReadOnlySpan<string>)removed).Contains(token.Split(':', 2)[0].Trim())
			select token);
		Lines[index] = string.Join('|', array) + (flag ? "\r" : "");
		return removed;
	}

	public static SaveDocument Parse(string plaintext, string path = "")
	{
		return new SaveDocument
		{
			Lines = plaintext.Split('\n').ToList(),
			SourcePath = path
		};
	}

	public string Serialize()
	{
		return string.Join("\n", Lines);
	}

	private int LineIndex(string key)
	{
		for (int i = 0; i < Lines.Count; i++)
		{
			if (Lines[i].StartsWith(key + "|"))
			{
				return i;
			}
		}
		return -1;
	}

	private string[] Parts(string key)
	{
		int num = LineIndex(key);
		if (num < 0)
		{
			return Array.Empty<string>();
		}
		return Lines[num].Split('|');
	}

	private void SetLine(string key, string content)
	{
		int num = LineIndex(key);
		if (num >= 0)
		{
			Lines[num] = content;
		}
		else
		{
			Lines.Add(content);
		}
	}

	public HashSet<int> GetItems()
	{
		string[] array = Parts("items");
		HashSet<int> hashSet = new HashSet<int>();
		if (array.Length > 1)
		{
			string[] array2 = array[1].Split(',', StringSplitOptions.RemoveEmptyEntries);
			for (int i = 0; i < array2.Length; i++)
			{
				if (int.TryParse(array2[i].Trim(), out var result))
				{
					hashSet.Add(result);
				}
			}
		}
		return hashSet;
	}

	public void SetItems(IEnumerable<int> ids)
	{
		HashSet<int> wanted = ids.ToHashSet();
		HashSet<int> items = GetItems();
		if (!items.SetEquals(wanted))
		{
			int num = LineIndex("items");
			string text = ((num < 0) ? "items|" : Lines[num]);
			string[] array = text.TrimEnd('\r').Split('|');
			int result;
			IEnumerable<string> values = (from t in array[1].Split(',', StringSplitOptions.RemoveEmptyEntries)
				where !int.TryParse(t.Trim(), out result) || wanted.Contains(result)
				select t).Concat(from id in wanted.Except(items).Order()
				select id.ToString());
			array[1] = string.Join(',', values);
			SetLine("items", string.Join('|', array) + (text.EndsWith('\r') ? "\r" : ""));
		}
	}

	public HashSet<int> GetHeroClassIds()
	{
		HashSet<int> hashSet = new HashSet<int>();
		foreach (string line in Lines)
		{
			if (line.StartsWith("hero|"))
			{
				string[] array = line.Split('|');
				if (array.Length >= 2 && int.TryParse(array[1], out var result) && result > 0)
				{
					hashSet.Add(result);
				}
			}
		}
		return hashSet;
	}

	public List<(int classId, long xp)> GetTalents()
	{
		List<(int, long)> list = new List<(int, long)>();
		foreach (string line in Lines)
		{
			if (line.StartsWith("talent|"))
			{
				string[] array = line.Split('|');
				if (array.Length >= 3 && int.TryParse(array[1], out var result) && long.TryParse(array[2], out var result2))
				{
					list.Add((result, result2));
				}
			}
		}
		return list;
	}

	public void SetTalentXp(int classId, long xp)
	{
		for (int i = 0; i < Lines.Count; i++)
		{
			if (Lines[i].StartsWith("talent|"))
			{
				string[] array = Lines[i].Split('|');
				if (array.Length >= 3 && array[1] == classId.ToString())
				{
					array[2] = xp.ToString();
					Lines[i] = string.Join("|", array);
					return;
				}
			}
		}
		Lines.Add($"talent|{classId}|{xp}|");
	}

	public string GetRaw(string key)
	{
		int num = LineIndex(key);
		if (num < 0)
		{
			return "";
		}
		return Lines[num];
	}

	public void SetRaw(string key, string content)
	{
		SetLine(key, content);
	}

	public Dictionary<string, long> GetStats()
	{
		Dictionary<string, long> dictionary = new Dictionary<string, long>();
		string[] array = Parts("stat");
		if (array.Length > 1)
		{
			string[] array2 = array[1].Split(',', StringSplitOptions.RemoveEmptyEntries);
			for (int i = 0; i < array2.Length; i++)
			{
				string[] array3 = array2[i].Split('=', 2);
				if (array3.Length == 2 && long.TryParse(array3[1].Trim(), out var result))
				{
					dictionary[array3[0].Trim()] = result;
				}
			}
		}
		return dictionary;
	}

	public void SetStats(Dictionary<string, long> stats)
	{
		long result;
		List<string> source = (from kv in GetRaw("stat").Split('|').Skip(1).FirstOrDefault("")?.Split(',')
			where !kv.Contains('=') || !long.TryParse(kv.Split('=', 2)[1], out result)
			select kv).ToList() ?? new List<string>();
		IEnumerable<string> first = from kv in stats
			orderby kv.Key
			select $"{kv.Key}={kv.Value}";
		SetLine("stat", "stat|" + string.Join(",", first.Concat(source.Where((string k) => k.Length > 0))));
	}

	public Dictionary<string, int> GetPerks()
	{
		Dictionary<string, int> dictionary = new Dictionary<string, int>(StringComparer.Ordinal);
		string[] array = Parts("perk");
		if (array.Length > 1)
		{
			string[] array2 = array[1].Split(',', StringSplitOptions.RemoveEmptyEntries);
			for (int i = 0; i < array2.Length; i++)
			{
				string[] array3 = array2[i].Split(':', 2);
				if (array3.Length == 2 && int.TryParse(array3[1].Trim(), out var result))
				{
					dictionary[array3[0].Trim()] = result;
				}
			}
		}
		return dictionary;
	}

	public void SetPerks(Dictionary<string, int> levels)
	{
		IEnumerable<string> second = from kv in GetPerks()
			where !levels.ContainsKey(kv.Key)
			select $"{kv.Key}:{kv.Value}";
		IEnumerable<string> values = (from kv in levels.Where<KeyValuePair<string, int>>((KeyValuePair<string, int> kv) => kv.Value > 0).OrderBy<KeyValuePair<string, int>, string>((KeyValuePair<string, int> kv) => kv.Key, StringComparer.Ordinal)
			select $"{kv.Key}:{kv.Value}").Concat(second);
		SetLine("perk", "perk|" + string.Join(",", values));
	}

	private int ClassLineIndex(string key, int classId)
	{
		return Lines.FindIndex(delegate(string line)
		{
			string[] array = line.Split('|');
			int result;
			return array.Length >= 3 && array[0] == key && int.TryParse(array[1], out result) && result == classId;
		});
	}

	public string GetOpenRegion(int classId)
	{
		int num = ClassLineIndex("open", classId);
		if (num >= 0)
		{
			return Lines[num].TrimEnd('\r').Split('|')[2];
		}
		return ProgressionCatalog.Zones[0].Id;
	}

	public void UnlockAllRegions(int classId)
	{
		if (ItemCatalog.Find(classId) == null)
		{
			throw new ArgumentOutOfRangeException("classId");
		}
		string current = GetOpenRegion(classId);
		if (!ProgressionCatalog.Zones.Any((ProgressionCatalog.Zone z) => z.Id == current))
		{
			throw new InvalidDataException("存在未识别的区域进度，已保留原值: " + current);
		}
		string id = ProgressionCatalog.Zones[^1].Id;
		if (current != id)
		{
			SetClassValue("open", classId, id);
		}
	}

	public void SetOpenRegion(int classId, string zone)
	{
		if (ItemCatalog.Find(classId) == null)
		{
			throw new ArgumentOutOfRangeException("classId");
		}
		if (!ProgressionCatalog.Zones.Any((ProgressionCatalog.Zone z) => z.Id == zone))
		{
			throw new InvalidDataException("未识别的区域: " + zone);
		}
		string current = GetOpenRegion(classId);
		if (!ProgressionCatalog.Zones.Any((ProgressionCatalog.Zone z) => z.Id == current))
		{
			throw new InvalidDataException("存在未识别的区域进度，已保留原值: " + current);
		}
		if (current != zone)
		{
			SetClassValue("open", classId, zone);
		}
	}

	public void SetPerkValues(Dictionary<string, int> changes)
	{
		if (changes.Count == 0)
		{
			return;
		}
		if (changes.Any<KeyValuePair<string, int>>((KeyValuePair<string, int> kv) => PerkCatalog.Find(kv.Key) == null || kv.Value < 0 || kv.Value > PerkCatalog.Find(kv.Key).MaxEdit))
		{
			throw new ArgumentOutOfRangeException("changes");
		}
		int num = LineIndex("perk");
		string obj = ((num < 0) ? "perk|" : Lines[num]);
		bool flag = obj.EndsWith('\r');
		string[] array = obj.TrimEnd('\r').Split('|');
		if (array.Length < 2)
		{
			throw new InvalidDataException("存档行格式异常: perk");
		}
		Dictionary<string, int> dictionary = new Dictionary<string, int>(changes, StringComparer.Ordinal);
		List<string> list = new List<string>();
		string[] array2 = array[1].Split(',', StringSplitOptions.RemoveEmptyEntries);
		foreach (string text in array2)
		{
			string text2 = text.Split(':', 2)[0];
			int value;
			if (!changes.ContainsKey(text2))
			{
				list.Add(text);
			}
			else if (dictionary.Remove(text2, out value) && value > 0)
			{
				list.Add($"{text2}:{value}");
			}
		}
		list.AddRange(from kv in dictionary
			where kv.Value > 0
			select $"{kv.Key}:{kv.Value}");
		array[1] = string.Join(',', list);
		SetLine("perk", string.Join('|', array) + (flag ? "\r" : ""));
	}

	public long GetMarks(int classId)
	{
		int num = ClassLineIndex("marks", classId);
		if (num < 0 || !long.TryParse(Lines[num].Split('|')[2], out var result))
		{
			return 0L;
		}
		return result;
	}

	public void SetMarks(int classId, long value)
	{
		if (classId <= 0 || value < 0 || value > uint.MaxValue)
		{
			throw new ArgumentOutOfRangeException();
		}
		SetClassValue("marks", classId, value.ToString(CultureInfo.InvariantCulture));
	}

	private void SetClassValue(string key, int classId, string value)
	{
		int num = ClassLineIndex(key, classId);
		if (num < 0)
		{
			Lines.Add($"{key}|{classId}|{value}");
		}
		else
		{
			bool flag = Lines[num].EndsWith('\r');
			string[] array = Lines[num].TrimEnd('\r').Split('|');
			array[2] = value;
			Lines[num] = string.Join('|', array) + (flag ? "\r" : "");
		}
	}

	public HashSet<int> GetProgressionClassIds()
	{
		HashSet<int> heroClassIds = GetHeroClassIds();
		heroClassIds.UnionWith(from t in GetTalents()
			select t.classId);
		foreach (string line in Lines)
		{
			string[] array = line.Split('|');
			bool flag = array.Length >= 3;
			if (flag)
			{
				bool flag2;
				switch (array[0])
				{
				case "marks":
				case "hbeat":
				case "open":
					flag2 = true;
					break;
				default:
					flag2 = false;
					break;
				}
				flag = flag2;
			}
			if (flag && int.TryParse(array[1], out var result) && result > 0)
			{
				heroClassIds.Add(result);
			}
		}
		return heroClassIds;
	}

	public Dictionary<string, long> GetHeroicLevels(int classId)
	{
		int num = ClassLineIndex("hbeat", classId);
		return ReadMap((num < 0) ? "" : Lines[num].Split('|')[2], ':');
	}

	public void SetHeroicLevel(int classId, string zone, int level)
	{
		bool flag = classId <= 0 || !ProgressionCatalog.Zones.Any((ProgressionCatalog.Zone z) => z.Id == zone);
		if (!flag)
		{
			bool flag2 = ((level < 0 || level > 5) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			throw new ArgumentOutOfRangeException();
		}
		int num = ClassLineIndex("hbeat", classId);
		string old = ((num < 0) ? "" : Lines[num].TrimEnd('\r').Split('|')[2]);
		SetClassValue("hbeat", classId, PatchMap(old, ':', new Dictionary<string, long> { [zone] = level }));
		if (level > 0)
		{
			int num2 = ClassLineIndex("beat", classId);
			string text = ((num2 < 0) ? "" : Lines[num2].TrimEnd('\r').Split('|')[2]);
			if (!((ReadOnlySpan<string>)text.Split(',')).Contains(zone, (IEqualityComparer<string>?)StringComparer.Ordinal))
			{
				SetClassValue("beat", classId, text + ((text.Length == 0 || text.EndsWith(',')) ? "" : ",") + zone);
			}
		}
	}

	private static Dictionary<string, long> ReadMap(string value, char separator)
	{
		Dictionary<string, long> dictionary = new Dictionary<string, long>(StringComparer.Ordinal);
		string[] array = value.Split(',');
		for (int i = 0; i < array.Length; i++)
		{
			string[] array2 = array[i].Split(separator, 2);
			if (array2.Length == 2 && long.TryParse(array2[1], out var result))
			{
				dictionary[array2[0]] = result;
			}
		}
		return dictionary;
	}

	private static string PatchMap(string old, char separator, Dictionary<string, long> changes)
	{
		Dictionary<string, long> dictionary = new Dictionary<string, long>(changes, StringComparer.Ordinal);
		List<string> list = new List<string>();
		string[] array = old.Split(',', StringSplitOptions.RemoveEmptyEntries);
		foreach (string text in array)
		{
			string text2 = text.Split(separator, 2)[0];
			if (changes.TryGetValue(text2, out var value))
			{
				if (dictionary.Remove(text2))
				{
					list.Add($"{text2}{separator}{value}");
				}
			}
			else
			{
				list.Add(text);
			}
		}
		list.AddRange(dictionary.Select((KeyValuePair<string, long> kv) => $"{kv.Key}{separator}{kv.Value}"));
		return string.Join(',', list);
	}

	private void PatchGlobalMap(string key, char separator, Dictionary<string, long> changes)
	{
		if (changes.Count != 0)
		{
			int num = LineIndex(key);
			string obj = ((num < 0) ? (key + "|") : Lines[num]);
			bool flag = obj.EndsWith('\r');
			string[] array = obj.TrimEnd('\r').Split('|');
			if (array.Length < 2)
			{
				throw new InvalidDataException("存档行格式异常: " + key);
			}
			array[1] = PatchMap(array[1], separator, changes);
			SetLine(key, string.Join('|', array) + (flag ? "\r" : ""));
		}
	}

	public void SetStatValues(Dictionary<string, long> changes)
	{
		if (changes.Any<KeyValuePair<string, long>>((KeyValuePair<string, long> kv) => !ProgressionCatalog.Stats.Any((ProgressionCatalog.Stat s) => s.Id == kv.Key) || kv.Value < 0))
		{
			throw new ArgumentOutOfRangeException("changes");
		}
		PatchGlobalMap("stat", '=', changes);
	}

	public HashSet<string> GetAchievements()
	{
		return new HashSet<string>(GetRaw("ach").TrimEnd('\r').Split('|').Skip(1)
			.FirstOrDefault("")
			.Split(',', StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);
	}

	public void SetAchievementChoices(Dictionary<string, bool> changes, IReadOnlyCollection<AchievementEntry> catalog)
	{
		if (changes.Count != 0)
		{
			if (changes.Keys.Any((string id) => !RuntimeAchievementTable.ValidId(id) || !catalog.Any((AchievementEntry a) => a.Id == id)))
			{
				throw new ArgumentOutOfRangeException("changes");
			}
			int num = LineIndex("ach");
			string obj = ((num < 0) ? "ach|" : Lines[num]);
			bool flag = obj.EndsWith('\r');
			string[] array = obj.TrimEnd('\r').Split('|');
			List<string> list = (from t in array[1].Split(',', StringSplitOptions.RemoveEmptyEntries)
				where !changes.ContainsKey(t)
				select t).ToList();
			list.AddRange(from kv in changes
				where kv.Value
				select kv.Key);
			array[1] = string.Join(',', list);
			SetLine("ach", string.Join('|', array) + (flag ? "\r" : ""));
		}
	}
}
