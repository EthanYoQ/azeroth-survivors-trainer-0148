using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AzerothTrainer.Ui;

internal class ScrollBox : BufferedPanel
{
	[DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
	private static extern int SetWindowTheme(nint h, string? a, string? b);

	protected override Point ScrollToControl(Control activeControl)
	{
		return DisplayRectangle.Location;
	}

	public ScrollBox()
	{
		AutoScroll = true;
		BackColor = Skin.AppBg;
		base.HandleCreated += delegate
		{
			SetWindowTheme(base.Handle, "DarkMode_Explorer", null);
		};
	}
}
