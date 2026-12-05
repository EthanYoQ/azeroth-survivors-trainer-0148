using System.Drawing;
using System.Windows.Forms;

namespace AzerothTrainer.Ui;

internal class Ctl : Control
{
	protected Color Surface => Skin.SurfaceOf(this);

	public Ctl()
	{
		SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer, value: true);
	}
}
