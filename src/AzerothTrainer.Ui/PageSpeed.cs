using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AzerothTrainer.Core;

namespace AzerothTrainer.Ui;

internal sealed class PageSpeed : BufferedPanel
{
	private readonly Trainer _trainer;

	private readonly SpeedController _speed;

	private readonly BufferedPanel _host = new BufferedPanel();

	private readonly Card _status = new Card();

	private readonly Card _panel = new Card();

	private readonly Card _notes = new Card();

	private readonly Label _connection;

	private readonly Label _state;

	private readonly Label _display;

	private readonly Label _mode;

	private readonly Label _interval;

	private readonly NumBox _number;

	private readonly SpeedSlider _slider = new SpeedSlider();

	private readonly FlatBtn _enable;

	private readonly FlatBtn _reset;

	private readonly FlatBtn[] _gears;

	private readonly double[] _rates = new double[6] { 0.5, 1.0, 1.5, 2.0, 3.0, 5.0 };

	private readonly LinkLabel _github;

	private readonly LinkLabel _website;

	private bool _sync;

	private int _preparePid;

	public int ContentHeight => 600;

	private static Label TextLabel(string text, float size = 10f, bool bold = false)
	{
		return new Label
		{
			Text = text,
			Font = Skin.F(size, bold),
			ForeColor = Skin.TextSub,
			BackColor = Color.Transparent,
			TextAlign = ContentAlignment.MiddleLeft
		};
	}

	public PageSpeed(Trainer trainer)
	{
		_trainer = trainer;
		_speed = trainer.Speed;
		BackColor = Skin.AppBg;
		ScrollBox scrollBox = new ScrollBox
		{
			Dock = DockStyle.Fill,
			Padding = new Padding(16, 12, 16, 12)
		};
		_host.Dock = DockStyle.Top;
		_host.Height = ContentHeight - 24;
		_host.BackColor = Skin.AppBg;
		scrollBox.Controls.Add(_host);
		base.Controls.Add(scrollBox);
		Card[] array = new Card[3] { _status, _panel, _notes };
		foreach (Card card in array)
		{
			card.Fill = Skin.CardBg2;
			card.Border = Skin.CardLine;
			card.Radius = 8;
			_host.Controls.Add(card);
		}
		_connection = TextLabel("当前游戏 · 未连接", 11f, bold: true);
		_state = TextLabel("先启动或附加游戏，再开启游戏倍速", 9f);
		_status.Controls.AddRange(_connection, _state);
		Label label = TextLabel("游戏倍速", 12f, bold: true);
		label.ForeColor = Skin.GoldText;
		label.SetBounds(20, 12, 220, 30);
		_mode = TextLabel("正常速度", 10f, bold: true);
		_mode.TextAlign = ContentAlignment.MiddleRight;
		_display = TextLabel("1.00 ×", 36f, bold: true);
		_display.ForeColor = Skin.Gold;
		_display.TextAlign = ContentAlignment.MiddleCenter;
		_number = new NumBox("1")
		{
			Minimum = 0.25,
			Maximum = 5.0,
			Decimals = 2,
			Step = 0.25,
			Suffix = "×"
		};
		_number.AccessibleName = "游戏倍率";
		_number.ValueChanged += delegate
		{
			if (!_sync)
			{
				ChangeRate(_number.Value);
			}
		};
		_slider.Changed += delegate
		{
			if (!_sync)
			{
				ChangeRate(_slider.Rate);
			}
		};
		_enable = new FlatBtn("开启倍速", BtnKind.Primary, 10f, 150);
		_enable.Click += async delegate
		{
			_number.Commit();
			if (_speed.Enabled)
			{
				_speed.Disable();
			}
			else if (_trainer.Active)
			{
				await _speed.EnableAsync(_trainer.Session.Proc.Pid, _trainer.Session.ExePath);
			}
			Sync();
		};
		_reset = new FlatBtn("重置为 1×", BtnKind.Ghost, 10f, 150);
		_reset.Click += delegate
		{
			_speed.Reset();
			Sync();
		};
		_gears = _rates.Select(delegate(double rate)
		{
			FlatBtn flatBtn = new FlatBtn($"{rate:0.##}×", BtnKind.Ghost, 11f, 80);
			flatBtn.Click += delegate
			{
				ChangeRate(rate);
			};
			return flatBtn;
		}).ToArray();
		_panel.Controls.AddRange(label, _mode, _display, _number, _slider, _enable, _reset);
		ControlCollection controls = _panel.Controls;
		Control[] gears = _gears;
		controls.AddRange(gears);
		Label label2 = TextLabel("与局内助手一起使用", 10f, bold: true);
		label2.ForeColor = Skin.GoldText;
		label2.SetBounds(18, 10, 420, 25);
		_interval = TextLabel("", 9f);
		_interval.SetBounds(18, 38, 660, 23);
		Label info = TextLabel("关闭倍速或退出修改器时恢复 1×；异常断开后最长约 2 秒恢复。\n游戏重新启动后需再次手动开启。倍速不会改变系统时间。", 9f);
		info.SetBounds(18, 65, 670, 45);
		_notes.Controls.AddRange(label2, _interval, info);
		Label thanks = TextLabel("感谢 OpenSpeedy 开源项目 · Game1024 · GPL-3.0", 9f);
		thanks.TextAlign = ContentAlignment.MiddleCenter;
		thanks.SetBounds(0, 516, 720, 24);
		_github = Link("GitHub", "https://github.com/game1024/OpenSpeedy");
		_website = Link("OpenSpeedy 官网", "https://game1024.github.io/OpenSpeedy/");
		_host.Controls.AddRange(thanks, _github, _website);
		_host.Resize += delegate
		{
			int width = _host.ClientSize.Width;
			_status.SetBounds(0, 0, width, 74);
			_connection.SetBounds(18, 10, width - 36, 26);
			_state.SetBounds(18, 39, width - 36, 22);
			_panel.SetBounds(0, 86, width, 292);
			_mode.SetBounds(width - 160, 12, 140, 30);
			_display.SetBounds(20, 43, width - 40, 65);
			_number.SetBounds((width - 210) / 2, 112, 210, 30);
			_slider.SetBounds(28, 150, width - 56, 48);
			int num = (width - 40 - 40) / 6;
			for (int j = 0; j < _gears.Length; j++)
			{
				_gears[j].SetBounds(20 + j * (num + 8), 206, num, 30);
			}
			_enable.SetBounds(width / 2 - 156, 250, 150, 30);
			_reset.SetBounds(width / 2 + 6, 250, 150, 30);
			_notes.SetBounds(0, 390, width, 116);
			info.Width = width - 36;
			_interval.Width = width - 36;
			thanks.Width = width;
			_github.SetBounds(width / 2 - 125, 544, 100, 24);
			_website.SetBounds(width / 2 - 10, 544, 150, 24);
		};
		_speed.Changed += Sync;
		base.VisibleChanged += delegate
		{
			PrepareIfNeeded();
		};
		Sync();
	}

	private static LinkLabel Link(string title, string url)
	{
		LinkLabel linkLabel = new LinkLabel();
		linkLabel.Text = title;
		linkLabel.LinkColor = Skin.GoldText;
		linkLabel.ActiveLinkColor = Skin.Gold;
		linkLabel.VisitedLinkColor = Skin.GoldText;
		linkLabel.Font = Skin.F(9f);
		linkLabel.TextAlign = ContentAlignment.MiddleCenter;
		linkLabel.BackColor = Color.Transparent;
		linkLabel.AccessibleDescription = url;
		linkLabel.LinkClicked += delegate
		{
			try
			{
				Process.Start(new ProcessStartInfo(url)
				{
					UseShellExecute = true
				});
			}
			catch (Exception ex)
			{
				MessageBox.Show(ex.Message, "打开链接失败");
			}
		};
		return linkLabel;
	}

	private void ChangeRate(double rate)
	{
		_speed.SetRate(rate);
		Sync();
	}

	public void Sync()
	{
		if (base.IsDisposed)
		{
			return;
		}
		_sync = true;
		_connection.Text = (_trainer.Active ? $"● AzerothSurvivors · PID {_trainer.Session.Proc.Pid}" : "● 未连接游戏");
		_connection.ForeColor = (_trainer.Active ? Skin.Ok : Skin.TextSub);
		_state.Text = _speed.Status;
		_display.Text = $"{_speed.Requested:0.00} ×";
		_mode.Text = ((!_speed.Enabled) ? "未开启" : ((_speed.Requested > 1.0) ? "加速" : ((_speed.Requested < 1.0) ? "慢速" : "正常速度")));
		if (!_number.Editing)
		{
			_number.Value = _speed.Requested;
		}
		_slider.Rate = _speed.Requested;
		_enable.Enabled = _trainer.Active && !_speed.Busy;
		_enable.Text = (_speed.Busy ? "正在连接…" : (_speed.Enabled ? "关闭倍速" : "开启倍速"));
		_reset.Enabled = !_speed.Busy;
		_interval.Text = $"金币 / 重抽 / 放逐补值周期：{SpeedController.LockInterval(_speed.Enabled ? _speed.Requested : 1.0)} 毫秒 · 随倍速调整";
		for (int i = 0; i < _gears.Length; i++)
		{
			BtnKind btnKind = ((Math.Abs(_rates[i] - _speed.Requested) < 0.001) ? BtnKind.Success : BtnKind.Ghost);
			if (_gears[i].Kind != btnKind)
			{
				_gears[i].Kind = btnKind;
				_gears[i].Invalidate();
			}
		}
		_sync = false;
		PrepareIfNeeded();
	}

	private async void PrepareIfNeeded()
	{
		if (!base.IsDisposed && base.Visible && _trainer.Active && !_speed.Busy)
		{
			int pid = _trainer.Session.Proc.Pid;
			if ((!_speed.Ready || _speed.Pid != pid) && _preparePid != pid)
			{
				_preparePid = pid;
				await _speed.PrepareAsync(pid, _trainer.Session.ExePath);
			}
		}
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_speed.Changed -= Sync;
		}
		base.Dispose(disposing);
	}
}
