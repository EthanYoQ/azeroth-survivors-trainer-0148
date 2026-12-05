using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AzerothTrainer.Ui;

internal sealed class CenteredNumberTextBox : TextBox
{
	private struct Rect
	{
		public int Left;

		public int Top;

		public int Right;

		public int Bottom;
	}

	private static readonly Dictionary<Font, (int Top, int Height)> NumeralMetrics = new Dictionary<Font, (int, int)>();

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern nint SendMessage(nint hwnd, int msg, nint wParam, ref Rect rect);

	public CenteredNumberTextBox()
	{
		Multiline = true;
		AutoSize = false;
		base.WordWrap = false;
		base.AcceptsReturn = false;
		base.ScrollBars = ScrollBars.None;
	}

	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		CenterLine();
	}

	protected override void OnResize(EventArgs e)
	{
		base.OnResize(e);
		CenterLine();
	}

	protected override void OnFontChanged(EventArgs e)
	{
		base.OnFontChanged(e);
		CenterLine();
	}

	protected override void WndProc(ref Message m)
	{
		base.WndProc(ref m);
		int msg = m.Msg;
		if ((msg == 5 || msg == 12 || msg == 48) ? true : false)
		{
			CenterLine();
		}
	}

	private void CenterLine()
	{
		if (base.IsHandleCreated)
		{
			int height = TextRenderer.MeasureText("0", Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
			(int, int) tuple = NumeralInk(Font);
			int num = Math.Max(0, (base.ClientSize.Height - tuple.Item2) / 2 - tuple.Item1);
			Rect rect = new Rect
			{
				Left = 0,
				Top = num,
				Right = base.ClientSize.Width,
				Bottom = Math.Max(base.ClientSize.Height, num + height)
			};
			SendMessage(base.Handle, 179, 0, ref rect);
		}
	}

	private static (int Top, int Height) NumeralInk(Font font)
	{
		if (NumeralMetrics.TryGetValue(font, out (int, int) value))
		{
			return value;
		}
		Size size = TextRenderer.MeasureText("0123456789", font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
		using Bitmap bitmap = new Bitmap(size.Width + 4, size.Height + 4);
		using (Graphics graphics = Graphics.FromImage(bitmap))
		{
			graphics.Clear(Color.Black);
			TextRenderer.DrawText(graphics, "0123456789", font, Point.Empty, Color.White, Color.Black, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
		}
		int num = bitmap.Height;
		int num2 = -1;
		for (int i = 0; i < bitmap.Height; i++)
		{
			for (int j = 0; j < bitmap.Width; j++)
			{
				if (bitmap.GetPixel(j, i).G > 128)
				{
					num = Math.Min(num, i);
					num2 = Math.Max(num2, i);
				}
			}
		}
		value = ((num2 >= num) ? (num, num2 - num + 1) : (0, size.Height));
		NumeralMetrics[font] = value;
		return value;
	}
}
