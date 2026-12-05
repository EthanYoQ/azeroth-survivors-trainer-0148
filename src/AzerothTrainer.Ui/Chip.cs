using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace AzerothTrainer.Ui;

internal class Chip : Ctl
{
	private bool _sel;

	private bool _hover;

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

	public Chip(string text, int height = 26, int pad = 24)
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		Text = text;
		Font = Skin.F(9f);
		base.Height = height;
		base.Width = TextRenderer.MeasureText(text, Font).Width + pad;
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
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.Clear(base.Surface);
		Rectangle r = new Rectangle(0, 0, base.Width, base.Height);
		Color c = ((!_sel) ? (_hover ? Skin.Hover : Skin.ChipBg) : Skin.ActiveBg);
		Skin.FillRound(graphics, r, 5, c);
		Skin.StrokeRound(graphics, r, 5, _sel ? Skin.GoldDim : Skin.ChipLine);
		Skin.TextCenter(graphics, Text, Font, _sel ? Skin.GoldText : Skin.TextSub, r);
	}
}
