using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace AzerothTrainer.Ui;

internal class AchRow : Ctl
{
	public readonly string Id;

	private readonly string _cat;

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
			}
		}
	}

	public event EventHandler? Toggled;

	public AchRow(string id, string name, string cat, bool on)
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		Id = id;
		Text = name;
		_cat = cat;
		_on = on;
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
		base.Click += delegate
		{
			On = !On;
			this.Toggled?.Invoke(this, EventArgs.Empty);
		};
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.Clear(base.Surface);
		if (_hover)
		{
			Skin.FillRound(graphics, new Rectangle(0, 0, base.Width, base.Height), 4, Skin.RowHover);
		}
		Rectangle r = new Rectangle(6, (base.Height - 14) / 2, 14, 14);
		Skin.FillRound(graphics, r, 3, _on ? Skin.BoxOn : Skin.Inset);
		Skin.StrokeRound(graphics, r, 3, _on ? Skin.OkLine : Skin.BoxOffLine);
		if (_on)
		{
			using Pen pen = new Pen(Skin.Ok, 1.8f);
			graphics.DrawLines(pen, new Point(r.X + 3, r.Y + 7), new Point(r.X + 6, r.Y + 10), new Point(r.X + 11, r.Y + 4));
		}
		Skin.TextLeft(graphics, Text, Skin.F(9f), _on ? Skin.Text : Skin.TextSub, 28, 0, base.Width - 92, base.Height);
		Skin.TextRight(graphics, _cat, Skin.F(9f), Skin.TextMute, base.Width - 62, 0, 56, base.Height);
	}
}
