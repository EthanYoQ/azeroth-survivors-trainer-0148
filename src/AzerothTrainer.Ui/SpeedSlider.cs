using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AzerothTrainer.Ui;

internal sealed class SpeedSlider : Ctl
{
	private double _rate = 1.0;

	private bool _drag;

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public double Rate
	{
		get
		{
			return _rate;
		}
		set
		{
			_rate = Math.Clamp(value, 0.25, 5.0);
			Invalidate();
		}
	}

	public event Action? Changed;

	public SpeedSlider()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.Selectable | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		Cursor = Cursors.Hand;
		base.TabStop = true;
		base.AccessibleName = "倍率滑块";
		base.MouseDown += delegate(object? _, MouseEventArgs e)
		{
			Focus();
			base.Capture = (_drag = true);
			MoveRate(e.X);
		};
		base.MouseMove += delegate(object? _, MouseEventArgs e)
		{
			if (_drag)
			{
				MoveRate(e.X);
			}
		};
		base.MouseUp += delegate
		{
			_drag = false;
			base.Capture = false;
		};
		base.MouseCaptureChanged += delegate
		{
			if (!base.Capture)
			{
				_drag = false;
			}
		};
		base.KeyDown += delegate(object? _, KeyEventArgs e)
		{
			Keys keyCode = e.KeyCode;
			if ((keyCode == Keys.Left || keyCode == Keys.Right) ? true : false)
			{
				Rate = Math.Round(Math.Clamp(Rate + ((e.KeyCode == Keys.Left) ? (-0.25) : 0.25), 0.25, 5.0), 2);
				this.Changed?.Invoke();
				e.Handled = true;
			}
		};
	}

	private int X(double rate)
	{
		return 12 + (int)((Math.Log(rate) - Math.Log(0.25)) / Math.Log(20.0) * (double)Math.Max(1, base.Width - 24));
	}

	private void MoveRate(int x)
	{
		Rate = Math.Round(0.25 * Math.Pow(20.0, Math.Clamp(((double)x - 12.0) / (double)Math.Max(1, base.Width - 24), 0.0, 1.0)), 2);
		this.Changed?.Invoke();
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		using Pen pen = new Pen(Skin.Line, 4f);
		using Pen pen2 = new Pen(Skin.Gold, 4f);
		using SolidBrush brush = new SolidBrush(Skin.Gold);
		graphics.DrawLine(pen, 12, 12, base.Width - 12, 12);
		graphics.DrawLine(pen2, 12, 12, X(Rate), 12);
		graphics.FillEllipse(brush, X(Rate) - 7, 5, 14, 14);
		double[] array = new double[5] { 0.25, 0.5, 1.0, 2.0, 5.0 };
		foreach (double num in array)
		{
			Skin.TextCenter(graphics, $"{num:0.##}×", Skin.F(9f), Skin.TextSub, new Rectangle(Math.Clamp(X(num) - 22, 0, Math.Max(0, base.Width - 44)), 24, 44, 20));
		}
	}
}
