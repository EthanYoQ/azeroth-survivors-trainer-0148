using System.Drawing;
using System.Windows.Forms;

namespace AzerothTrainer.Ui;

internal class CaptionBtn : Ctl
{
	private bool _hover;

	public bool IsClose;

	public CaptionBtn(bool close)
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		IsClose = close;
		base.Size = new Size(40, 28);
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
		graphics.Clear(Skin.TitleBg);
		if (_hover)
		{
			Skin.FillRound(graphics, new Rectangle(0, 0, base.Width, base.Height), 4, IsClose ? Color.FromArgb(138, 42, 36) : Color.FromArgb(58, 45, 30));
		}
		using Pen pen = new Pen(_hover ? Skin.Text : Skin.TextSub, 1.4f);
		if (IsClose)
		{
			graphics.DrawLine(pen, (float)base.Width / 2f - 4f, (float)base.Height / 2f - 4f, (float)base.Width / 2f + 4f, (float)base.Height / 2f + 4f);
			graphics.DrawLine(pen, (float)base.Width / 2f + 4f, (float)base.Height / 2f - 4f, (float)base.Width / 2f - 4f, (float)base.Height / 2f + 4f);
		}
		else
		{
			graphics.DrawLine(pen, (float)base.Width / 2f - 5f, (float)base.Height / 2f + 1f, (float)base.Width / 2f + 5f, (float)base.Height / 2f + 1f);
		}
	}
}
