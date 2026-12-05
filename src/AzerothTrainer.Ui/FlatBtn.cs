using System;
using System.Drawing;
using System.Windows.Forms;

namespace AzerothTrainer.Ui;

internal class FlatBtn : Ctl
{
	private bool _hover;

	private bool _press;

	public BtnKind Kind;

	public FlatBtn(string text, BtnKind kind = BtnKind.Ghost, float font = 9.5f, int w = 96, int h = 30)
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		Text = text;
		Kind = kind;
		Font = Skin.F(font, bold: true);
		base.Size = new Size(w, h);
		BackColor = Color.Transparent;
		Cursor = Cursors.Hand;
		base.MouseEnter += delegate
		{
			_hover = true;
			Invalidate();
		};
		base.MouseLeave += delegate
		{
			_hover = false;
			_press = false;
			Invalidate();
		};
		base.MouseDown += delegate
		{
			_press = true;
			Invalidate();
		};
		base.MouseUp += delegate
		{
			_press = false;
			Invalidate();
		};
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.Clear(base.Surface);
		Rectangle r = new Rectangle(0, 0, base.Width, base.Height);
		Color c;
		Color c2;
		switch (Kind)
		{
		case BtnKind.Primary:
			c = ((!_press) ? (_hover ? Color.FromArgb(126, 44, 36) : Skin.Cta) : Color.FromArgb(84, 27, 23));
			c2 = Skin.CtaLine;
			break;
		case BtnKind.Success:
			c = ((!_press) ? (_hover ? Color.FromArgb(42, 60, 34) : Skin.OkBg) : Color.FromArgb(28, 40, 23));
			c2 = Skin.OkLine;
			break;
		default:
			c = ((!_press) ? (_hover ? Skin.Hover : Skin.BtnBg) : Skin.Pressed);
			c2 = (_hover ? Skin.CardLineHi : Skin.BtnLine);
			break;
		}
		Skin.FillRound(graphics, r, 6, c);
		Skin.StrokeRound(graphics, r, 6, c2);
		Skin.TextCenter(c: (Kind != BtnKind.Success) ? ((Kind == BtnKind.Primary) ? Skin.GoldText : Skin.Text) : Skin.Ok, g: graphics, s: Text, f: Font, r: r);
	}

	protected override void OnTextChanged(EventArgs e)
	{
		base.OnTextChanged(e);
		Invalidate();
	}

	protected override void OnEnabledChanged(EventArgs e)
	{
		base.OnEnabledChanged(e);
		Invalidate();
	}
}
