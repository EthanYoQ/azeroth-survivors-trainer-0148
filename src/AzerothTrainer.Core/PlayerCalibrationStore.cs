using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace AzerothTrainer.Core;

public static class PlayerCalibrationStore
{
	public sealed class Entry
	{
		public int Schema { get; set; } = 1;

		public string Sha { get; set; } = "";

		public int MaxHp { get; set; }

		public string Field { get; set; } = "";

		public int Offset { get; set; }

		public int[] Values { get; set; } = Array.Empty<int>();
	}

	public static string FilePath => Path.Combine(Features.SettingsDir, "player-calibrations.json");

	public static bool Valid(Entry e, string sha, int hp)
	{
		bool flag = e != null && e.Schema == 1 && sha.Length == 64 && string.Equals(e.Sha, sha, StringComparison.OrdinalIgnoreCase) && e.MaxHp == hp;
		if (flag)
		{
			bool flag2;
			switch (e.Field)
			{
			case "gold":
			case "reroll":
			case "banish":
				flag2 = true;
				break;
			default:
				flag2 = false;
				break;
			}
			flag = flag2;
		}
		if (flag && PlayerCalibration.ValidOffset(e.Offset, hp) && e.Values != null && e.Values.Length == 3 && e.Values.Distinct().Count() == 3)
		{
			return e.Values.All((int v) => v >= 0 && v <= ((e.Field == "gold") ? 1000000000 : 65535));
		}
		return false;
	}

	private static List<Entry> Read(string path)
	{
		try
		{
			return JsonSerializer.Deserialize<List<Entry>>(File.ReadAllText(path)) ?? new List<Entry>();
		}
		catch
		{
			return new List<Entry>();
		}
	}

	public static List<Entry> Load(string sha, int hp, string? path = null)
	{
		return (from e in Read(path ?? FilePath)
			where Valid(e, sha, hp)
			group e by e.Field into g
			where g.Count() == 1
			select g.Single() into e
			group e by e.Offset into g
			where g.Count() == 1
			select g.Single()).ToList();
	}

	public static void Save(Entry entry, string? path = null)
	{
		if (!Valid(entry, entry.Sha, entry.MaxHp))
		{
			throw new InvalidDataException("校准数据不完整。");
		}
		if (path == null)
		{
			path = FilePath;
		}
		List<Entry> list = Read(path);
		list.RemoveAll((Entry e) => e != null && string.Equals(e.Sha, entry.Sha, StringComparison.OrdinalIgnoreCase) && e.Field == entry.Field);
		list.Add(entry);
		Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
		string text = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
		try
		{
			File.WriteAllText(text, JsonSerializer.Serialize(list, new JsonSerializerOptions
			{
				WriteIndented = true
			}));
			File.Move(text, path, overwrite: true);
		}
		finally
		{
			if (File.Exists(text))
			{
				File.Delete(text);
			}
		}
	}
}
