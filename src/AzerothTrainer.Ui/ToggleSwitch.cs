using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AzerothTrainer.Ui;

internal class ToggleSwitch : Ctl
{
	public const int W = 48;

	public const int H = 28;

	private bool _on;

	private bool _hover;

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
				this.Toggled?.Invoke(this, EventArgs.Empty);
			}
		}
	}

	private RectangleF TrackBounds
	{
		get
		{
			float num = Math.Min((float)base.Width / 48f, (float)base.Height / 28f);
			float num2 = 44f * num;
			float num3 = 22f * num;
			return new RectangleF(((float)base.Width - num2) / 2f, ((float)base.Height - num3) / 2f, num2, num3);
		}
	}

	public event EventHandler? Toggled;

	public ToggleSwitch()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		base.Size = new Size(48, 28);
		base.TabStop = true;
		Cursor = Cursors.Hand;
		BackColor = Color.Transparent;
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

	protected override void OnClick(EventArgs e)
	{
		On = !On;
		base.OnClick(e);
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		Keys keyCode = e.KeyCode;
		if ((keyCode == Keys.Return || keyCode == Keys.Space) ? true : false)
		{
			On = !On;
			bool handled = (e.SuppressKeyPress = true);
			e.Handled = handled;
		}
		base.OnKeyDown(e);
	}

	protected override void OnGotFocus(EventArgs e)
	{
		base.OnGotFocus(e);
		Invalidate();
	}

	protected override void OnLostFocus(EventArgs e)
	{
		base.OnLostFocus(e);
		Invalidate();
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		RectangleF trackBounds = TrackBounds;
		if (trackBounds.Height <= 0f)
		{
			return;
		}
		using GraphicsPath graphicsPath = new GraphicsPath();
		graphicsPath.AddArc(trackBounds.X, trackBounds.Y, trackBounds.Height, trackBounds.Height, 90f, 180f);
		graphicsPath.AddArc(trackBounds.Right - trackBounds.Height, trackBounds.Y, trackBounds.Height, trackBounds.Height, 270f, 180f);
		graphicsPath.CloseFigure();
		using SolidBrush brush = new SolidBrush((_on && base.Enabled) ? Skin.OkBg : Skin.TrackOff);
		using Pen pen = new Pen(Focused ? Skin.GoldText : (_hover ? Skin.CardLineHi : ((_on && base.Enabled) ? Skin.OkLine : Skin.TrackOffLine)));
		graphics.FillPath(brush, graphicsPath);
		graphics.DrawPath(pen, graphicsPath);
		float num = trackBounds.Height * 3f / 22f;
		float num2 = trackBounds.Height - num * 2f;
		float x = (_on ? (trackBounds.Right - num - num2) : (trackBounds.Left + num));
		using SolidBrush brush2 = new SolidBrush((_on && base.Enabled) ? Skin.Ok : Skin.TrackOffKnob);
		graphics.FillEllipse(brush2, x, trackBounds.Top + num, num2, num2);
	}
}
