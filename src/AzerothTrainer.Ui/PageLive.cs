using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AzerothTrainer.Core;

namespace AzerothTrainer.Ui;

internal class PageLive : BufferedPanel
{
	private const int BarH = 46;

	private const int MinCellH = 62;

	private const int GapY = 12;

	private readonly Trainer _t;

	private readonly List<FeatureCell> _cells = new List<FeatureCell>();

	private readonly Label _count;

	private readonly List<Chip> _presets = new List<Chip>();

	private readonly ToolTip _tip = new ToolTip
	{
		AutoPopDelay = 12000,
		InitialDelay = 400
	};

	private readonly ScrollBox _scroll;

	private bool _sync;

	public int ContentHeight
	{
		get
		{
			int num = (_cells.Count + 1) / 2;
			return 46 + num * 62 + (num - 1) * 12 + 6 + 14;
		}
	}

	public PageLive(Trainer t)
	{
		_t = t;
		BackColor = Skin.AppBg;
		BufferedPanel bufferedPanel = new BufferedPanel
		{
			Dock = DockStyle.Top,
			Height = 46,
			BackColor = Skin.AppBg
		};
		Label value = new Label
		{
			Text = "预设",
			ForeColor = Skin.TextMute,
			Font = Skin.F(9f),
			AutoSize = false,
			BackColor = Color.Transparent,
			TextAlign = ContentAlignment.MiddleLeft,
			Location = new Point(16, 10),
			Size = new Size(34, 26)
		};
		bufferedPanel.Controls.Add(value);
		string[] array = new string[4] { "稳健", "常用", "全开", "全关" };
		string[] array2 = new string[4]
		{
			"按默认安全清单开启, 数值恢复默认。等同于旧版「稳健」; 只作用于实时属性。\n" + Features.SafeSummary(),
			"移速/幸运/暴击/经验/天赋经验/掉落/拾取/生命 全开。等同于旧版「爽快」。",
			"打开全部实时属性; 不包含局内助手的三项, 避免误开跳过进度的作弊。",
			"关闭全部实时属性; 局内助手三项需在那一页单独关闭。"
		};
		int num = 52;
		for (int i = 0; i < array.Length; i++)
		{
			Chip chip = new Chip(array[i])
			{
				Location = new Point(num, 10)
			};
			int idx = i;
			chip.Click += delegate
			{
				_t.Preset(idx, liveOnly: true);
				SelectPreset(idx);
			};
			_tip.SetToolTip(chip, array2[i]);
			bufferedPanel.Controls.Add(chip);
			_presets.Add(chip);
			num += chip.Width + 6;
		}
		_presets[0].Selected = true;
		_count = new Label
		{
			ForeColor = Skin.TextSub,
			Font = Skin.F(9f),
			AutoSize = false,
			BackColor = Color.Transparent,
			TextAlign = ContentAlignment.MiddleRight,
			Size = new Size(180, 26),
			Location = new Point(base.ClientSize.Width - 196, 10)
		};
		_count.Anchor = AnchorStyles.Top | AnchorStyles.Right;
		bufferedPanel.Controls.Add(_count);
		_scroll = new ScrollBox
		{
			Dock = DockStyle.Fill,
			Padding = new Padding(16, 2, 10, 12)
		};
		foreach (Feature f in t.LiveFeatures)
		{
			FeatureCell cell = new FeatureCell(f)
			{
				PlayerReady = () => t.Session.PlayerAddress != 0
			};
			cell.Toggle.Toggled += delegate
			{
				if (!_sync)
				{
					_t.SetEnabled(f, cell.Toggle.On);
					RefreshCount();
				}
			};
			cell.Num.ValueChanged += delegate
			{
				if (!_sync)
				{
					_t.SetValue(f, cell.Num.Value);
				}
			};
			_cells.Add(cell);
			_tip.SetToolTip(cell, f.Hint);
			_tip.SetToolTip(cell.Num, f.Hint);
			_scroll.Controls.Add(cell);
		}
		_scroll.Resize += delegate
		{
			LayoutCells();
		};
		base.Resize += delegate
		{
			LayoutCells();
		};
		base.Controls.Add(_scroll);
		base.Controls.Add(bufferedPanel);
		LayoutCells();
		RefreshCount();
	}

	public void SyncFromBackend()
	{
		_sync = true;
		try
		{
			foreach (FeatureCell cell in _cells)
			{
				cell.Sync();
				_tip.SetToolTip(cell, (cell.F.UnavailableReason.Length > 0) ? cell.F.UnavailableReason : cell.F.Hint);
			}
		}
		finally
		{
			_sync = false;
		}
		RefreshCount();
	}

	private void SelectPreset(int idx)
	{
		for (int i = 0; i < _presets.Count; i++)
		{
			_presets[i].Selected = i == idx;
		}
	}

	private void LayoutCells()
	{
		int num = 16;
		int num2 = 26;
		int num3 = 10;
		int num4 = 12;
		int num5 = base.Width - num - num2;
		int num6 = Math.Max(220, (num5 - num3) / 2);
		int num7 = (_cells.Count + 1) / 2;
		int num8 = Math.Clamp((_scroll.ClientSize.Height - 12 - (num7 - 1) * num4 - 4) / num7, 62, 78);
		for (int i = 0; i < _cells.Count; i++)
		{
			int num9 = i % 2;
			int num10 = i / 2;
			_cells[i].SetBounds(num + num9 * (num6 + num3), 2 + num10 * (num8 + num4), num6, num8);
		}
	}

	private void RefreshCount()
	{
		int num = _cells.Count((FeatureCell c) => c.F.Enabled);
		_count.Text = $"已开启 {num} / {_cells.Count}";
		_count.ForeColor = ((num > 0) ? Skin.Ok : Skin.TextMute);
		int num2 = _cells.Count((FeatureCell c) => c.F.Enabled);
		bool flag = _cells.All((FeatureCell c) => c.F.Enabled == Features.IsSafePreset(c.F.Key));
		if (num2 == 0)
		{
			SelectPreset(3);
		}
		else if (flag)
		{
			SelectPreset(0);
		}
	}
}
