using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace AzerothTrainer.Ui;

internal class SideRail : Ctl
{
	private readonly string[] _items;

	private int _sel;

	private int _hover = -1;

	public int ItemHeight = 40;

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

	public SideRail(string[] items)
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		_items = items;
		BackColor = Skin.SideBg;
		Cursor = Cursors.Hand;
		base.MouseMove += delegate(object? _, MouseEventArgs e)
		{
			int num = e.Y / ItemHeight;
			if (num >= _items.Length)
			{
				num = -1;
			}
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
			int num = e.Y / ItemHeight;
			if (num >= 0 && num < _items.Length)
			{
				SelectedIndex = num;
			}
		};
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.Clear(Skin.SideBg);
		using Pen pen = new Pen(Skin.LineSoft);
		graphics.DrawLine(pen, base.Width - 1, 0, base.Width - 1, base.Height);
		for (int i = 0; i < _items.Length; i++)
		{
			Rectangle r = new Rectangle(6, i * ItemHeight + 2, base.Width - 13, ItemHeight - 4);
			bool flag = i == _sel;
			if (flag)
			{
				Skin.FillRound(graphics, r, 6, Skin.ActiveBg);
				Skin.FillRound(graphics, new Rectangle(6, r.Y + 6, 3, r.Height - 12), 2, Skin.Gold);
			}
			else if (i == _hover)
			{
				Skin.FillRound(graphics, r, 6, Skin.RowHover);
			}
			Skin.TextLeft(graphics, _items[i], Skin.F(9.5f, flag), flag ? Skin.GoldText : Skin.TextSub, 18, r.Y, r.Width - 24, r.Height);
		}
	}
}
