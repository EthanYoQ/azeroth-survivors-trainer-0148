using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace AzerothTrainer.Ui;

internal class QualityChip : Ctl
{
	private bool _sel;

	private bool _hover;

	public Color DotColor = Skin.Quality[0];

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public bool Selected
	{
		get
		{
			return _sel;
		}
		set
		{
			if (_sel != value)
			{
				_sel = value;
				Invalidate();
			}
		}
	}

	public QualityChip(string text, Color dot, int h = 26)
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		Text = text;
		DotColor = dot;
		Font = Skin.F(9f);
		base.Height = h;
		base.Width = TextRenderer.MeasureText(text, Font).Width + 30;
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
			Invalidate();
		};
		base.Click += delegate
		{
			Selected = !Selected;
		};
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.Clear(base.Surface);
		Rectangle rectangle = new Rectangle(0, 0, base.Width, base.Height);
		Rectangle r = rectangle;
		Color c = ((!_sel) ? (_hover ? Skin.Hover : Skin.ChipBg) : Skin.ChipOnBg);
		Skin.FillRound(graphics, r, 5, c);
		Skin.StrokeRound(graphics, rectangle, 5, _sel ? Skin.Gold : Skin.ChipLine);
		int width = TextRenderer.MeasureText(Text, Font).Width;
		int num = Math.Max(8, (base.Width - (13 + width)) / 2);
		Skin.Dot(graphics, num + 3, base.Height / 2, 7, _sel ? DotColor : Color.FromArgb(DotColor.R / 2 + 20, DotColor.G / 2 + 20, DotColor.B / 2 + 20));
		Skin.TextLeft(graphics, Text, Font, _sel ? Skin.Text : Skin.TextSub, num + 13, 0, width + 6, base.Height);
	}
}
