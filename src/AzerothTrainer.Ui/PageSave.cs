using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Windows.Forms;
using AzerothTrainer.Core;

namespace AzerothTrainer.Ui;

internal class PageSave : BufferedPanel
{
	private const int RailW = 160;

	private const int W = 552;

	private readonly Trainer _t;

	private readonly SaveStore _store;

	private readonly SideRail _rail;

	private readonly Label _title;

	private readonly Label _subtitle;

	private readonly Label _fileLine;

	private readonly FlatBtn _load;

	private readonly ScrollBox _scroll;

	private readonly Panel[] _sections;

	private bool _sync;

	public Action<string, Color>? Status;

	private readonly Dictionary<int, HashSet<int>> _gear = new Dictionary<int, HashSet<int>>();

	private readonly Dictionary<string, List<(Chip Chip, int Id)>> _groups = new Dictionary<string, List<(Chip, int)>>();

	private readonly Dictionary<int, NumBox> _talentBoxes = new Dictionary<int, NumBox>();

	private readonly Dictionary<int, long> _talentOrig = new Dictionary<int, long>();

	private readonly Dictionary<string, NumBox> _perkBoxes = new Dictionary<string, NumBox>();

	private readonly Dictionary<string, Pips[]> _perkPips = new Dictionary<string, Pips[]>(StringComparer.Ordinal);

	private readonly Dictionary<int, double> _marksDraft = new Dictionary<int, double>();

	private readonly Dictionary<int, long> _marksOrig = new Dictionary<int, long>();

	private readonly Dictionary<(int Cls, string Zone), int> _stars = new Dictionary<(int, string), int>();

	private readonly Dictionary<(int Cls, string Zone), int> _starsOrig = new Dictionary<(int, string), int>();

	private readonly HashSet<(int Cls, string Zone)> _editedStars = new HashSet<(int, string)>();

	private readonly Dictionary<string, double> _statDisplay = new Dictionary<string, double>();

	private readonly Dictionary<string, double> _perkDisplay = new Dictionary<string, double>();

	private readonly Dictionary<int, double> _talentDisplay = new Dictionary<int, double>();

	private readonly Dictionary<int, double> _marksDisplay = new Dictionary<int, double>();

	private readonly HashSet<string> _achSel = new HashSet<string>(StringComparer.Ordinal);

	private readonly HashSet<string> _achOrig = new HashSet<string>(StringComparer.Ordinal);

	private readonly Dictionary<string, NumBox> _statBoxes = new Dictionary<string, NumBox>();

	private readonly Dictionary<Control, Label> _hints = new Dictionary<Control, Label>();

	private readonly Dictionary<int, int> _open = new Dictionary<int, int>();

	private readonly Dictionary<int, int> _openOrig = new Dictionary<int, int>();

	private readonly HashSet<int> _openUnknown = new HashSet<int>();

	private BufferedPanel _gearHost;

	private BufferedPanel _talentHost;

	private BufferedPanel _marksHost;

	private BufferedPanel _marksChips;

	private BufferedPanel _achHost;

	private BufferedPanel _regionHost;

	private BufferedPanel _regionChips;

	private NumBox _marksBox;

	private Label _perkWarn;

	private FlatBtn _repair;

	private Label _achCount;

	private Label _regionNote;

	private Label _statNote;

	private readonly List<(string Zone, StarBox[] Boxes)> _starRows = new List<(string, StarBox[])>();

	private readonly List<(int Index, ToggleSwitch Tg)> _regionToggles = new List<(int, ToggleSwitch)>();

	private int _gearClass;

	private ScholomanceCatalog? _scholomance;

	private ProgressionCatalog.Zone[] _zones = ProgressionCatalog.LegacyZones;

	private readonly HashSet<int> _originalGear = new HashSet<int>();

	private static readonly int[] ClassicTiers = new int[6] { 0, 1, 2, 3, 4, 5 };

	private static readonly int[] ExpandedTiers = new int[7] { 0, 1, 2, 3, 4, 6, 5 };

	private int _marksClass;

	private int _regionClass;

	private Label? _achievementSource;

	private AchievementDirectory _achDirectory = AchievementDirectory.Empty("首次同步请同时打开修改器和所选游戏，进入主菜单；同步后关闭游戏再读档");

	private string _achCat = "全部";

	private TextBox _achSearch;

	private static readonly ToolTip _tip = new ToolTip
	{
		AutoPopDelay = 12000,
		InitialDelay = 350
	};

	public int ContentHeight => 606;

	private int[] TiersFor(ItemCatalog.Cls cls)
	{
		if (_scholomance?.Name(cls.En, cls.SlotCount - 1) == null)
		{
			return ClassicTiers;
		}
		return ExpandedTiers;
	}

	public PageSave(Trainer t, SaveStore store)
	{
		_t = t;
		_store = store;
		BackColor = Skin.AppBg;
		_rail = new SideRail(new string[7] { "装备解锁", "天赋经验", "特权等级", "印记与星级", "中文成就", "生涯统计", "区域解锁" })
		{
			Dock = DockStyle.Left,
			Width = 160,
			Padding = new Padding(0, 10, 0, 0)
		};
		_rail.SelectedChanged += delegate
		{
			ShowSection(_rail.SelectedIndex);
		};
		BufferedPanel host = new BufferedPanel
		{
			Dock = DockStyle.Fill,
			BackColor = Skin.AppBg
		};
		BufferedPanel bufferedPanel = new BufferedPanel
		{
			Dock = DockStyle.Top,
			Height = 66,
			BackColor = Skin.AppBg
		};
		_title = new Label
		{
			Text = "装备解锁",
			ForeColor = Skin.GoldText,
			Font = Skin.F(12f, bold: true),
			AutoSize = false,
			BackColor = Color.Transparent,
			TextAlign = ContentAlignment.MiddleLeft,
			Location = new Point(18, 12),
			Size = new Size(190, 24)
		};
		_subtitle = new Label
		{
			Text = "",
			ForeColor = Skin.TextSub,
			Font = Skin.F(9f),
			AutoSize = false,
			BackColor = Color.Transparent,
			TextAlign = ContentAlignment.MiddleLeft,
			Location = new Point(18, 38),
			Size = new Size(430, 18)
		};
		_fileLine = new Label
		{
			Text = "",
			ForeColor = Skin.TextMute,
			Font = Skin.F(9f),
			AutoSize = false,
			BackColor = Color.Transparent,
			TextAlign = ContentAlignment.MiddleRight,
			Location = new Point(150, 12),
			Size = new Size(320, 22)
		};
		_load = new FlatBtn("读取存档", BtnKind.Primary, 9f, 92)
		{
			Anchor = (AnchorStyles.Top | AnchorStyles.Right)
		};
		_load.Click += delegate
		{
			LoadSave();
		};
		bufferedPanel.Controls.AddRange(_title, _subtitle, _fileLine, _load);
		_scroll = new ScrollBox
		{
			Dock = DockStyle.Fill,
			Padding = new Padding(18, 0, 12, 14)
		};
		_sections = new Panel[7]
		{
			BuildGear(),
			BuildTalent(),
			BuildPerk(),
			BuildMarks(),
			BuildAchievements(),
			BuildStats(),
			BuildRegions()
		};
		Panel[] sections = _sections;
		foreach (Panel panel in sections)
		{
			panel.Visible = false;
			_scroll.Controls.Add(panel);
		}
		host.Controls.Add(_scroll);
		host.Controls.Add(bufferedPanel);
		host.Resize += delegate
		{
			_load.Location = new Point(host.Width - _load.Width - 18, 18);
			int num2 = _load.Left - 8;
			int num3 = Math.Max(_title.Right + 12, num2 - 240);
			_fileLine.SetBounds(num3, 12, Math.Max(0, num2 - num3), 22);
			_subtitle.Width = Math.Max(120, _load.Left - 18 - 18);
		};
		base.Controls.Add(host);
		base.Controls.Add(_rail);
		_rail.SelectedIndex = -1;
		ShowSection(0);
		ShowNotLoaded();
		RefreshFileLine();
	}

	protected override void OnResize(EventArgs e)
	{
		base.OnResize(e);
		if (_rail != null)
		{
			_rail.Width = Math.Clamp(base.Width - 552 - 30 - SystemInformation.VerticalScrollBarWidth - 8, 120, 160);
		}
	}

	private void ShowSection(int i)
	{
		if (i >= 0)
		{
			for (int j = 0; j < _sections.Length; j++)
			{
				_sections[j].Visible = j == i;
			}
			_rail.SelectedIndex = i;
			var (text, text2) = i switch
			{
				0 => ("装备解锁", "按职业勾选部位与品质；本工具不认识的装备 ID 写回时原样保留"), 
				1 => ("天赋经验", "32394 经验 = 51 点满；只写改过的职业"), 
				2 => ("特权等级", "档数受官方上限约束；0 = 不写入（等于没开通）"), 
				3 => ("印记与星级", "印记数量 + 各区域英雄难度开放星级，按职业分别设置"), 
				4 => ("中文成就", "勾选后写进存档；未知成就 ID 原样保留"), 
				5 => ("生涯统计", "只改显示数值，不影响掉落与难度"), 
				6 => ("区域解锁", "解锁到第几个区域（前缀式）；按职业分别设置"), 
				_ => ("", ""), 
			};
			_title.Text = text;
			_subtitle.Text = text2;
			_scroll.AutoScrollPosition = new Point(0, 0);
		}
	}

	private void ShowNotLoaded()
	{
		ShowHint(_gearHost, "未读取存档 —— 点右上「读取存档」后显示真实数据");
		ShowHint(_talentHost, "未读取存档 —— 点右上「读取存档」后显示真实数据");
		ShowHint(_marksHost, "未读取存档 —— 点右上「读取存档」后显示真实数据");
		ShowHint(_achHost, "未读取存档 —— 点右上「读取存档」后显示真实数据");
		_regionNote.Text = "未读取存档 —— 点右上「读取存档」后显示真实数据";
		_regionNote.ForeColor = Skin.TextMute;
		_achCount.Text = "";
		_perkWarn.Text = "未读取存档 —— 点右上「读取存档」后显示真实数据";
		_perkWarn.ForeColor = Skin.TextMute;
		_repair.Enabled = false;
		_statNote.Text = "未读取存档 —— 点右上「读取存档」后显示真实数据";
	}

	private void ShowHint(Control host, string text)
	{
		if (!_hints.ContainsKey(host))
		{
			Label label = Note(text);
			label.SetBounds(2, 2, 548, 20);
			host.Height = Math.Max(host.Height, 26);
			host.Controls.Add(label);
			_hints[host] = label;
		}
	}

	private void HideHints()
	{
		foreach (Label value in _hints.Values)
		{
			value.Dispose();
		}
		_hints.Clear();
		_statNote.Text = "";
	}

	private void RefreshFileLine()
	{
		try
		{
			FileInfo fileInfo = new FileInfo(_store.Path);
			_fileLine.Text = (fileInfo.Exists ? $"{fileInfo.Length:N0} B · {fileInfo.LastWriteTime:MM-dd HH:mm}" : "存档不存在");
			_tip.SetToolTip(_fileLine, "存档: " + _store.Path + "\n" + _store.Summary);
		}
		catch
		{
			_fileLine.Text = "";
		}
	}

	public void LoadSave()
	{
		try
		{
			_store.Load();
			BindFromDoc();
			_load.Text = "重新读取";
			_load.Kind = BtnKind.Success;
			_load.Invalidate();
			Status?.Invoke($"● 存档已解密 · {_store.Doc.Lines.Count} 行 · 收藏 {_store.Doc.GetItems().Count} 件", Skin.Ok);
			RefreshFileLine();
		}
		catch (Exception ex)
		{
			Status?.Invoke("● 读取失败 - " + ex.Message, Skin.Err);
		}
	}

	public void ApplyChanges()
	{
		if (!_store.Loaded)
		{
			Status?.Invoke("● 先读取存档才能写回", Skin.Warn);
			return;
		}
		try
		{
			string text = _store.Commit(ApplyDraft);
			BindFromDoc();
			Status?.Invoke($"● 已写回并校验 · 收藏 {_store.Doc.GetItems().Count} 件" + ((text.Length > 0) ? (" · 备份 " + Path.GetFileName(text)) : ""), Skin.Ok);
			RefreshFileLine();
		}
		catch (Exception ex)
		{
			Status?.Invoke("● 写回失败 - " + ex.Message, Skin.Err);
		}
	}

	internal void ApplyDraft(SaveDocument doc)
	{
		foreach (NumBox item in Descendants(this).OfType<NumBox>())
		{
			item.Commit();
		}
		HashSet<int> items = doc.GetItems();
		items.ExceptWith(_originalGear);
		foreach (HashSet<int> value4 in _gear.Values)
		{
			items.UnionWith(value4);
		}
		if (!items.SetEquals(doc.GetItems()))
		{
			doc.SetItems(items);
		}
		checked
		{
			int key;
			foreach (KeyValuePair<int, NumBox> talentBox in _talentBoxes)
			{
				talentBox.Deconstruct(out key, out var value);
				int num = key;
				NumBox numBox = value;
				if (numBox.Value != _talentDisplay.GetValueOrDefault(num))
				{
					doc.SetTalentXp(num, (long)numBox.Value);
				}
			}
			Dictionary<string, int> dictionary = _perkBoxes.ToDictionary<KeyValuePair<string, NumBox>, string, int>((KeyValuePair<string, NumBox> kv) => kv.Key, (KeyValuePair<string, NumBox> kv) => (int)kv.Value.Value);
			string text = CompanionRules.Validate(dictionary);
			if (text.Length > 0)
			{
				throw new InvalidOperationException(text);
			}
			doc.SetPerkValues(dictionary.Where((KeyValuePair<string, int> kv) => (double)kv.Value != _perkDisplay.GetValueOrDefault(kv.Key)).ToDictionary((KeyValuePair<string, int> kv) => kv.Key, (KeyValuePair<string, int> kv) => kv.Value));
			foreach (KeyValuePair<int, double> item2 in _marksDraft)
			{
				item2.Deconstruct(out key, out var value2);
				int num2 = key;
				double num3 = value2;
				if (num3 != _marksDisplay.GetValueOrDefault(num2))
				{
					doc.SetMarks(num2, (long)Math.Round(num3 * 10.0));
				}
			}
			foreach (KeyValuePair<(int, string), int> star in _stars)
			{
				star.Deconstruct(out var key2, out key);
				(int, string) tuple = key2;
				int num4 = key;
				if (_editedStars.Contains(tuple) || num4 != _starsOrig.GetValueOrDefault(tuple))
				{
					doc.SetHeroicLevel(tuple.Item1, tuple.Item2, num4);
				}
			}
			Dictionary<string, bool> dictionary2 = _achDirectory.Entries.Where((AchievementEntry a) => _achSel.Contains(a.Id) != _achOrig.Contains(a.Id)).ToDictionary((AchievementEntry a) => a.Id, (AchievementEntry a) => _achSel.Contains(a.Id));
			if (dictionary2.Count > 0)
			{
				using FileStream source = File.OpenRead(_t.ExePath);
				if (Convert.ToHexString(SHA256.HashData(source)) != _achDirectory.GameHash)
				{
					throw new InvalidOperationException("游戏文件已更换，请重新同步成就并读取存档");
				}
				doc.SetAchievementChoices(dictionary2, (IReadOnlyCollection<AchievementEntry>)(object)_achDirectory.Entries);
			}
			doc.SetStatValues(_statBoxes.Where<KeyValuePair<string, NumBox>>((KeyValuePair<string, NumBox> kv) => kv.Value.Value != _statDisplay.GetValueOrDefault(kv.Key)).ToDictionary((KeyValuePair<string, NumBox> kv) => kv.Key, (KeyValuePair<string, NumBox> kv) => (long)Math.Round(kv.Value.Value * (double)((!(kv.Key == "marks")) ? 1 : 10))));
			foreach (KeyValuePair<int, int> item3 in _open)
			{
				item3.Deconstruct(out key, out var value3);
				int num5 = key;
				int num6 = value3;
				if (!_openUnknown.Contains(num5) && num6 != _openOrig.GetValueOrDefault(num5))
				{
					doc.SetOpenRegion(num5, _zones[num6].Id);
				}
			}
		}
	}

	private static IEnumerable<Control> Descendants(Control parent)
	{
		foreach (Control child in parent.Controls)
		{
			yield return child;
			foreach (Control item in Descendants(child))
			{
				yield return item;
			}
		}
	}

	public void ShowDiagnostics()
	{
		string text;
		try
		{
			if (SaveStore.GameRunning)
			{
				Status?.Invoke("● 游戏正在运行, 诊断结果可能不完整", Skin.Warn);
			}
			text = SaveDiag.Build(_store.Path, _t.ExePath);
		}
		catch (Exception ex)
		{
			text = "诊断脚本本身出错: " + ex;
		}
		RefreshFileLine();
		Form f = new Form
		{
			Text = "存档诊断",
			ClientSize = new Size(820, 640),
			StartPosition = FormStartPosition.CenterParent,
			BackColor = Skin.AppBg,
			ForeColor = Skin.Text,
			Font = Skin.F(9.5f),
			MinimizeBox = false,
			ShowIcon = false
		};
		try
		{
			TextBox textBox = new TextBox
			{
				Multiline = true,
				ReadOnly = true,
				Dock = DockStyle.Fill,
				ScrollBars = ScrollBars.Both,
				WordWrap = false,
				Font = new Font("Consolas", 9f),
				BackColor = Skin.Inset,
				ForeColor = Skin.Text,
				BorderStyle = BorderStyle.None,
				Text = text.Replace("\r\n", "\n").Replace("\n", "\r\n")
			};
			Skin.DarkScrollbars(textBox);
			Panel bar = new Panel
			{
				Dock = DockStyle.Bottom,
				Height = 54,
				BackColor = Skin.BarBg
			};
			FlatBtn copy = new FlatBtn("复制全部", BtnKind.Primary, 9.5f, 110, 32)
			{
				Location = new Point(14, 11)
			};
			FlatBtn close = new FlatBtn("关闭", BtnKind.Ghost, 9.5f, 88, 32);
			copy.Click += delegate
			{
				try
				{
					Clipboard.SetText(text);
					copy.Text = "已复制 ✓";
				}
				catch
				{
				}
			};
			close.Click += delegate
			{
				f.Close();
			};
			close.Location = new Point(f.ClientSize.Width - 102, 11);
			bar.Controls.Add(copy);
			bar.Controls.Add(close);
			bar.Resize += delegate
			{
				close.Location = new Point(bar.Width - 102, 11);
			};
			f.Controls.Add(textBox);
			f.Controls.Add(bar);
			f.ShowDialog(this);
		}
		finally
		{
			if (f != null)
			{
				((IDisposable)f).Dispose();
			}
		}
	}

	public void Backup()
	{
		try
		{
			Status?.Invoke("● 已备份到 " + Path.GetFileName(_store.Backup()), Skin.Ok);
		}
		catch (Exception ex)
		{
			Status?.Invoke("● 备份失败 - " + ex.Message, Skin.Err);
		}
	}

	private void ReplaceSection(int index, Panel section)
	{
		Panel panel = _sections[index];
		_sections[index] = section;
		section.Visible = index == _rail.SelectedIndex;
		_scroll.Controls.Add(section);
		_scroll.Controls.Remove(panel);
		panel.Dispose();
	}

	private void BindFromDoc()
	{
		SaveDocument doc = _store.Doc;
		HideHints();
		ItemCatalog.Reload(_t.ExePath);
		_achDirectory = GameAchievementReader.Load(_t.ExePath, out _scholomance);
		ProgressionCatalog.Zone[] array = ((_scholomance == null) ? ProgressionCatalog.LegacyZones : ProgressionCatalog.Zones);
		if (_zones != array)
		{
			_zones = array;
			_starRows.Clear();
			_regionToggles.Clear();
			ReplaceSection(3, BuildMarks());
			ReplaceSection(6, BuildRegions());
		}
		_achCat = "全部";
		ReplaceSection(4, BuildAchievements());
		_originalGear.Clear();
		HashSet<int> progIds = doc.GetProgressionClassIds();
		_gear.Clear();
		HashSet<int> items = doc.GetItems();
		ItemCatalog.Cls[] classes = ItemCatalog.Classes;
		foreach (ItemCatalog.Cls cls in classes)
		{
			HashSet<int> hashSet = new HashSet<int>();
			for (int j = 0; j < cls.SlotCount; j++)
			{
				int[] array2 = TiersFor(cls);
				foreach (int tierIdx in array2)
				{
					int item = ItemCatalog.ItemId(cls.Id, j, tierIdx);
					if (items.Contains(item))
					{
						hashSet.Add(item);
					}
				}
			}
			_gear[cls.Id] = hashSet;
			_originalGear.UnionWith(hashSet);
		}
		if (_gearClass == 0 || !_gear.ContainsKey(_gearClass))
		{
			_gearClass = ItemCatalog.Classes.FirstOrDefault()?.Id ?? 0;
		}
		SelectClassChip("gear", _gearClass);
		BuildGearRows();
		Dictionary<int, long> dictionary = (from x in doc.GetTalents()
			group x by x.classId).ToDictionary((IGrouping<int, (int classId, long xp)> g) => g.Key, (IGrouping<int, (int classId, long xp)> g) => g.First().xp);
		HashSet<int> heroClassIds = doc.GetHeroClassIds();
		heroClassIds.UnionWith(dictionary.Keys);
		BuildTalentRows((from id in heroClassIds
			orderby id
			where ItemCatalog.Find(id) != null
			select id).ToList(), dictionary);
		Dictionary<string, int> dictionary2 = PerkCatalog.Merge(doc.GetPerks());
		string key;
		NumBox value;
		foreach (KeyValuePair<string, NumBox> perkBox in _perkBoxes)
		{
			perkBox.Deconstruct(out key, out value);
			string text = key;
			value.Maximum = PerkCatalog.Find(text).MaxEdit;
			value.Value = Math.Clamp(dictionary2.GetValueOrDefault(text), 0, PerkCatalog.Find(text).MaxEdit);
			_perkDisplay[text] = value.Value;
		}
		UpdatePerkWarn();
		UpdatePerkPips();
		_marksDraft.Clear();
		_marksOrig.Clear();
		_stars.Clear();
		_starsOrig.Clear();
		_editedStars.Clear();
		_marksDisplay.Clear();
		_open.Clear();
		_openOrig.Clear();
		_openUnknown.Clear();
		ItemCatalog.Cls[] array3 = ItemCatalog.Classes.Where((ItemCatalog.Cls cls2) => progIds.Contains(cls2.Id)).ToArray();
		classes = array3;
		foreach (ItemCatalog.Cls c in classes)
		{
			long marks = doc.GetMarks(c.Id);
			_marksOrig[c.Id] = marks;
			_marksDraft[c.Id] = Math.Clamp((double)marks / 10.0, 0.0, 429496729.5);
			_marksDisplay[c.Id] = _marksDraft[c.Id];
			Dictionary<string, long> heroicLevels = doc.GetHeroicLevels(c.Id);
			ProgressionCatalog.Zone[] zones = _zones;
			foreach (ProgressionCatalog.Zone zone in zones)
			{
				int value2 = (int)Math.Clamp(heroicLevels.GetValueOrDefault(zone.Id), 0L, 5L);
				_stars[(c.Id, zone.Id)] = value2;
				_starsOrig[(c.Id, zone.Id)] = value2;
			}
			int num = Array.FindIndex(_zones, (ProgressionCatalog.Zone z) => z.Id == doc.GetOpenRegion(c.Id));
			if (num < 0)
			{
				_openUnknown.Add(c.Id);
				num = 0;
			}
			_open[c.Id] = num;
			_openOrig[c.Id] = num;
		}
		if (_marksClass == 0 || !_marksDraft.ContainsKey(_marksClass))
		{
			_marksClass = array3.FirstOrDefault()?.Id ?? 0;
		}
		if (_regionClass == 0 || !_open.ContainsKey(_regionClass))
		{
			_regionClass = array3.FirstOrDefault()?.Id ?? 0;
		}
		BuildClassChips(_marksChips, "marks", array3, delegate(int id)
		{
			_marksClass = id;
			RefreshMarks();
		});
		BuildClassChips(_regionChips, "region", array3, delegate(int id)
		{
			_regionClass = id;
			RefreshRegions();
		});
		SelectClassChip("marks", _marksClass);
		SelectClassChip("region", _regionClass);
		RefreshMarks();
		RefreshRegions();
		_achOrig.Clear();
		_achOrig.UnionWith(doc.GetAchievements());
		_achSel.Clear();
		_achSel.UnionWith(_achOrig);
		BuildAchRows();
		Dictionary<string, long> stats = doc.GetStats();
		foreach (KeyValuePair<string, NumBox> statBox in _statBoxes)
		{
			statBox.Deconstruct(out key, out value);
			string text2 = key;
			NumBox numBox = value;
			long valueOrDefault = stats.GetValueOrDefault(text2);
			numBox.Value = Math.Clamp((text2 == "marks") ? ((double)valueOrDefault / 10.0) : ((double)valueOrDefault), 0.0, numBox.Maximum);
			_statDisplay[text2] = numBox.Value;
		}
		Status?.Invoke($"● 存档已解密 · {doc.Lines.Count} 行 · 收藏 {items.Count} 件", Skin.Ok);
	}

	private int AddClassChips(Panel page, int top, string scope, Action<int> onPick)
	{
		List<(Chip, int)> list = new List<(Chip, int)>();
		int num = 0;
		int num2 = top;
		ItemCatalog.Cls[] classes = ItemCatalog.Classes;
		foreach (ItemCatalog.Cls cls in classes)
		{
			Chip chip = MakeClassChip(cls, list, onPick);
			if (num + chip.Width > 548)
			{
				num = 0;
				num2 += 32;
			}
			chip.Location = new Point(num, num2);
			page.Controls.Add(chip);
			list.Add((chip, cls.Id));
			num += chip.Width + 4;
		}
		_groups[scope] = list;
		return num2 + 32;
	}

	private void BuildClassChips(BufferedPanel host, string scope, ItemCatalog.Cls[] classes, Action<int> onPick)
	{
		Clear(host);
		List<(Chip, int)> list = new List<(Chip, int)>();
		int num = 0;
		foreach (ItemCatalog.Cls cls in classes)
		{
			Chip chip = MakeClassChip(cls, list, onPick);
			chip.Location = new Point(num, 2);
			host.Controls.Add(chip);
			list.Add((chip, cls.Id));
			num += chip.Width + 4;
		}
		_groups[scope] = list;
		host.Height = 30;
		if (classes.Length == 0)
		{
			Label label = Note("存档里没有可编辑的职业");
			label.SetBounds(2, 4, 552, 20);
			host.Controls.Add(label);
		}
	}

	private static Chip MakeClassChip(ItemCatalog.Cls c, List<(Chip, int)> list, Action<int> onPick)
	{
		Chip chip = new Chip(c.Zh, 26, 10);
		int id = c.Id;
		chip.Click += delegate
		{
			foreach (var item in list)
			{
				item.Item1.Selected = false;
			}
			chip.Selected = true;
			onPick(id);
		};
		return chip;
	}

	private void SelectClassChip(string scope, int id)
	{
		if (!_groups.TryGetValue(scope, out List<(Chip, int)> value))
		{
			return;
		}
		foreach (var item3 in value)
		{
			Chip item = item3.Item1;
			int item2 = item3.Item2;
			item.Selected = item2 == id;
		}
	}

	private Panel BuildGear()
	{
		Panel panel = Page();
		int num = AddClassChips(panel, 0, "gear", delegate(int id)
		{
			_gearClass = id;
			BuildGearRows();
		});
		Label label = Note("圆点 = 品质；点亮表示已解锁");
		label.SetBounds(0, num, 320, 26);
		panel.Controls.Add(label);
		FlatBtn flatBtn = new FlatBtn("全选", BtnKind.Ghost, 9f, 52, 24)
		{
			Location = new Point(358, num + 1)
		};
		FlatBtn flatBtn2 = new FlatBtn("清空", BtnKind.Ghost, 9f, 52, 24)
		{
			Location = new Point(414, num + 1)
		};
		FlatBtn flatBtn3 = new FlatBtn("普通+优秀", BtnKind.Ghost, 9f, 80, 24)
		{
			Location = new Point(470, num + 1)
		};
		flatBtn.Click += delegate
		{
			TierOp((int num2) => true);
		};
		flatBtn2.Click += delegate
		{
			TierOp((int num2) => false);
		};
		flatBtn3.Click += delegate
		{
			TierOp((int t) => t <= 1);
		};
		panel.Controls.AddRange(flatBtn, flatBtn2, flatBtn3);
		_gearHost = new BufferedPanel
		{
			BackColor = Color.Transparent,
			Location = new Point(0, num + 30),
			Size = new Size(552, 10)
		};
		panel.Controls.Add(_gearHost);
		panel.Tag = num;
		return panel;
	}

	private void BuildGearRows()
	{
		Clear(_gearHost);
		ItemCatalog.Cls c = ItemCatalog.Find(_gearClass);
		if (c == null)
		{
			return;
		}
		HashSet<int> value;
		HashSet<int> hashSet = (_gear.TryGetValue(c.Id, out value) ? value : new HashSet<int>());
		int num = 0;
		int[] array = TiersFor(c);
		int num2 = Math.Min(72, (468 - 6 * (array.Length - 1)) / array.Length);
		for (int i = 0; i < c.SlotCount; i++)
		{
			Card card = RowCard(num);
			card.Controls.Add(new Label
			{
				Text = ItemCatalog.Slots[i],
				ForeColor = Skin.TextSub,
				Font = Skin.F(9f),
				AutoSize = false,
				AutoEllipsis = true,
				BackColor = Color.Transparent,
				TextAlign = ContentAlignment.MiddleLeft,
				Bounds = new Rectangle(12, 0, 60, 34)
			});
			for (int j = 0; j < array.Length; j++)
			{
				int num3 = array[j];
				int num4 = ItemCatalog.ItemId(c.Id, i, num3);
				QualityChip chip = new QualityChip(ItemCatalog.Tiers[num3], Skin.Quality[num3], 24)
				{
					Selected = hashSet.Contains(num4),
					Location = new Point(76 + j * (num2 + 6), 5),
					Width = num2
				};
				int sl = i;
				int tr = num3;
				chip.Click += delegate
				{
					SyncGearChip(c.Id, sl, tr, chip);
				};
				_tip.SetToolTip(chip, $"{ItemCatalog.Tiers[tr]} · {ItemCatalog.Slots[sl]}\n{((tr == 6) ? _scholomance?.Name(c.En, sl) : ItemCatalog.DisplayName(c.Id, sl, tr))}\nID {num4}");
				card.Controls.Add(chip);
			}
			_gearHost.Controls.Add(card);
			num += 38;
		}
		_gearHost.Height = Math.Max(10, num);
		Control? parent = _gearHost.Parent;
		parent.Height = (int)(parent.Tag ?? ((object)0)) + 30 + num + 8;
	}

	private void SyncGearChip(int classId, int slot, int tier, QualityChip chip)
	{
		if (_gear.TryGetValue(classId, out HashSet<int> value))
		{
			int item = ItemCatalog.ItemId(classId, slot, tier);
			if (chip.Selected)
			{
				value.Add(item);
			}
			else
			{
				value.Remove(item);
			}
		}
	}

	private void TierOp(Func<int, bool> tierOn)
	{
		ItemCatalog.Cls cls = ItemCatalog.Find(_gearClass);
		if (cls == null || !_gear.TryGetValue(cls.Id, out HashSet<int> value))
		{
			return;
		}
		for (int i = 0; i < cls.SlotCount; i++)
		{
			int[] array = TiersFor(cls);
			foreach (int num in array)
			{
				int item = ItemCatalog.ItemId(cls.Id, i, num);
				if (tierOn(num))
				{
					value.Add(item);
				}
				else
				{
					value.Remove(item);
				}
			}
		}
		BuildGearRows();
	}

	private Panel BuildTalent()
	{
		Panel panel = Page();
		_talentHost = new BufferedPanel
		{
			BackColor = Color.Transparent,
			Location = new Point(0, 4),
			Size = new Size(552, 10)
		};
		panel.Controls.Add(_talentHost);
		panel.Tag = 4;
		return panel;
	}

	private void BuildTalentRows(List<int> classIds, Dictionary<int, long> talents)
	{
		Clear(_talentHost);
		_talentBoxes.Clear();
		_talentOrig.Clear();
		int num = 0;
		if (classIds.Count == 0)
		{
			Label label = Note("存档里没有 hero 或 talent 记录（还没创建角色）");
			label.SetBounds(0, 4, 552, 20);
			_talentHost.Controls.Add(label);
			_talentHost.Height = 30;
		}
		foreach (int classId in classIds)
		{
			ItemCatalog.Cls cls = ItemCatalog.Find(classId);
			long value;
			bool flag = talents.TryGetValue(classId, out value);
			Card card = RowCard(num);
			card.Controls.Add(Lbl(cls.Zh, 12, 0, 88, 34, 9.5f, Skin.Text));
			NumBox num2 = new NumBox
			{
				Width = 154,
				Height = 28,
				Step = 100.0,
				Decimals = 0
			};
			num2.Maximum = 1000000000.0;
			num2.Value = Math.Clamp(flag ? ((double)value) : 0.0, 0.0, num2.Maximum);
			num2.Location = new Point(104, 3);
			string text = ((!flag) ? "无记录" : ((value >= 32394) ? "满 51 点" : "未满"));
			Label pts = Lbl(text, 266, 0, 70, 34, 9f, (flag && value >= 32394) ? Skin.GoldText : Skin.TextSub);
			BarMeter bar = new BarMeter
			{
				Value = Math.Clamp((float)value / 32394f, 0f, 1f)
			};
			bar.SetBounds(340, 13, 106, 8);
			FlatBtn flatBtn = new FlatBtn("拉满 51 点", BtnKind.Ghost, 8.5f, 86, 26)
			{
				Location = new Point(454, 4)
			};
			num2.ValueChanged += delegate
			{
				bar.Value = Math.Clamp((float)num2.Value / 32394f, 0f, 1f);
				bar.Invalidate();
				pts.Text = ((num2.Value >= 32394.0) ? "满 51 点" : "未满");
				pts.ForeColor = ((num2.Value >= 32394.0) ? Skin.GoldText : Skin.TextSub);
			};
			flatBtn.Click += delegate
			{
				num2.Value = 32394.0;
				bar.Value = 1f;
				bar.Invalidate();
				pts.Text = "满 51 点";
				pts.ForeColor = Skin.GoldText;
			};
			card.Controls.AddRange(num2, pts, bar, flatBtn);
			_talentBoxes[classId] = num2;
			_talentOrig[classId] = (flag ? value : 0);
			_talentDisplay[classId] = num2.Value;
			_talentHost.Controls.Add(card);
			num += 38;
		}
		_talentHost.Height = Math.Max(10, num);
		Control? parent = _talentHost.Parent;
		parent.Height = (int)(parent.Tag ?? ((object)0)) + num + 8;
	}

	private Panel BuildPerk()
	{
		Panel panel = Page();
		int num = 4;
		foreach (Perk item in PerkCatalog.Ordered)
		{
			Card card = RowCard(num, 36);
			card.Controls.Add(Lbl(item.Zh, 12, 0, 100, 36, 9.5f, item.IsCounter ? Skin.GoldText : Skin.Text));
			NumBox numBox = new NumBox
			{
				Width = 112,
				Height = 28,
				Step = 1.0,
				Decimals = 0
			};
			numBox.Location = new Point(118, (card.Height - numBox.Height) / 2);
			Pips[] array = new Pips[3];
			for (int i = 0; i < 3; i++)
			{
				array[i] = new Pips
				{
					Filled = false,
					Location = new Point(242 + i * 12, (card.Height - 8) / 2),
					Size = new Size(8, 8)
				};
				card.Controls.Add(array[i]);
			}
			card.Controls.Add(Lbl(item.Desc, 282, 0, 258, 36, 9f, Skin.TextMute));
			NumBox value = numBox;
			numBox.ValueChanged += delegate
			{
				UpdatePerkPips();
			};
			_tip.SetToolTip(numBox, $"{item.Zh}（{item.Id}）\n{item.Desc}\n\n可填 0~{item.MaxEdit}（官方上限 {item.OfficialMax}）。\n解锁条件: {item.Unlock}\n0 = 不写入存档");
			_tip.SetToolTip(card, $"{item.Zh}（{item.Id}）\n{item.Desc}");
			_perkBoxes[item.Id] = value;
			_perkPips[item.Id] = array;
			card.Controls.Add(numBox);
			panel.Controls.Add(card);
			num += 40;
		}
		_perkWarn = Note("");
		_perkWarn.SetBounds(0, num + 4, 442, 20);
		_repair = new FlatBtn("修复本能", BtnKind.Ghost, 9f, 96, 26)
		{
			Location = new Point(456, num + 1)
		};
		_repair.Click += delegate
		{
			RepairInstincts();
		};
		panel.Controls.AddRange(_perkWarn, _repair);
		panel.Height = num + 36;
		return panel;
	}

	private void UpdatePerkPips()
	{
		foreach (var (key, numBox2) in _perkBoxes)
		{
			if (_perkPips.TryGetValue(key, out Pips[] value))
			{
				int num = (int)numBox2.Value;
				for (int i = 0; i < value.Length; i++)
				{
					value[i].Filled = i < num;
					value[i].Invalidate();
				}
			}
		}
		UpdatePerkWarn();
	}

	private void UpdatePerkWarn()
	{
		string text = CompanionRules.Validate(_perkBoxes.ToDictionary((KeyValuePair<string, NumBox> kv) => kv.Key, (KeyValuePair<string, NumBox> kv) => (int)kv.Value.Value));
		_perkWarn.Text = ((text.Length > 0) ? text : "每个伙伴只能有一种本能：一个伙伴最多选 1 项，两个伙伴最多选 2 项。");
		_perkWarn.ForeColor = ((text.Length > 0) ? Skin.Warn : Skin.TextMute);
		_repair.Enabled = text.Length > 0;
	}

	private void RepairInstincts()
	{
		string[] array = CompanionRules.Excess(_perkBoxes.ToDictionary((KeyValuePair<string, NumBox> kv) => kv.Key, (KeyValuePair<string, NumBox> kv) => (int)kv.Value.Value));
		foreach (string key in array)
		{
			if (_perkBoxes.TryGetValue(key, out NumBox value))
			{
				value.Value = 0.0;
			}
		}
		UpdatePerkPips();
		Status?.Invoke("● 已把超出数量的本能改为 0；点「应用修改」保存", Skin.Warn);
	}

	private Panel BuildMarks()
	{
		Panel panel = Page();
		BufferedPanel obj = new BufferedPanel
		{
			BackColor = Color.Transparent,
			Location = new Point(0, 0),
			Size = new Size(552, 30)
		};
		BufferedPanel bufferedPanel = obj;
		_marksChips = obj;
		BufferedPanel value = bufferedPanel;
		panel.Controls.Add(value);
		Label label = Note("设为正星级会补齐普通通关、开放英雄难度；装备仍需在游戏内用印记升级");
		label.SetBounds(0, 34, 552, 18);
		panel.Controls.Add(label);
		Card card = RowCard(58, 44);
		card.Controls.Add(Lbl("印记", 12, 0, 46, 44, 9f, Skin.TextSub));
		_marksBox = new NumBox
		{
			Width = 156,
			Height = 28,
			Step = 10.0,
			Decimals = 1
		};
		_marksBox.Maximum = 429496729.5;
		_marksBox.Location = new Point(62, 8);
		_marksBox.ValueChanged += delegate
		{
			if (!_sync && _marksOrig.ContainsKey(_marksClass))
			{
				_marksDraft[_marksClass] = _marksBox.Value;
			}
		};
		FlatBtn flatBtn = new FlatBtn("+100", BtnKind.Ghost, 8.5f, 62, 26)
		{
			Location = new Point(226, 9)
		};
		flatBtn.Click += delegate
		{
			_marksBox.Value = Math.Min(_marksBox.Maximum, _marksBox.Value + 100.0);
			if (_marksOrig.ContainsKey(_marksClass))
			{
				_marksDraft[_marksClass] = _marksBox.Value;
			}
		};
		FlatBtn flatBtn2 = new FlatBtn("本职业全部开放至 5 星", BtnKind.Ghost, 8.5f, 168, 26)
		{
			Location = new Point(298, 9)
		};
		flatBtn2.Click += delegate
		{
			SetAllStars(5);
		};
		card.Controls.AddRange(_marksBox, flatBtn, flatBtn2);
		panel.Controls.Add(card);
		Label label2 = Note("区域 · 装备品质 —— 星级上限（设为 0 不删除已有通关）");
		label2.SetBounds(0, 110, 552, 18);
		panel.Controls.Add(label2);
		_marksHost = new BufferedPanel
		{
			BackColor = Color.Transparent,
			Location = new Point(0, 132),
			Size = new Size(552, 10)
		};
		panel.Controls.Add(_marksHost);
		int num = 0;
		ProgressionCatalog.Zone[] zones = _zones;
		foreach (ProgressionCatalog.Zone z in zones)
		{
			Card card2 = RowCard(num, 30);
			card2.Controls.Add(Lbl(z.Name + " · " + z.Gear, 12, 0, 240, 30, 9f, Skin.TextSub));
			int num3 = 404;
			StarBox[] array = new StarBox[5];
			for (int num4 = 0; num4 < 5; num4++)
			{
				StarBox starBox = new StarBox
				{
					On = false,
					Location = new Point(num3 + num4 * 28, 6),
					Size = new Size(22, 18)
				};
				int level = num4 + 1;
				starBox.Click += delegate
				{
					SetStar(z.Id, level);
				};
				array[num4] = starBox;
				card2.Controls.Add(starBox);
			}
			_starRows.Add((z.Id, array));
			_marksHost.Controls.Add(card2);
			num += 32;
		}
		_marksHost.Height = num;
		panel.Tag = 132;
		panel.Height = 132 + num + 8;
		return panel;
	}

	private void RefreshMarks()
	{
		_sync = true;
		try
		{
			_marksBox.Value = _marksDraft.GetValueOrDefault(_marksClass);
			foreach (var starRow in _starRows)
			{
				string item = starRow.Zone;
				StarBox[] item2 = starRow.Boxes;
				int valueOrDefault = _stars.GetValueOrDefault((_marksClass, item));
				for (int i = 0; i < item2.Length; i++)
				{
					item2[i].On = i < valueOrDefault;
				}
			}
		}
		finally
		{
			_sync = false;
		}
		_marksHost.Invalidate(invalidateChildren: true);
	}

	private void SetStar(string zone, int level)
	{
		(int, string) tuple = (_marksClass, zone);
		if (_stars.ContainsKey(tuple))
		{
			if (_stars.GetValueOrDefault(tuple) == level)
			{
				level--;
			}
			_stars[tuple] = Math.Clamp(level, 0, 5);
			_editedStars.Add(tuple);
			RefreshMarks();
		}
	}

	private void SetAllStars(int level)
	{
		if (_marksOrig.ContainsKey(_marksClass))
		{
			ProgressionCatalog.Zone[] zones = _zones;
			foreach (ProgressionCatalog.Zone zone in zones)
			{
				_stars[(_marksClass, zone.Id)] = level;
				_editedStars.Add((_marksClass, zone.Id));
			}
			RefreshMarks();
		}
	}

	private Panel BuildAchievements()
	{
		Panel page = Page();
		_achCount = Note("");
		_achHost = new BufferedPanel
		{
			BackColor = Color.Transparent
		};
		List<string> list = new List<string>();
		list.Add("全部");
		list.AddRange(_achDirectory.Entries.Select((AchievementEntry a) => a.Category).Distinct());
		int num = 0;
		int num2 = 0;
		foreach (string cat in list)
		{
			int value = ((cat == "全部") ? _achDirectory.Entries.Length : _achDirectory.Entries.Count((AchievementEntry a) => a.Category == cat));
			Chip chip = new Chip($"{cat} {value}", 26, 18)
			{
				Location = new Point(num, num2)
			};
			string c = cat;
			chip.Click += delegate
			{
				foreach (Control control in page.Controls)
				{
					if (control is Chip chip2 && control.Tag is string text && text == "ach")
					{
						chip2.Selected = false;
					}
				}
				chip.Selected = true;
				_achCat = c;
				BuildAchRows();
			};
			chip.Tag = "ach";
			if (cat == "全部")
			{
				chip.Selected = true;
			}
			page.Controls.Add(chip);
			num += chip.Width + 6;
			if (num > 512)
			{
				num = 0;
				num2 += 32;
			}
		}
		_achSearch = new TextBox
		{
			PlaceholderText = "搜索成就名称或描述",
			BackColor = Skin.Inset,
			ForeColor = Skin.Text,
			Font = Skin.F(9f),
			BorderStyle = BorderStyle.FixedSingle,
			Bounds = new Rectangle(0, num2 + 34, 266, 26)
		};
		_achSearch.TextChanged += delegate
		{
			BuildAchRows();
		};
		FlatBtn flatBtn = new FlatBtn("全选当前", BtnKind.Ghost, 9f, 128, 26)
		{
			Location = new Point(278, num2 + 34)
		};
		FlatBtn flatBtn2 = new FlatBtn("清空当前", BtnKind.Ghost, 9f, 128, 26)
		{
			Location = new Point(420, num2 + 34)
		};
		bool flag = (_achSearch.Enabled = _achDirectory.ReadCount > 0);
		bool enabled = (flatBtn2.Enabled = flag);
		flatBtn.Enabled = enabled;
		flatBtn.Click += delegate
		{
			SelectVisibleAchievements(selected: true);
		};
		flatBtn2.Click += delegate
		{
			SelectVisibleAchievements(selected: false);
		};
		page.Controls.AddRange(_achSearch, flatBtn, flatBtn2);
		Label label = (_achievementSource = Note(_achDirectory.Detail));
		label.SetBounds(0, num2 + 66, 552, 18);
		_tip.SetToolTip(label, _achDirectory.Detail + "\n每个游戏版本首次使用时，同时打开修改器和游戏进入主菜单。同步完成后关闭游戏，再读取存档。");
		page.Controls.Add(label);
		_achCount.SetBounds(0, num2 + 86, 552, 18);
		page.Controls.Add(_achCount);
		_achHost.Location = new Point(0, num2 + 110);
		_achHost.Size = new Size(552, 10);
		page.Controls.Add(_achHost);
		page.Tag = num2 + 110;
		return page;
	}

	internal void SetAchievementNotice(string text, Color color)
	{
		if (_achievementSource != null && !_achievementSource.IsDisposed)
		{
			_achievementSource.Text = text;
			_achievementSource.ForeColor = color;
			_tip.SetToolTip(_achievementSource, text);
		}
	}

	private void BuildAchRows()
	{
		Clear(_achHost);
		AchievementEntry[] array = VisibleAchievements().ToArray();
		int num = 28;
		for (int i = 0; i < array.Length; i++)
		{
			int num2 = i % 2;
			int num3 = i / 2;
			AchievementEntry achievementEntry = array[i];
			AchRow cell = new AchRow(achievementEntry.Id, achievementEntry.Name, achievementEntry.Category, _achSel.Contains(achievementEntry.Id))
			{
				Bounds = new Rectangle(num2 * 280, num3 * num, 272, num - 2)
			};
			string id = achievementEntry.Id;
			cell.Toggled += delegate
			{
				if (cell.On)
				{
					_achSel.Add(id);
				}
				else
				{
					_achSel.Remove(id);
				}
				UpdateAchCount();
			};
			_tip.SetToolTip(cell, $"{achievementEntry.Name}（{achievementEntry.Category}）\n{achievementEntry.Description}\n\nID: {achievementEntry.Id}");
			_achHost.Controls.Add(cell);
		}
		int num4 = (array.Length + 1) / 2;
		_achHost.Height = Math.Max(10, num4 * num);
		Control? parent = _achHost.Parent;
		parent.Height = (int)(parent.Tag ?? ((object)0)) + _achHost.Height + 8;
		UpdateAchCount();
	}

	private IEnumerable<AchievementEntry> VisibleAchievements()
	{
		string query = _achSearch?.Text.Trim() ?? "";
		return _achDirectory.Entries.Where((AchievementEntry a) => (_achCat == "全部" || a.Category == _achCat) && (query.Length == 0 || a.Name.Contains(query, StringComparison.OrdinalIgnoreCase) || a.Description.Contains(query, StringComparison.OrdinalIgnoreCase) || a.Id.Contains(query, StringComparison.OrdinalIgnoreCase)));
	}

	private void SelectVisibleAchievements(bool selected)
	{
		if (!_store.Loaded)
		{
			return;
		}
		foreach (AchievementEntry item in VisibleAchievements())
		{
			if (selected)
			{
				_achSel.Add(item.Id);
			}
			else
			{
				_achSel.Remove(item.Id);
			}
		}
		BuildAchRows();
	}

	private void UpdateAchCount()
	{
		int num = _achDirectory.Entries.Count((AchievementEntry a) => _achSel.Contains(a.Id));
		int num2 = _achSel.Count - num;
		_achCount.Text = $"已勾选 {num} / {_achDirectory.Entries.Length} 项 · 写回时只改动勾选状态" + ((num2 > 0) ? $" · 保留 {num2} 项本版未收录的成就" : "");
	}

	private Panel BuildStats()
	{
		Panel panel = Page();
		int num = 4;
		ProgressionCatalog.Stat[] stats = ProgressionCatalog.Stats;
		foreach (ProgressionCatalog.Stat stat in stats)
		{
			Card card = RowCard(num);
			card.Controls.Add(Lbl(stat.Name, 12, 0, 150, 34, 9.5f, Skin.Text));
			bool flag = stat.Id == "marks";
			NumBox numBox = new NumBox
			{
				Width = 188,
				Height = 28,
				Step = (flag ? 10 : 100),
				Decimals = (flag ? 1 : 0)
			};
			numBox.Location = new Point(352, 3);
			_tip.SetToolTip(numBox, flag ? "存档里按 0.1 单位存 (1 位小数), 与「印记与星级」同源。" : "直接填写累计数值；负数会被拒绝。");
			_statBoxes[stat.Id] = numBox;
			card.Controls.Add(numBox);
			panel.Controls.Add(card);
			num += 40;
		}
		_statNote = Note("");
		_statNote.ForeColor = Skin.TextMute;
		_statNote.SetBounds(0, num + 2, 552, 20);
		panel.Controls.Add(_statNote);
		panel.Height = num + 30;
		return panel;
	}

	private Panel BuildRegions()
	{
		Panel panel = Page();
		BufferedPanel obj = new BufferedPanel
		{
			BackColor = Color.Transparent,
			Location = new Point(0, 0),
			Size = new Size(552, 30)
		};
		BufferedPanel bufferedPanel = obj;
		_regionChips = obj;
		BufferedPanel value = bufferedPanel;
		panel.Controls.Add(value);
		_regionNote = Note("区域解锁按职业分开：解锁到第几个区域，游戏会补发前置通关记录与相关成就");
		_regionNote.SetBounds(0, 34, 376, 32);
		panel.Controls.Add(_regionNote);
		_regionHost = new BufferedPanel
		{
			BackColor = Color.Transparent,
			Location = new Point(0, 72),
			Size = new Size(552, 10)
		};
		panel.Controls.Add(_regionHost);
		int num = 0;
		for (int i = 0; i < _zones.Length; i++)
		{
			ProgressionCatalog.Zone zone = _zones[i];
			Card card = RowCard(num, 36);
			card.Controls.Add(Lbl(zone.Name + " · " + zone.Gear, 12, 0, 450, 36, 9f, Skin.TextSub));
			ToggleSwitch tg = new ToggleSwitch
			{
				On = false,
				Location = new Point(card.Width - 12 - 48, (card.Height - 28) / 2)
			};
			int idx = i;
			tg.Toggled += delegate
			{
				if (!_sync)
				{
					SetOpen(idx, tg.On);
				}
			};
			card.Controls.Add(tg);
			_regionToggles.Add((i, tg));
			_regionHost.Controls.Add(card);
			num += 40;
		}
		_regionHost.Height = num;
		FlatBtn flatBtn = new FlatBtn("解锁本职业全部区域", BtnKind.Primary, 9f, 168)
		{
			Location = new Point(384, 35)
		};
		flatBtn.Click += delegate
		{
			if (_regionClass != 0 && !_openUnknown.Contains(_regionClass))
			{
				_open[_regionClass] = _zones.Length - 1;
				RefreshRegions();
			}
		};
		panel.Controls.Add(flatBtn);
		panel.Tag = 72;
		FlatBtn flatBtn2 = new FlatBtn("解锁全部已有职业区域", BtnKind.Ghost, 9f, 200)
		{
			Location = new Point(0, 78 + num)
		};
		flatBtn2.Click += delegate
		{
			UnlockAllExistingRegions();
		};
		panel.Controls.Add(flatBtn2);
		panel.Height = 116 + num;
		return panel;
	}

	private void UnlockAllExistingRegions()
	{
		int[] array = _open.Keys.ToArray();
		foreach (int num in array)
		{
			if (!_openUnknown.Contains(num))
			{
				_open[num] = _zones.Length - 1;
			}
		}
		RefreshRegions();
	}

	private void RefreshRegions()
	{
		_sync = true;
		try
		{
			int valueOrDefault = _open.GetValueOrDefault(_regionClass);
			foreach (var regionToggle in _regionToggles)
			{
				var (num, _) = regionToggle;
				regionToggle.Tg.On = num <= valueOrDefault;
			}
		}
		finally
		{
			_sync = false;
		}
		if (_openUnknown.Contains(_regionClass))
		{
			_regionNote.Text = "⚠ 该职业的原进度是未识别区域，界面不显示也不覆盖，写回时保留原值";
		}
		else
		{
			_regionNote.Text = "区域解锁按职业分开：解锁到第几个区域，游戏会补发前置通关记录与相关成就";
		}
		_regionNote.ForeColor = (_openUnknown.Contains(_regionClass) ? Skin.Warn : Skin.TextMute);
		_regionHost.Invalidate(invalidateChildren: true);
	}

	private void SetOpen(int index, bool on)
	{
		if (_regionClass != 0 && !_openUnknown.Contains(_regionClass))
		{
			int valueOrDefault = _open.GetValueOrDefault(_regionClass);
			_open[_regionClass] = (on ? Math.Max(valueOrDefault, index) : Math.Min(valueOrDefault, Math.Max(0, index - 1)));
			RefreshRegions();
		}
	}

	private static Panel Page()
	{
		return new BufferedPanel
		{
			Height = 100,
			BackColor = Skin.AppBg,
			Dock = DockStyle.Top
		};
	}

	private static Card RowCard(int y, int h = 34)
	{
		return new Card
		{
			Radius = 6,
			Fill = Skin.CardBg2,
			Border = Skin.CardLineSoft,
			Bounds = new Rectangle(0, y, 552, h)
		};
	}

	private static Label Note(string text)
	{
		return new Label
		{
			Text = text,
			ForeColor = Skin.TextMute,
			Font = Skin.F(9f),
			AutoSize = false,
			BackColor = Color.Transparent,
			TextAlign = ContentAlignment.MiddleLeft
		};
	}

	private static Label Lbl(string text, int x, int y, int w, int h, float size, Color color, bool bold = false)
	{
		return new Label
		{
			Text = text,
			ForeColor = color,
			Font = Skin.F(size, bold),
			AutoSize = false,
			BackColor = Color.Transparent,
			TextAlign = ContentAlignment.MiddleLeft,
			Bounds = new Rectangle(x, y, w, h)
		};
	}

	private static void Clear(Control host)
	{
		Control[] array = host.Controls.Cast<Control>().ToArray();
		for (int i = 0; i < array.Length; i++)
		{
			array[i].Dispose();
		}
		host.Controls.Clear();
	}
}
