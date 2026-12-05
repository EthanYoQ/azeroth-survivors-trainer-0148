using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace AzerothTrainer.Ui;

internal class ConnPill : Ctl
{
	private ConnState _state;

	private bool _hover;

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public ConnState State
	{
		get
		{
			return _state;
		}
		set
		{
			if (_state != value)
			{
				_state = value;
				base.Width = Measure();
				Invalidate();
				this.StateChanged?.Invoke(this, EventArgs.Empty);
			}
		}
	}

	public event EventHandler? StateChanged;

	public ConnPill()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		base.Size = new Size(112, 26);
		BackColor = Color.Transparent;
		Font = Skin.F(9f, bold: true);
		base.MouseEnter += delegate
		{
			_hover = true;
			Invalidate();
		};
		base.MouseLeave += delegate
		{
			_hover = false;
			Invalidate();
		};
	}

	private int Measure()
	{
		return TextRenderer.MeasureText(TextOf(), Font).Width + 34;
	}

	private string TextOf()
	{
		return _state switch
		{
			ConnState.Online => "已连接游戏", 
			ConnState.Pending => "已连接 · 待进冒险", 
			ConnState.Degraded => "部分需校准", 
			_ => "未连接游戏", 
		};
	}

	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		base.Width = Measure();
	}

	protected unsafe override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.Clear(Skin.NavBg);
		object obj = _state switch
		{
			ConnState.Online => (Skin.Ok, Skin.OkBg, Skin.OkLine), 
			ConnState.Pending => (Skin.Warn, Skin.WarnBg, Skin.WarnLine), 
			ConnState.Degraded => (Skin.Warn, Skin.WarnBg, Skin.WarnLine), 
			_ => (Skin.Err, Skin.ErrBg, Skin.ErrLine), 
		};
		Color item = ((ValueTuple<Color, Color, Color>*)(&obj))->Item1;
		Color item2 = ((ValueTuple<Color, Color, Color>*)(&obj))->Item2;
		Color item3 = ((ValueTuple<Color, Color, Color>*)(&obj))->Item3;
		Rectangle r = new Rectangle(0, 0, base.Width, base.Height);
		Skin.FillRound(graphics, r, base.Height / 2, _hover ? Color.FromArgb(Math.Min(255, item2.R + 8), Math.Min(255, item2.G + 8), Math.Min(255, item2.B + 6)) : item2);
		Skin.StrokeRound(graphics, r, base.Height / 2, item3);
		Skin.Dot(graphics, 13, base.Height / 2, 7, item);
		Skin.TextLeft(graphics, TextOf(), Font, item, 21, 0, base.Width - 24, base.Height);
	}
}
