using System.Windows.Forms;

namespace AzerothTrainer.Ui;

internal class BufferedPanel : Panel
{
	public BufferedPanel()
	{
		DoubleBuffered = true;
		base.ResizeRedraw = true;
	}
}
