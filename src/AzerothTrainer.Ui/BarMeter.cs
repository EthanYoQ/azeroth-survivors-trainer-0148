using System;
using System.Drawing;
using System.Windows.Forms;

namespace AzerothTrainer.Ui;

internal class BarMeter : Ctl
{
	public float Value;

	public BarMeter()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		BackColor = Color.Transparent;
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.Clear(base.Surface);
		Skin.FillRound(graphics, new Rectangle(0, 0, base.Width, base.Height), base.Height / 2, Skin.HotkeyBg);
		int num = (int)((float)base.Width * Math.Clamp(Value, 0f, 1f));
		if (num > 2)
		{
			Skin.FillRound(graphics, new Rectangle(0, 0, num, base.Height), base.Height / 2, (Value >= 0.99f) ? Skin.Gold : Color.FromArgb(110, 139, 74));
		}
	}
}
