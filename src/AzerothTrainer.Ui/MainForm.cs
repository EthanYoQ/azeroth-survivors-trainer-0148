using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using AzerothTrainer.Core;

namespace AzerothTrainer.Ui;

internal sealed class MainForm : Form
{
	private struct POINT
	{
		public int X;

		public int Y;
	}

	private struct MINMAXINFO
	{
		public POINT Reserved;

		public POINT MaxSize;

		public POINT MaxPosition;

		public POINT MinTrackSize;

		public POINT MaxTrackSize;
	}

	private const int TitleH = 40;

	private const int NavH = 48;

	private const int BarH = 54;

	private readonly Trainer _t;

	private readonly SaveStore _store;

	private readonly Timer _timer;

	private readonly TabBar _tabs;

	private readonly ConnPill _pill;

	private readonly FlatBtn _path;

	private readonly FlatBtn _launch;

	private readonly BufferedPanel _navHost;

	private readonly BufferedPanel _content;

	private readonly BottomBar _bar;

	private readonly PageLive _live;

	private readonly PageSave _save;

	private readonly PageRun _run;

	private readonly PageSpeed _speed;

	private Control[] _pages = Array.Empty<Control>();

	private int _minTrackH = 720;

	private string _saveStatus = "未读取存档 · 读档后才能编辑";

	private Color _saveStatusColor = Skin.TextSub;

	private string? _notice;

	private DateTime _noticeUntil;

	private readonly CaptionBtn _captionClose;

	private readonly CaptionBtn _captionMin;

	private const uint MOD_CONTROL = 2u;

	private const int WM_HOTKEY = 786;

	private static readonly Dictionary<string, uint> Vk = new Dictionary<string, uint>
	{
		["Ctrl+0"] = 48u,
		["Ctrl+1"] = 49u,
		["Ctrl+2"] = 50u,
		["Ctrl+3"] = 51u,
		["Ctrl+4"] = 52u,
		["Ctrl+5"] = 53u,
		["Ctrl+6"] = 54u,
		["Ctrl+7"] = 55u,
		["Ctrl+8"] = 56u,
		["Ctrl+9"] = 57u,
		["Ctrl+Q"] = 81u,
		["Ctrl+W"] = 87u,
		["Ctrl+E"] = 69u,
		["Ctrl+R"] = 82u,
		["Ctrl+T"] = 84u,
		["Ctrl+Y"] = 89u,
		["Ctrl+U"] = 85u,
		["Ctrl+I"] = 73u,
		["Ctrl+J"] = 74u,
		["Ctrl+K"] = 75u,
		["Ctrl+B"] = 66u
	};

	private const int WM_NCHITTEST = 132;

	private const int WM_GETMINMAXINFO = 36;

	private const int HTLEFT = 10;

	private const int HTRIGHT = 11;

	private const int HTTOP = 12;

	private const int HTTOPLEFT = 13;

	private const int HTTOPRIGHT = 14;

	private const int HTBOTTOM = 15;

	private const int HTBOTTOMLEFT = 16;

	private const int HTBOTTOMRIGHT = 17;

	private readonly AchievementSync _achievementSync = new AchievementSync();

	public MainForm(bool loadSettings = true)
	{
		MainForm mainForm = this;
		_t = new Trainer(loadSettings);
		_store = new SaveStore
		{
			ExePath = () => mainForm._t.ExePath
		};
		Text = "艾泽拉斯幸存者 · 修改器 v4.2.1";
		base.Icon = AppIcon.Master;
		base.FormBorderStyle = FormBorderStyle.None;
		base.StartPosition = FormStartPosition.CenterScreen;
		base.ClientSize = new Size(780, 950);
		MinimumSize = new Size(780, 720);
		BackColor = Skin.AppBg;
		DoubleBuffered = true;
		base.AutoScaleMode = AutoScaleMode.None;
		base.KeyPreview = true;
		_navHost = new BufferedPanel
		{
			BackColor = Skin.NavBg
		};
		_navHost.Paint += delegate(object? _, PaintEventArgs e)
		{
			using Pen pen = new Pen(Skin.LineSoft);
			e.Graphics.DrawLine(pen, 0, mainForm._navHost.Height - 1, mainForm._navHost.Width, mainForm._navHost.Height - 1);
		};
		_tabs = new TabBar(new string[4] { "实时修改", "存档编辑", "局内助手", "游戏倍速" })
		{
			Location = new Point(0, 0),
			Size = new Size(330, 48)
		};
		_tabs.SelectedChanged += delegate
		{
			mainForm.SwitchPage(mainForm._tabs.SelectedIndex);
		};
		_pill = new ConnPill();
		_path = new FlatBtn("游戏路径", BtnKind.Ghost, 9.5f, 88);
		_path.Click += delegate
		{
			mainForm.PickExePath();
		};
		_launch = new FlatBtn("启动游戏", BtnKind.Primary, 9.5f, 104);
		_launch.Click += delegate
		{
			mainForm.DoLaunch();
		};
		_navHost.Controls.AddRange(_tabs, _pill, _path, _launch);
		_navHost.Resize += delegate
		{
			mainForm.LayoutNav();
		};
		_pill.StateChanged += delegate
		{
			mainForm.LayoutNav();
		};
		_live = new PageLive(_t);
		_save = new PageSave(_t, _store);
		_run = new PageRun(_t);
		_speed = new PageSpeed(_t);
		_pages = new Control[4] { _live, _save, _run, _speed };
		_run.ContentHeightChanged += delegate
		{
			if (mainForm._run.Visible)
			{
				mainForm.FitToPage();
			}
		};
		_content = new BufferedPanel
		{
			BackColor = Skin.AppBg
		};
		Control[] pages = _pages;
		foreach (Control control in pages)
		{
			control.Dock = DockStyle.Fill;
			control.Visible = false;
			_content.Controls.Add(control);
		}
		_bar = new BottomBar();
		_save.Status = delegate(string text, Color color)
		{
			mainForm._saveStatus = text;
			mainForm._saveStatusColor = color;
			if (mainForm._tabs.SelectedIndex == 1)
			{
				mainForm._bar.SetLeft(text, color);
			}
		};
		base.Controls.Add(_content);
		base.Controls.Add(_bar);
		base.Controls.Add(_navHost);
		CaptionBtn captionBtn = new CaptionBtn(close: true);
		CaptionBtn captionBtn2 = new CaptionBtn(close: false);
		captionBtn.Click += delegate
		{
			mainForm.Close();
		};
		captionBtn2.Click += delegate
		{
			mainForm.WindowState = FormWindowState.Minimized;
		};
		base.Controls.Add(captionBtn);
		base.Controls.Add(captionBtn2);
		_captionClose = captionBtn;
		_captionMin = captionBtn2;
		_t.Changed += OnBackendChanged;
		_t.Notice += ShowNotice;
		_timer = new Timer
		{
			Interval = 400
		};
		_timer.Tick += delegate
		{
			try
			{
				mainForm._t.Tick();
				if (loadSettings)
				{
					mainForm.RefreshAchievementSync();
				}
				mainForm._timer.Interval = mainForm._t.RefreshInterval;
			}
			catch (Exception ex)
			{
				try
				{
					mainForm._bar.SetLeft("界面刷新异常: " + ex.Message, Skin.Err);
				}
				catch
				{
				}
			}
		};
		base.Resize += delegate
		{
			mainForm.DoLayout();
		};
		DoLayout();
		SwitchPage(0);
		SyncConn();
	}

	private async void RefreshAchievementSync()
	{
		string path = _t.ExePath;
		try
		{
			string text = await _achievementSync.PollAsync(path);
			if (text != null && !base.IsDisposed && path == _t.ExePath)
			{
				ReportAchievementSync(text, Skin.Ok);
			}
		}
		catch (Exception ex)
		{
			if (!base.IsDisposed && path == _t.ExePath)
			{
				ReportAchievementSync("成就同步：" + ex.Message, Skin.Warn);
			}
		}
	}

	private void ReportAchievementSync(string detail, Color color)
	{
		_save.SetAchievementNotice(detail, color);
		if (_tabs.SelectedIndex == 1)
		{
			_bar.SetLeft(detail, color);
		}
		else
		{
			ShowNotice(detail, color);
		}
	}

	internal void ShowPage(int index)
	{
		if (index >= 0 && index < _pages.Length)
		{
			if (_tabs.SelectedIndex == index)
			{
				SwitchPage(index);
			}
			else
			{
				_tabs.SelectedIndex = index;
			}
			_tabs.Invalidate();
		}
	}

	private void DoLayout()
	{
		_navHost.SetBounds(0, 40, base.ClientSize.Width, 48);
		_bar.SetBounds(0, base.ClientSize.Height - 54, base.ClientSize.Width, 54);
		_content.SetBounds(0, 88, base.ClientSize.Width, base.ClientSize.Height - 40 - 48 - 54);
		LayoutNav();
		_captionClose.Location = new Point(base.ClientSize.Width - 46, 8);
		_captionMin.Location = new Point(base.ClientSize.Width - 88, 8);
	}

	private void LayoutNav()
	{
		int width = _navHost.Width;
		_launch.Location = new Point(width - 12 - _launch.Width, (48 - _launch.Height) / 2);
		_path.Location = new Point(_launch.Left - 10 - _path.Width, (48 - _path.Height) / 2);
		_pill.Location = new Point(_path.Left - 10 - _pill.Width, (48 - _pill.Height) / 2);
		_tabs.Width = Math.Max(300, _pill.Left - 8);
	}

	private void SwitchPage(int index)
	{
		for (int i = 0; i < _pages.Length; i++)
		{
			_pages[i].Visible = i == index;
		}
		switch (index)
		{
		case 0:
			_bar.Configure("● 未启动游戏", Skin.TextSub, ("兼容检查", BtnKind.Ghost, CheckCompat), ("附加游戏", BtnKind.Ghost, DoAttach));
			break;
		case 1:
			_bar.Configure(_saveStatus, _saveStatusColor, ("备份存档", BtnKind.Ghost, delegate
			{
				_save.Backup();
			}), ("重新读取", BtnKind.Ghost, delegate
			{
				_save.LoadSave();
			}), ("存档诊断", BtnKind.Ghost, delegate
			{
				_save.ShowDiagnostics();
			}), ("应用修改", BtnKind.Primary, delegate
			{
				_save.ApplyChanges();
			}));
			break;
		case 3:
			_bar.Configure("游戏整体倍速 · 关闭后恢复正常速度", Skin.TextSub, ("附加游戏", BtnKind.Ghost, DoAttach));
			_speed.Sync();
			break;
		default:
			_bar.Configure("仅在冒险中生效 · 关闭开关只停止锁定, 不还原当前值", Skin.TextSub, ("定位详情", BtnKind.Ghost, ShowLocateReport), ("全部关闭", BtnKind.Ghost, delegate
			{
				_run.AllOff();
			}));
			break;
		}
		if (index == 0)
		{
			SyncConn();
		}
		if (index == 2)
		{
			_run.SyncFromBackend();
		}
		FitToPage();
	}

	private void FitToPage()
	{
		int value = 142 + _tabs.SelectedIndex switch
		{
			1 => _save.ContentHeight, 
			2 => _run.ContentHeight, 
			3 => _speed.ContentHeight, 
			_ => _live.ContentHeight, 
		};
		Rectangle workingArea = Screen.FromControl(this).WorkingArea;
		value = (_minTrackH = Math.Clamp(value, Math.Min(620, Math.Max(200, workingArea.Height - 16)), Math.Max(200, workingArea.Height - 16)));
		MinimumSize = new Size(780, value);
		if (base.Height != value)
		{
			int num = base.Top;
			if (num + value > workingArea.Bottom - 8)
			{
				num = Math.Max(workingArea.Top + 8, workingArea.Bottom - 8 - value);
			}
			SetBounds(base.Left, num, 780, value);
		}
	}

	private void OnBackendChanged()
	{
		SyncConn();
		if (_tabs.SelectedIndex == 0)
		{
			_live.SyncFromBackend();
		}
		else if (_tabs.SelectedIndex == 3)
		{
			_speed.Sync();
		}
		else if (_tabs.SelectedIndex == 2)
		{
			_run.SyncFromBackend();
		}
	}

	private void SyncConn()
	{
		ConnState state = _t.State;
		_pill.State = state;
		if (_tabs.SelectedIndex == 0 && (_notice == null || !(DateTime.UtcNow < _noticeUntil)))
		{
			_notice = null;
			switch (state)
			{
			case ConnState.Online:
				_bar.SetLeft("● 已连接", Skin.Ok);
				break;
			case ConnState.Pending:
				_bar.SetLeft("● 已连接", Skin.Warn);
				break;
			case ConnState.Degraded:
				_bar.SetLeft(_t.Active ? "● 已连接" : "● 未启动游戏", Skin.Warn);
				break;
			default:
				_bar.SetLeft("● 未启动游戏 · 18 项实时属性", Skin.Err);
				break;
			}
		}
	}

	private void ShowNotice(string text, Color color)
	{
		if (_tabs.SelectedIndex == 0)
		{
			_notice = text;
			_noticeUntil = DateTime.UtcNow.AddSeconds(3.0);
			_bar.SetLeft(text, color);
		}
	}

	private void DoLaunch()
	{
		try
		{
			_t.Launch();
		}
		catch (Exception error)
		{
			ShowFailure("启动失败", error);
		}
		SyncConn();
	}

	private void DoAttach()
	{
		try
		{
			_t.Attach();
		}
		catch (Exception error)
		{
			ShowFailure("附加失败", error);
		}
		SyncConn();
	}

	private void PickExePath()
	{
		using OpenFileDialog openFileDialog = new OpenFileDialog
		{
			Title = "选择 AzerothSurvivors.exe",
			Filter = "AzerothSurvivors.exe|AzerothSurvivors.exe|可执行文件 (*.exe)|*.exe",
			CheckFileExists = true
		};
		try
		{
			if (File.Exists(_t.ExePath))
			{
				openFileDialog.InitialDirectory = Path.GetDirectoryName(_t.ExePath);
			}
		}
		catch
		{
		}
		if (openFileDialog.ShowDialog(this) != DialogResult.OK)
		{
			return;
		}
		try
		{
			_t.SetExePath(openFileDialog.FileName);
			ShowNotice("● 游戏路径已更新: " + openFileDialog.FileName, Skin.Ok);
		}
		catch (Exception ex)
		{
			MessageBox.Show(this, ex.Message, "保存路径失败");
		}
	}

	private void CheckCompat()
	{
		try
		{
			if (!_t.Active)
			{
				_t.Session.Prepare();
			}
			using Form form = new Form
			{
				Text = "兼容检查",
				ClientSize = new Size(680, 560),
				StartPosition = FormStartPosition.CenterParent,
				BackColor = Skin.AppBg,
				ForeColor = Skin.Text,
				Font = Skin.F(9.5f),
				ShowIcon = false
			};
			TextBox textBox = new TextBox
			{
				Dock = DockStyle.Fill,
				Multiline = true,
				ReadOnly = true,
				ScrollBars = ScrollBars.Both,
				BackColor = Skin.Inset,
				ForeColor = Skin.Text,
				BorderStyle = BorderStyle.None,
				Text = _t.Session.CompatibilityReport().Replace("\n", "\r\n")
			};
			Skin.DarkScrollbars(textBox);
			form.Controls.Add(textBox);
			form.ShowDialog(this);
		}
		catch (Exception error)
		{
			ShowFailure("兼容检查失败", error);
		}
	}

	private void ShowFailure(string title, Exception error)
	{
		using Form form = CreateFailureReport(title, "修改器 v4.2.1\r\n游戏路径：" + _t.ExePath + "\r\n\r\n" + error.Message);
		form.ShowDialog(this);
	}

	internal static Form CreateFailureReport(string title, string report)
	{
		Rectangle workingArea = Screen.FromPoint(System.Windows.Forms.Cursor.Position).WorkingArea;
		Form obj = new Form
		{
			Text = title + " · 识别详情",
			StartPosition = FormStartPosition.CenterParent,
			Size = new Size(Math.Min(700, workingArea.Width), Math.Min(520, workingArea.Height)),
			BackColor = Skin.AppBg,
			ForeColor = Skin.Text,
			Font = Skin.F(10f),
			ShowIcon = false,
			Padding = new Padding(12)
		};
		TextBox text = new TextBox
		{
			Dock = DockStyle.Fill,
			Multiline = true,
			ReadOnly = true,
			WordWrap = true,
			ScrollBars = ScrollBars.Vertical,
			BackColor = Skin.Inset,
			ForeColor = Skin.Text,
			BorderStyle = BorderStyle.None,
			Text = report.Replace("\r\n", "\n").Replace("\n", "\r\n")
		};
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
		{
			Dock = DockStyle.Bottom,
			Height = 44,
			FlowDirection = FlowDirection.RightToLeft,
			Padding = new Padding(0, 8, 0, 0)
		};
		Button button = new Button
		{
			Text = "关闭",
			AutoSize = true,
			DialogResult = DialogResult.OK,
			FlatStyle = FlatStyle.Flat,
			BackColor = Skin.Inset,
			ForeColor = Skin.Text
		};
		Button copy = new Button
		{
			Text = "复制详情",
			AutoSize = true,
			FlatStyle = FlatStyle.Flat,
			BackColor = Skin.Inset,
			ForeColor = Skin.Text
		};
		copy.Click += delegate
		{
			try
			{
				Clipboard.SetText(text.Text);
				copy.Text = "已复制";
			}
			catch (ExternalException)
			{
				copy.Text = "复制失败，可选中文本";
			}
		};
		flowLayoutPanel.Controls.Add(button);
		flowLayoutPanel.Controls.Add(copy);
		obj.Controls.Add(text);
		obj.Controls.Add(flowLayoutPanel);
		obj.CancelButton = button;
		obj.Shown += delegate
		{
			text.SelectionStart = 0;
			text.SelectionLength = 0;
			text.ScrollToCaret();
		};
		Skin.DarkScrollbars(text);
		return obj;
	}

	private void ShowLocateReport()
	{
		using Form form = new Form
		{
			Text = "局内助手 · 自动定位详情",
			ClientSize = new Size(680, 520),
			StartPosition = FormStartPosition.CenterParent,
			BackColor = Skin.AppBg,
			ForeColor = Skin.Text,
			Font = Skin.F(9.5f),
			ShowIcon = false
		};
		TextBox textBox = new TextBox
		{
			Dock = DockStyle.Fill,
			Multiline = true,
			ReadOnly = true,
			ScrollBars = ScrollBars.Both,
			BackColor = Skin.Inset,
			ForeColor = Skin.Text,
			BorderStyle = BorderStyle.None,
			Text = _t.LocateReport().Replace("\n", "\r\n")
		};
		Skin.DarkScrollbars(textBox);
		form.Controls.Add(textBox);
		form.ShowDialog(this);
	}

	[DllImport("user32.dll")]
	private static extern bool RegisterHotKey(nint h, int id, uint mod, uint vk);

	[DllImport("user32.dll")]
	private static extern bool UnregisterHotKey(nint h, int id);

	private void RegisterAllHotkeys()
	{
		for (int i = 0; i < _t.Feats.Count; i++)
		{
			if (Vk.TryGetValue(_t.Feats[i].Hotkey, out var value))
			{
				RegisterHotKey(base.Handle, i + 1, 2u, value);
			}
		}
	}

	protected override void OnLoad(EventArgs e)
	{
		base.OnLoad(e);
		RegisterAllHotkeys();
		_timer.Start();
		SyncConn();
	}

	protected override void OnFormClosing(FormClosingEventArgs e)
	{
		_timer.Stop();
		for (int i = 1; i <= _t.Feats.Count; i++)
		{
			UnregisterHotKey(base.Handle, i);
		}
		base.OnFormClosing(e);
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_timer?.Dispose();
			_t?.Speed.Dispose();
			_t?.Session.Shutdown();
		}
		base.Dispose(disposing);
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.Clear(Skin.AppBg);
		int width = base.ClientSize.Width;
		Skin.FillRound(graphics, new Rectangle(0, 0, width, 40), 0, Skin.TitleBg);
		Skin.DrawBadge(graphics, AppIcon.Get(28), new Rectangle(10, 6, 28, 28));
		Skin.TextLeft(graphics, "艾泽拉斯幸存者 · 修改器", Skin.F(10.5f, bold: true), Skin.GoldText, 46, 0, 210, 40);
		Skin.TextLeft(graphics, "v4.2.1", Skin.F(9f), Skin.TextMute, 250, 0, 60, 40);
		Skin.TextLeft(graphics, "0.148 临时模式", Skin.F(9f), Skin.TextSub, 310, 0, 174, 40);
		Skin.TextRight(graphics, "内存补丁 · 热键实时开关", Skin.F(9f), Skin.TextMute, width - 400, 0, 300, 40);
		using Pen pen = new Pen(Skin.LineSoft);
		graphics.DrawLine(pen, 0, 39, width, 39);
		using Pen pen2 = new Pen(Skin.InsetLine);
		graphics.DrawRectangle(pen2, 0, 0, width - 1, base.ClientSize.Height - 1);
	}

	[DllImport("user32.dll")]
	private static extern bool ReleaseCapture();

	[DllImport("user32.dll")]
	private static extern nint SendMessage(nint h, int msg, nint w, nint l);

	protected override void OnMouseDown(MouseEventArgs e)
	{
		if (e.Button == MouseButtons.Left && e.Y < 40)
		{
			ReleaseCapture();
			SendMessage(base.Handle, 161, 2, IntPtr.Zero);
		}
		base.OnMouseDown(e);
	}

	protected override void WndProc(ref Message m)
	{
		if (m.Msg == 786)
		{
			_t.ToggleByIndex(((IntPtr)m.WParam).ToInt32() - 1);
			return;
		}
		if (m.Msg == 36)
		{
			MINMAXINFO structure = Marshal.PtrToStructure<MINMAXINFO>(m.LParam);
			structure.MinTrackSize = new POINT
			{
				X = 780,
				Y = _minTrackH
			};
			Marshal.StructureToPtr(structure, m.LParam, fDeleteOld: false);
		}
		else if (m.Msg == 132)
		{
			base.WndProc(ref m);
			if ((int)m.Result == 1)
			{
				POINT pOINT = new POINT
				{
					X = (short)(((IntPtr)m.LParam).ToInt64() & 0xFFFF),
					Y = (short)((((IntPtr)m.LParam).ToInt64() >> 16) & 0xFFFF)
				};
				Point point = PointToClient(new Point(pOINT.X, pOINT.Y));
				bool flag = point.X <= 6;
				bool flag2 = point.X >= base.ClientSize.Width - 6;
				bool flag3 = point.Y <= 6;
				bool flag4 = point.Y >= base.ClientSize.Height - 6;
				int? num = ((flag && flag3) ? new int?(13) : ((flag2 && flag3) ? new int?(14) : ((flag && flag4) ? new int?(16) : ((flag2 && flag4) ? new int?(17) : (flag ? new int?(10) : (flag2 ? new int?(11) : ((!flag3) ? (flag4 ? new int?(15) : ((int?)null)) : new int?(12))))))));
				if (num.HasValue)
				{
					int valueOrDefault = num.GetValueOrDefault();
					m.Result = valueOrDefault;
				}
			}
			return;
		}
		base.WndProc(ref m);
	}
}
