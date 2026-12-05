using System;
using System.Drawing;
using System.Windows.Forms;
using AzerothTrainer.Core;

namespace AzerothTrainer.Ui;

internal class RunCard : Ctl
{
	public readonly Feature F;

	public readonly NumBox Num;

	public readonly ToggleSwitch Toggle;

	private readonly string _hint;

	private readonly string _note;

	private string _live = "当前 —";

	private Color _liveColor = Skin.TextMute;

	private readonly ToolTip _tip = new ToolTip
	{
		AutoPopDelay = 15000
	};

	public RunCard(Feature f, string hint, string note)
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		F = f;
		_hint = hint;
		_note = note;
		BackColor = Color.Transparent;
		base.Height = 190;
		Num = new NumBox
		{
			Step = ((f.Step > 0f) ? f.Step : 1f),
			Minimum = f.Min,
			Maximum = f.Max,
			Decimals = ((f.Kind != FeatureKind.IntAdd) ? f.Decimals : 0),
			Width = 110,
			Height = 32,
			Suffix = f.Unit
		};
		Num.Value = f.Value;
		Num.ValueChanged += delegate
		{
			Invalidate();
		};
		Toggle = new ToggleSwitch
		{
			On = f.Enabled
		};
		Toggle.Toggled += delegate
		{
			Invalidate();
		};
		base.Controls.Add(Num);
		base.Controls.Add(Toggle);
	}

	public void Sync()
	{
		Toggle.Enabled = F.UnavailableReason.Length == 0 || F.Enabled;
		Num.Enabled = F.UnavailableReason.Length == 0;
		_tip.SetToolTip(this, (F.UnavailableReason.Length > 0) ? F.UnavailableReason : ((F.PlayerDataHint.Length > 0) ? F.PlayerDataHint : F.Hint));
		if (Toggle.On != F.Enabled)
		{
			Toggle.On = F.Enabled;
		}
		if (!Num.Editing && !Num.HasPendingEdit && Math.Abs(Num.Value - (double)F.Value) > 0.0001)
		{
			Num.Value = F.Value;
		}
		string liveText = F.LiveText;
		if (F.UnavailableReason.Length > 0)
		{
			_live = "该版本未定位";
			_liveColor = Skin.Warn;
		}
		else if (F.PlayerDataHint.Length > 0 || F.PlayerDataBlocked)
		{
			_live = (F.Enabled ? "异常暂停 · 复核后自动恢复" : "已关闭 · 数据复核中");
			_liveColor = Skin.Warn;
		}
		else if (F.ApplyStatus == "写入失败")
		{
			_live = "写入失败 · 查看定位详情";
			_liveColor = Skin.Err;
		}
		else if (liveText == "需校准")
		{
			_live = "需校准 · 采集三次不同数值";
			_liveColor = Skin.Warn;
		}
		else if (liveText.Length == 0)
		{
			_live = "当前 —（未进入冒险）";
			_liveColor = Skin.TextMute;
		}
		else
		{
			_live = "当前 " + liveText + ((F.Key == "gold") ? " 枚" : "");
			_liveColor = Skin.GoldText;
		}
		Invalidate();
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_tip.Dispose();
		}
		base.Dispose(disposing);
	}

	protected override void OnResize(EventArgs e)
	{
		base.OnResize(e);
		if (Num != null && Toggle != null)
		{
			Num.SetBounds(14, base.Height - 84, base.Width - 28, 32);
			Toggle.SetBounds(base.Width - 14 - 48, 10, 48, 28);
		}
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.Clear(base.Surface);
		Rectangle r = new Rectangle(0, 0, base.Width, base.Height);
		Skin.FillRound(graphics, r, 8, Toggle.On ? Skin.CardOn : Skin.CardBg);
		Skin.StrokeRound(graphics, r, 8, Toggle.On ? Skin.CardOnLine : Skin.CardLine);
		if (Toggle.On)
		{
			Skin.FillRound(graphics, new Rectangle(1, 12, 3, base.Height - 24), 2, Skin.OnBar);
		}
		Skin.TextLeft(graphics, F.Name, Skin.F(10.5f, bold: true), Toggle.On ? Skin.GoldText : Skin.Text, 14, 11, base.Width - 78, 22);
		Rectangle r2 = new Rectangle(14, 38, 50, 18);
		Skin.FillRound(graphics, r2, 4, Skin.HotkeyBg);
		Skin.TextCenter(graphics, F.Hotkey, Skin.F(9f), Toggle.On ? Skin.Hotkey : Skin.TextMute, r2);
		Skin.TextLeft(graphics, _hint, Skin.F(9f), Skin.TextMute, 70, 38, base.Width - 84, 18);
		Skin.TextLeft(graphics, _note, Skin.F(9f), Skin.TextMute, 16, 60, base.Width - 32, 18);
		Skin.TextLeft(graphics, _live, Skin.F(9f), _liveColor, 14, base.Height - 46, base.Width - 28, 18);
	}
}
