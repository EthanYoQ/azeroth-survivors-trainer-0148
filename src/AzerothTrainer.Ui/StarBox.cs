using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace AzerothTrainer.Ui;

internal class StarBox : Ctl
{
	private bool _on;

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public bool On
	{
		get
		{
			return _on;
		}
		set
		{
			if (_on != value)
			{
				_on = value;
				Invalidate();
			}
		}
	}

	public StarBox()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		BackColor = Color.Transparent;
		Cursor = Cursors.Hand;
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.Clear(base.Surface);
		Rectangle r = new Rectangle(0, 0, base.Width - 1, base.Height - 1);
		Skin.FillRound(graphics, r, 4, _on ? Skin.StarOnBg : Skin.StarOffBg);
		Skin.StrokeRound(graphics, r, 4, _on ? Skin.GoldDim : Skin.StarOffLine);
		Skin.Star(graphics, new Rectangle(3, 3, base.Width - 7, base.Height - 7), _on ? Skin.Gold : Skin.StarOff, _on);
	}
}
