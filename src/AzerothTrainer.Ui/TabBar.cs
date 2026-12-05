using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace AzerothTrainer.Ui;

internal class TabBar : Ctl
{
	private readonly string[] _items;

	private int _sel;

	private int _hover = -1;

	private readonly Rectangle[] _rects;

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public int SelectedIndex
	{
		get
		{
			return _sel;
		}
		set
		{
			if (_sel != value)
			{
				_sel = value;
				Invalidate();
				this.SelectedChanged?.Invoke(this, EventArgs.Empty);
			}
		}
	}

	public event EventHandler? SelectedChanged;

	public TabBar(string[] items)
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		_items = items;
		_rects = new Rectangle[items.Length];
		Font = Skin.F(10f, bold: true);
		BackColor = Skin.NavBg;
		Cursor = Cursors.Hand;
		base.MouseMove += delegate(object? _, MouseEventArgs e)
		{
			int num = Hit(e.X);
			if (num != _hover)
			{
				_hover = num;
				Invalidate();
			}
		};
		base.MouseLeave += delegate
		{
			_hover = -1;
			Invalidate();
		};
		base.MouseDown += delegate(object? _, MouseEventArgs e)
		{
			int num = Hit(e.X);
			if (num >= 0)
			{
				SelectedIndex = num;
			}
		};
	}

	private int Hit(int x)
	{
		for (int i = 0; i < _rects.Length; i++)
		{
			if (_rects[i].Contains(x, 1))
			{
				return i;
			}
		}
		return -1;
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.Clear(Skin.NavBg);
		int num = 14;
		for (int i = 0; i < _items.Length; i++)
		{
			int num2 = TextRenderer.MeasureText(_items[i], Font).Width + 34;
			if (_items.Length >= 4)
			{
				num2 = Math.Min(num2, Math.Max(56, (base.Width - 28 - 4 * (_items.Length - 1)) / _items.Length));
			}
			_rects[i] = new Rectangle(num, 0, num2, base.Height);
			Rectangle r = new Rectangle(num, 6, num2, base.Height - 10);
			if (i == _sel)
			{
				Skin.FillRound(graphics, r, 6, Skin.ActiveBg);
				Skin.FillRound(graphics, new Rectangle(num + 10, base.Height - 3, num2 - 20, 2), 1, Skin.Gold);
			}
			else if (i == _hover)
			{
				Skin.FillRound(graphics, r, 6, Skin.RowHover);
			}
			Skin.TextCenter(graphics, _items[i], Font, (i == _sel) ? Skin.GoldText : Skin.TextSub, r);
			num += num2 + 4;
		}
		using Pen pen = new Pen(Skin.LineSoft);
		graphics.DrawLine(pen, 0, base.Height - 1, base.Width, base.Height - 1);
	}
}
