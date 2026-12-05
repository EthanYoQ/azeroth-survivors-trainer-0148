using System.Drawing;
using System.Windows.Forms;

namespace AzerothTrainer.Ui;

internal class FieldRow : Ctl
{
	public string Label = "";

	public string Value = "";

	public Color ValueColor = Skin.Text;

	public FieldRow()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		BackColor = Color.Transparent;
		base.Height = 26;
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.Clear(base.Surface);
		Skin.TextLeft(graphics, Label, Skin.F(9f), Skin.TextSub, 0, 0, base.Width / 2, base.Height);
		Skin.TextRight(graphics, Value, Skin.F(9f), ValueColor, base.Width / 2, 0, base.Width - base.Width / 2, base.Height);
	}
}
