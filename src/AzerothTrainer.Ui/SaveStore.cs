using System;
using System.Diagnostics;
using System.IO;
using AzerothTrainer.Core;

namespace AzerothTrainer.Ui;

internal sealed class SaveStore
{
	public Func<string> ExePath = () => "";

	private readonly string? _path;

	public SaveDocument? Doc { get; private set; }

	public bool Loaded => Doc != null;

	public string Path => _path ?? SaveDiag.DefaultSavePath;

	public static bool GameRunning => Process.GetProcessesByName("AzerothSurvivors").Length != 0;

	public string Summary
	{
		get
		{
			try
			{
				return SaveDiag.Summary(Path, ExePath());
			}
			catch (Exception ex)
			{
				return "诊断失败: " + ex.Message;
			}
		}
	}

	public SaveStore(string? path = null)
	{
		_path = path;
	}

	public void Load()
	{
		if (GameRunning)
		{
			throw new InvalidOperationException("游戏还在运行，请先关闭再编辑存档。");
		}
		ItemCatalog.Reload(ExePath());
		SaveCrypto.SaveBlob saveBlob = SaveCrypto.Load(Path);
		Doc = SaveDocument.Parse(saveBlob.Plaintext, Path);
	}

	public string Commit(Action<SaveDocument> mutate)
	{
		if (Doc == null)
		{
			throw new InvalidOperationException("先读取存档。");
		}
		if (GameRunning)
		{
			throw new InvalidOperationException("游戏还在运行，请先关闭再写回。");
		}
		SaveDocument saveDocument = SaveDocument.Parse(Doc.Serialize(), Path);
		mutate(saveDocument);
		string text = SaveCrypto.Save(Path, saveDocument.Serialize());
		Doc = saveDocument;
		if (text == null)
		{
			text = "";
		}
		return text;
	}

	public string Backup()
	{
		if (!File.Exists(Path))
		{
			throw new InvalidOperationException("存档不存在: " + Path);
		}
		string text = Path + ".manual-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
		File.Copy(Path, text, overwrite: false);
		return text;
	}
}
