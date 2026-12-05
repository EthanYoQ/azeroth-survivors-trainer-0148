using System;
using System.Drawing;
using System.Windows.Forms;
using AzerothTrainer.Core;

namespace AzerothTrainer.Ui;

internal class FeatureCell : Ctl
{
	public readonly Feature F;

	public readonly NumBox Num;

	public readonly ToggleSwitch Toggle;

	public Func<bool> PlayerReady = () => false;

	public FeatureCell(Feature f)
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		F = f;
		BackColor = Color.Transparent;
		base.Height = 62;
		Num = new NumBox
		{
			Step = ((f.Step > 0f) ? ((double)f.Step) : 0.05),
			Minimum = f.Min,
			Maximum = f.Max,
			Decimals = ((f.Kind != FeatureKind.IntAdd) ? f.Decimals : 0)
		};
		Num.Value = f.Value;
		Num.Width = 124;
		Num.Height = 30;
		Num.Suffix = f.Unit.TrimStart('+');
		Toggle = new ToggleSwitch
		{
			On = f.Enabled
		};
		Toggle.Toggled += delegate
		{
			Invalidate();
		};
		Num.ValueChanged += delegate
		{
			Invalidate();
		};
		base.Controls.Add(Num);
		base.Controls.Add(Toggle);
		LayoutInputs();
	}

	public void Sync()
	{
		Toggle.Enabled = F.UnavailableReason.Length == 0 || F.Enabled;
		Num.Enabled = F.UnavailableReason.Length == 0;
		if (Toggle.On != F.Enabled)
		{
			Toggle.On = F.Enabled;
		}
		if (!Num.Editing && !Num.HasPendingEdit && Math.Abs(Num.Value - (double)F.Value) > 0.0001)
		{
			Num.Value = F.Value;
		}
		Invalidate();
	}

	private static string Brief(string key)
	{
		return key switch
		{
			"speed" => "面板速度加成", 
			"haste" => "冷却×(1−值)", 
			"luck" => "掉落品质加权", 
			"crit" => "关闭时恢复原值", 
			"armor" => "减伤加成", 
			"dmg" => "伤害乘区", 
			"maxhp" => "加上限并回差值", 
			"xp" => "结算真实生效", 
			"talxp" => "局末经验倍率", 
			"targets" => "额外目标数", 
			"pickup" => "半径绝对加值", 
			"echo" => "二次施放概率", 
			"regen" => "生命回复加成", 
			"area" => "效果范围加成", 
			"drop" => "掉率档位拉满", 
			"speedcap" => "移速倍率上限", 
			"leech" => "职业表统一改", 
			"rgold" => "种族被动追加", 
			_ => "", 
		};
	}

	private (string Text, Color Color) Status()
	{
		if (F.UnavailableReason.Length > 0)
		{
			return (Text: "该版本未确认，已禁用", Color: Skin.Warn);
		}
		if (F.PlayerDataHint.Length > 0)
		{
			return (Text: "数据异常，已暂停", Color: Skin.Warn);
		}
		if (F.Enabled)
		{
			switch (F.ApplyStatus)
			{
			case "待进冒险":
				return (Text: "进冒险后生效", Color: Skin.Warn);
			case "待初始化":
				return (Text: "待初始化", Color: Skin.Warn);
			case "写入失败":
				return (Text: "写入失败", Color: Skin.Err);
			case "下局生效":
				return (Text: "下局生效", Color: Skin.Warn);
			case "重算模式":
				return (Text: "需游戏重算", Color: Skin.TextSub);
			default:
				return (Text: F.ApplyStatus, Color: Skin.Ok);
			case "待连接":
				break;
			}
		}
		bool flag;
		switch (F.ApplyStatus)
		{
		case "待重算":
		case "重算模式":
		case "写入失败":
		case "关闭失败":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return (Text: F.ApplyStatus, Color: Skin.Warn);
		}
		string text = Brief(F.Key);
		return (Text: (text.Length > 0) ? text : F.Hint, Color: Skin.TextMute);
	}

	protected override void OnResize(EventArgs e)
	{
		base.OnResize(e);
		LayoutInputs();
	}

	private void LayoutInputs()
	{
		if (Num != null && Toggle != null)
		{
			Toggle.SetBounds(base.Width - 12 - 48, (base.Height - 28) / 2, 48, 28);
			Num.Location = new Point(Toggle.Left - 8 - Num.Width, (base.Height - Num.Height) / 2);
		}
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.Clear(base.Surface);
		bool flag = F.UnavailableReason.Length > 0;
		Rectangle r = new Rectangle(0, 0, base.Width, base.Height);
		Skin.FillRound(graphics, r, 6, Toggle.On ? Skin.CardOn : Skin.CardBg2);
		Skin.StrokeRound(graphics, r, 6, Toggle.On ? Skin.CardOnLine : Skin.CardLineSoft);
		if (Toggle.On)
		{
			Skin.FillRound(graphics, new Rectangle(1, 9, 3, base.Height - 18), 2, Skin.OnBar);
		}
		Rectangle r2 = new Rectangle(10, (base.Height - 20) / 2, 46, 20);
		Skin.FillRound(graphics, r2, 4, Skin.HotkeyBg);
		Skin.TextCenter(graphics, F.Hotkey, Skin.F(9f), Toggle.On ? Skin.Hotkey : Skin.TextMute, r2);
		int num = 64;
		int w = Num.Left - num - 8;
		int num2 = Math.Max(5, (base.Height - 40) / 2);
		Skin.TextLeft(c: (!flag) ? (Toggle.On ? Skin.GoldText : Skin.Text) : Skin.TextMute, g: graphics, s: F.Name, f: Skin.F(10.5f, bold: true), x: num, y: num2, w: w, h: 21);
		var (s, color) = Status();
		Skin.TextLeft(graphics, s, Skin.F(9f), flag ? Skin.TextMute : color, num, num2 + 21, w, 16);
	}
}
