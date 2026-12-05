using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AzerothTrainer.Core;

public static class GameAchievementReader
{
	private sealed record Snapshot(int Revision, string GameSha256, string ContentSha256, AchievementEntry[] Entries);

	private const int Revision = 1;

	private static readonly Regex JsonStart = new Regex("\\{\\s*\"game\\.title\"\\s*:", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2L));

	public const string FirstSync = "首次同步请同时打开修改器和所选游戏，进入主菜单；同步后关闭游戏再读档";

	private static string CachePath(string sha)
	{
		return Path.Combine(Features.SettingsDir, "achievement-catalogs", sha + ".json");
	}

	private static string Digest(AchievementEntry[] rows)
	{
		return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(rows)));
	}

	public static AchievementDirectory Load(string? path)
	{
		ScholomanceCatalog catalog;
		return Load(path, out catalog);
	}

	public static AchievementDirectory Load(string? path, out ScholomanceCatalog? catalog)
	{
		catalog = null;
		if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
		{
			return AchievementDirectory.Empty("请选择游戏路径并重新读取");
		}
		try
		{
			PeImage peImage = OpenImage(path);
			try
			{
				(string, uint, uint, uint, uint) tuple = peImage.Sections.Single<(string, uint, uint, uint, uint)>(((string Name, uint Va, uint VSize, uint Raw, uint RSize) s) => s.Name == ".rdata");
				catalog = ReadEquipmentLocale(peImage.Data.AsSpan((int)tuple.Item4, (int)tuple.Item5).ToArray());
			}
			catch (Exception ex) when (((ex is ArgumentException || ex is InvalidOperationException || ex is RegexMatchTimeoutException) ? 1 : 0) != 0)
			{
				catalog = null;
			}
			return LoadSnapshot(peImage.Sha256);
		}
		catch (Exception ex2) when (((ex2 is IOException || ex2 is UnauthorizedAccessException || ex2 is ArgumentException || ex2 is InvalidDataException || ex2 is InvalidOperationException || ex2 is JsonException || ex2 is RegexMatchTimeoutException || ex2 is IndexOutOfRangeException || ex2 is OverflowException) ? 1 : 0) != 0)
		{
			return AchievementDirectory.Empty("游戏目录读取失败：" + ex2.Message);
		}
	}

	private static PeImage OpenImage(string path)
	{
		long length = new FileInfo(path).Length;
		if ((length < 1024 || length > 536870912) ? true : false)
		{
			throw new InvalidDataException("游戏文件大小异常");
		}
		return new PeImage(path);
	}

	private static AchievementDirectory LoadSnapshot(string sha)
	{
		string text = CachePath(sha);
		if (!File.Exists(text))
		{
			return AchievementDirectory.Empty("首次同步请同时打开修改器和所选游戏，进入主菜单；同步后关闭游戏再读档");
		}
		if (new FileInfo(text).Length > 8388608)
		{
			throw new InvalidDataException("成就缓存超过读取上限");
		}
		Snapshot snapshot = JsonSerializer.Deserialize<Snapshot>(File.ReadAllBytes(text));
		if ((object)snapshot != null && snapshot.Revision == 1 && !(snapshot.GameSha256 != sha))
		{
			AchievementEntry[] entries = snapshot.Entries;
			if (entries != null)
			{
				int num = entries.Length;
				if (num >= 3 && num <= 4096 && !entries.Any((AchievementEntry x) => x == null || !RuntimeAchievementTable.ValidId(x.Id) || string.IsNullOrWhiteSpace(x.Name) || string.IsNullOrWhiteSpace(x.Description) || string.IsNullOrWhiteSpace(x.Category)) && entries.Select((AchievementEntry x) => x.Id).Distinct().Count() == entries.Length && !(Digest(entries) != snapshot.ContentSha256))
				{
					return new AchievementDirectory(entries, entries.Length, $"来自当前游戏的完整目录 · {entries.Length} 项")
					{
						GameHash = sha
					};
				}
			}
		}
		throw new InvalidDataException("成就缓存校验失败，请同时打开游戏和修改器重新同步");
	}

	public static AchievementDirectory Capture(string path, Process process)
	{
		ProcessModule processModule = process.MainModule ?? throw new InvalidOperationException("无法读取游戏主模块");
		if (!string.Equals(Path.GetFullPath(path), Path.GetFullPath(processModule.FileName), StringComparison.OrdinalIgnoreCase))
		{
			throw new InvalidDataException("运行中的游戏与所选路径不同");
		}
		PeImage peImage = OpenImage(path);
		(string, uint, uint, uint, uint) tuple = peImage.Sections.Single<(string, uint, uint, uint, uint)>(((string Name, uint Va, uint VSize, uint Raw, uint RSize) s) => s.Name == ".data");
		(string, uint, uint, uint, uint) tuple2 = peImage.Sections.Single<(string, uint, uint, uint, uint)>(((string Name, uint Va, uint VSize, uint Raw, uint RSize) s) => s.Name == ".rdata");
		uint item = tuple.Item3;
		bool flag = ((item < 24 || item > 33554432) ? true : false);
		if (flag || (ulong)((long)tuple.Item2 + (long)tuple.Item3) > (ulong)(uint)processModule.ModuleMemorySize || (ulong)((long)tuple2.Item2 + (long)tuple2.Item3) > (ulong)(uint)processModule.ModuleMemorySize)
		{
			throw new InvalidDataException("游戏模块段边界异常");
		}
		using ProcMem procMem = ProcMem.OpenReadOnly(process.Id);
		ulong num = (ulong)processModule.BaseAddress;
		ulong num2 = num + tuple.Item2;
		AchievementEntry[] array = RuntimeAchievementTable.Read(procMem.Read(num2, checked((int)tuple.Item3)), num2, num + tuple2.Item2, tuple2.Item3, procMem.ReadInto);
		string text = CachePath(peImage.Sha256);
		Directory.CreateDirectory(Path.GetDirectoryName(text));
		string text2 = text + "." + Guid.NewGuid().ToString("N") + ".tmp";
		try
		{
			File.WriteAllBytes(text2, JsonSerializer.SerializeToUtf8Bytes(new Snapshot(1, peImage.Sha256, Digest(array), array)));
			File.Move(text2, text, overwrite: true);
		}
		finally
		{
			File.Delete(text2);
		}
		return new AchievementDirectory(array, array.Length, $"已从游戏同步 {array.Length} 项成就，可关闭游戏并读取存档")
		{
			GameHash = peImage.Sha256
		};
	}

	private static ScholomanceCatalog? ReadEquipmentLocale(byte[] bytes)
	{
		ScholomanceCatalog result = null;
		bool flag = false;
		foreach (Match item in JsonStart.Matches(Encoding.Latin1.GetString(bytes)))
		{
			try
			{
				Utf8JsonReader reader = new Utf8JsonReader(bytes.AsSpan(item.Index, Math.Min(bytes.Length - item.Index, 2097152)));
				using JsonDocument jsonDocument = JsonDocument.ParseValue(ref reader);
				JsonElement rootElement = jsonDocument.RootElement;
				if (!(rootElement.GetProperty("game.title").GetString() != "艾泽拉斯幸存者"))
				{
					if (flag)
					{
						return null;
					}
					flag = true;
					result = ScholomanceCatalog.FromLocale((from p in rootElement.EnumerateObject()
						where p.Value.ValueKind == JsonValueKind.String
						select p).ToDictionary<JsonProperty, string, string>((JsonProperty p) => p.Name, (JsonProperty p) => p.Value.GetString(), StringComparer.Ordinal));
				}
			}
			catch (JsonException)
			{
			}
		}
		return result;
	}
}
