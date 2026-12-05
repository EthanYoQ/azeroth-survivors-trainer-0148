using System.Drawing;
using System.Windows.Forms;

namespace AzerothTrainer.Ui;

internal class Pips : Ctl
{
	public bool Filled;

	public Pips()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		BackColor = Color.Transparent;
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		e.Graphics.Clear(base.Surface);
		Skin.Dot(e.Graphics, base.Width / 2, base.Height / 2, 7, Filled ? Skin.Gold : Skin.PipOff);
	}
}
