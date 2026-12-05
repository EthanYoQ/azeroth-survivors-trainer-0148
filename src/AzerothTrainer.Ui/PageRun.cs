using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using AzerothTrainer.Core;

namespace AzerothTrainer.Ui;

internal class PageRun : BufferedPanel
{
	private readonly Trainer _t;

	private readonly Card _statusCard;

	private readonly Label _statusText;

	private readonly Label _statusSub;

	private readonly Label _locateRow;

	private readonly RunCard[] _cards;

	private readonly Card _calHead;

	private readonly Card _hintCard;

	private readonly Label _calTitle;

	private readonly Label _calSub;

	private readonly Label _calStatus;

	private readonly Panel _calBody;

	private readonly ScrollBox _scroll;

	private readonly BufferedPanel _host;

	private readonly List<Chip> _calChips = new List<Chip>();

	private readonly NumBox _calValue;

	private readonly FlatBtn _calSample;

	private bool _calOpen;

	private bool _sync;

	public int ContentHeight => _host.Height + 24;

	public event EventHandler? ContentHeightChanged;

	private static (string Hint, string Note) Brief(string key)
	{
		if (!(key == "gold"))
		{
			if (key == "reroll")
			{
				return (Hint: "每次选牌界面重新填满", Note: "升级选牌界面打开时生效");
			}
			return (Hint: "改完要点一张牌才刷新", Note: "放逐按钮只在选牌界面出现");
		}
		return (Hint: "定时补回；随游戏倍速加快", Note: "进入冒险、拿到玩家结构后生效");
	}

	public PageRun(Trainer t)
	{
		_t = t;
		BackColor = Skin.AppBg;
		_host = new BufferedPanel
		{
			Dock = DockStyle.Fill,
			BackColor = Skin.AppBg
		};
		_scroll = new ScrollBox
		{
			Dock = DockStyle.Fill,
			Padding = new Padding(16, 12, 12, 12)
		};
		_scroll.Controls.Add(_host);
		_host.Dock = DockStyle.Top;
		_host.Height = 470;
		_host.Width = 740;
		_statusCard = new Card
		{
			Radius = 8,
			Fill = Skin.CardBg2,
			Border = Skin.CardLine
		};
		_statusCard.SetBounds(0, 0, 728, 84);
		_statusText = new Label
		{
			Text = "● 未连接游戏",
			ForeColor = Skin.Err,
			Font = Skin.F(11.5f, bold: true),
			BackColor = Color.Transparent,
			TextAlign = ContentAlignment.MiddleLeft,
			AutoSize = false,
			Location = new Point(18, 14),
			Size = new Size(340, 26)
		};
		_statusSub = new Label
		{
			Text = "点右上角「启动游戏」由修改器拉起游戏；已在游戏中则点一次附加",
			ForeColor = Skin.TextSub,
			Font = Skin.F(9f),
			BackColor = Color.Transparent,
			TextAlign = ContentAlignment.MiddleLeft,
			AutoSize = false,
			Location = new Point(18, 44),
			Size = new Size(520, 20)
		};
		_locateRow = new Label
		{
			Text = "定位：金币 ✕   重抽 ✕   放逐 ✕",
			ForeColor = Skin.TextMute,
			Font = Skin.F(9f),
			BackColor = Color.Transparent,
			TextAlign = ContentAlignment.MiddleRight,
			AutoSize = false,
			Location = new Point(400, 16),
			Size = new Size(310, 20)
		};
		_statusCard.Controls.AddRange(_statusText, _statusSub, _locateRow);
		_cards = t.RunFeatures.Select(delegate(Feature f)
		{
			(string Hint, string Note) tuple = Brief(f.Key);
			string item = tuple.Hint;
			string item2 = tuple.Note;
			RunCard card = new RunCard(f, item, item2);
			card.Toggle.Toggled += delegate
			{
				if (!_sync)
				{
					_t.SetEnabled(f, card.Toggle.On);
					card.Sync();
				}
			};
			card.Num.ValueChanged += delegate
			{
				if (!_sync)
				{
					_t.SetValue(f, card.Num.Value);
				}
			};
			return card;
		}).ToArray();
		_calHead = new Card
		{
			Radius = 8,
			Fill = Skin.CardBg2,
			Border = Skin.CardLineSoft
		};
		_calHead.Cursor = Cursors.Hand;
		_calHead.Paint += delegate(object? _, PaintEventArgs e)
		{
			int num3 = _calHead.Width - 24;
			int num4 = _calHead.Height / 2;
			using Pen pen = new Pen(Skin.TextMute, 1.5f);
			Graphics graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			if (_calOpen)
			{
				graphics.DrawLines(pen, new Point(num3 - 4, num4 + 2), new Point(num3, num4 - 2), new Point(num3 + 4, num4 + 2));
			}
			else
			{
				graphics.DrawLines(pen, new Point(num3 - 4, num4 - 2), new Point(num3, num4 + 2), new Point(num3 + 4, num4 - 2));
			}
		};
		_calTitle = new Label
		{
			Text = "备用数值校准",
			ForeColor = Skin.TextSub,
			Font = Skin.F(9.5f, bold: true),
			BackColor = Color.Transparent,
			TextAlign = ContentAlignment.MiddleLeft,
			AutoSize = false,
			Location = new Point(16, 0),
			Size = new Size(140, 46)
		};
		_calSub = new Label
		{
			Text = "仅当自动定位失败时才需要",
			ForeColor = Skin.TextMute,
			Font = Skin.F(9f),
			BackColor = Color.Transparent,
			TextAlign = ContentAlignment.MiddleLeft,
			AutoSize = false,
			Location = new Point(126, 0),
			Size = new Size(430, 46)
		};
		_calHead.Controls.AddRange(_calTitle, _calSub);
		_calHead.Click += delegate
		{
			ToggleCalibration();
		};
		_calTitle.Click += delegate
		{
			ToggleCalibration();
		};
		_calSub.Click += delegate
		{
			ToggleCalibration();
		};
		_calBody = new BufferedPanel
		{
			BackColor = Skin.CardBg,
			Visible = false
		};
		_calValue = new NumBox
		{
			Location = new Point(16, 56),
			Width = 130,
			Height = 30,
			Step = 1.0,
			Decimals = 0
		};
		_calSample = new FlatBtn("采集第 1 次", BtnKind.Ghost, 9f)
		{
			Location = new Point(154, 56)
		};
		_calSample.Click += delegate
		{
			SampleCalibration();
		};
		FlatBtn flatBtn = new FlatBtn("重新开始", BtnKind.Ghost, 9f, 84)
		{
			Location = new Point(258, 56)
		};
		flatBtn.Click += delegate
		{
			_t.ResetCalibration();
			_calStatus.Text = "已重置。请选择项目，填入当前界面值。";
			_calStatus.ForeColor = Skin.TextMute;
		};
		Label label = new Label
		{
			Text = "在游戏里看当前数值填进来，连续取样 3 个不同数值即可锁定字段。\n金币请填角色面板余额，不要填左侧生涯累计。",
			ForeColor = Skin.TextMute,
			Font = Skin.F(9f),
			BackColor = Color.Transparent,
			Location = new Point(16, 96),
			Size = new Size(560, 40)
		};
		_calStatus = new Label
		{
			Text = "等待取样…",
			ForeColor = Skin.TextMute,
			Font = Skin.F(9f),
			BackColor = Color.Transparent,
			Location = new Point(16, 140),
			Size = new Size(600, 34)
		};
		_calBody.Controls.AddRange(_calValue, _calSample, flatBtn, label, _calStatus);
		BuildCalChips();
		_hintCard = new Card
		{
			Radius = 8,
			Fill = Skin.CardBg2,
			Border = Skin.CardLineSoft
		};
		Label value = new Label
		{
			Text = "使用说明",
			ForeColor = Skin.TextSub,
			Font = Skin.F(9.5f, bold: true),
			BackColor = Color.Transparent,
			TextAlign = ContentAlignment.MiddleLeft,
			Location = new Point(16, 10),
			Size = new Size(120, 20)
		};
		string[] obj = new string[3] { "· 仅在冒险中生效：先由修改器启动或附加游戏，再打开开关", "· 开启后定时补回；随游戏倍速加快；关闭只停止锁定，不还原当前值", "· 选牌页的次数标签可能下一次操作才刷新，以实际可用次数为准" };
		int num = 32;
		string[] array = obj;
		foreach (string text in array)
		{
			_hintCard.Controls.Add(new Label
			{
				Text = text,
				ForeColor = Skin.TextMute,
				Font = Skin.F(9f),
				BackColor = Color.Transparent,
				TextAlign = ContentAlignment.MiddleLeft,
				Location = new Point(16, num),
				Size = new Size(700, 20)
			});
			num += 20;
		}
		_hintCard.Controls.Add(value);
		_host.Controls.AddRange(_statusCard, _calHead, _calBody, _hintCard);
		RunCard[] cards = _cards;
		foreach (RunCard value2 in cards)
		{
			_host.Controls.Add(value2);
		}
		_host.Resize += delegate
		{
			LayoutAll();
		};
		_scroll.Resize += delegate
		{
			LayoutAll();
		};
		base.Controls.Add(_scroll);
		LayoutAll();
		SyncFromBackend();
	}

	private void BuildCalChips()
	{
		(string, string)[] obj = new(string, string)[3]
		{
			("金币", "gold"),
			("重抽次数", "reroll"),
			("放逐次数", "banish")
		};
		int num = 16;
		(string, string)[] array = obj;
		for (int i = 0; i < array.Length; i++)
		{
			(string, string) tuple = array[i];
			string text = tuple.Item1;
			string item = tuple.Item2;
			Chip c = new Chip(text)
			{
				Location = new Point(num, 16)
			};
			string f = item;
			c.Click += delegate
			{
				foreach (Chip calChip in _calChips)
				{
					calChip.Selected = false;
				}
				c.Selected = true;
				_t.CalibrationField = f;
				_t.ResetCalibration();
				_calSample.Text = "采集第 1 次";
				_calStatus.Text = "已切换到「" + text + "」。填当前值后点采集。";
				_calStatus.ForeColor = Skin.TextMute;
			};
			_calBody.Controls.Add(c);
			_calChips.Add(c);
			num += c.Width + 6;
		}
		_calChips[0].Selected = true;
	}

	private void SampleCalibration()
	{
		string text = _t.SampleCalibration((int)_calValue.Value);
		_calStatus.Text = text;
		_calStatus.ForeColor = (text.StartsWith("校准成功") ? Skin.Ok : Skin.Warn);
		int num = _t.Calibration?.Samples ?? 0;
		_calSample.Text = ((num > 0) ? $"采集第 {num + 1} 次" : "采集第 1 次");
		SyncFromBackend();
	}

	private void ToggleCalibration()
	{
		_calOpen = !_calOpen;
		_calBody.Visible = _calOpen;
		_calSub.Text = (_calOpen ? "在游戏里读当前值填进来，取三次样即可锁定" : "仅当自动定位失败时才需要");
		LayoutAll();
		Invalidate(invalidateChildren: true);
		this.ContentHeightChanged?.Invoke(this, EventArgs.Empty);
	}

	private void LayoutAll()
	{
		int num = Math.Max(600, _scroll.ClientSize.Width - 28);
		_host.Width = num;
		_statusCard.SetBounds(0, 0, num, 84);
		_locateRow.Location = new Point(num - 320, 16);
		int num2 = 10;
		int num3 = (num - num2 * 2) / 3;
		int num4 = 94;
		for (int i = 0; i < _cards.Length; i++)
		{
			_cards[i].SetBounds(i * (num3 + num2), num4, num3, 190);
		}
		num4 += 204;
		_calHead.SetBounds(0, num4, num, 46);
		_calBody.SetBounds(0, num4 + 50, num, _calOpen ? 186 : 0);
		int y = num4 + 50 + (_calOpen ? 186 : 0) + 12;
		_hintCard.SetBounds(0, y, num, 108);
		int num5 = _hintCard.Bottom + 4;
		if (_host.Height != num5)
		{
			_host.Height = num5;
		}
	}

	public void SyncFromBackend()
	{
		_sync = true;
		try
		{
			RunCard[] cards = _cards;
			for (int i = 0; i < cards.Length; i++)
			{
				cards[i].Sync();
			}
		}
		finally
		{
			_sync = false;
		}
		GameSession s = _t.Session;
		if (!s.Active)
		{
			_statusText.Text = "● 未连接游戏";
			_statusText.ForeColor = Skin.Err;
			_statusSub.Text = "点右上角「启动游戏」由修改器拉起游戏；已在游戏中则点一次附加";
			_locateRow.Text = "定位：金币 —   重抽 —   放逐 —";
			_locateRow.ForeColor = Skin.TextMute;
			return;
		}
		if (s.PlayerAddress == 0L)
		{
			_statusText.Text = "● 补丁已就绪 · 等待进入冒险";
			_statusText.ForeColor = Skin.Warn;
			_statusSub.Text = ((s.PlayerReadStatus.Length > 0) ? s.PlayerReadStatus : "进入冒险后抓取玩家数据生效");
		}
		else
		{
			List<Feature> list = _t.RunFeatures.Where((Feature f) => f.UnavailableReason.Length > 0 || f.LiveText == "需校准").ToList();
			List<Feature> list2 = _t.RunFeatures.Where((Feature f) => f.PlayerDataHint.Length > 0 || f.PlayerDataBlocked).ToList();
			_statusText.Text = ((list.Count > 0) ? $"● 已连接 · {list.Count} 项待适配" : ((list2.Count > 0) ? "● 已连接 · 数据复核中" : "● 已连接 · 冒险进行中"));
			_statusText.ForeColor = ((list.Count + list2.Count > 0) ? Skin.Warn : Skin.Ok);
			_statusSub.Text = ((list.Count > 0) ? (string.Join("、", list.Select((Feature f) => f.Name)) + "未确认，查看定位详情；其余可正常使用") : ((list2.Count > 0) ? "异常时暂停写入并保留开关；复核正常后自动恢复，也可手动关闭" : $"玩家数据 0x{s.PlayerAddress:X}，开启后定时补回；随游戏倍速加快"));
		}
		_locateRow.Text = $"定位：金币 {Mark(_t.RunFeatures.First((Feature f) => f.Key == "gold"))}   重抽 {Mark(_t.RunFeatures.First((Feature f) => f.Key == "reroll"))}   放逐 {Mark(_t.RunFeatures.First((Feature f) => f.Key == "banish"))}";
		_locateRow.ForeColor = ((_t.State == ConnState.Online) ? Skin.Ok : Skin.Warn);
		string Mark(Feature f)
		{
			if (f.PlayerDataHint.Length > 0 || f.PlayerDataBlocked)
			{
				return "复核";
			}
			if (f.UnavailableReason.Length <= 0)
			{
				if (!(f.LiveText == "需校准"))
				{
					if (s.PlayerAddress == 0L)
					{
						return "…";
					}
					return "✓";
				}
				return "△";
			}
			return "✕";
		}
	}

	public void AllOff()
	{
		_t.AllOffRun();
	}
}
