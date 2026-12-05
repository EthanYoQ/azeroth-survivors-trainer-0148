using System;
using System.Drawing;
using System.Windows.Forms;

namespace AzerothTrainer.Ui;

internal sealed class NumStepButton : Ctl
{
	private readonly bool _add;

	private bool _hover;

	private bool _pressed;

	public NumStepButton(bool add)
	{
		_add = add;
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, value: true);
		BackColor = Color.Transparent;
		Cursor = Cursors.Hand;
		base.TabStop = true;
		base.AccessibleRole = AccessibleRole.PushButton;
		base.AccessibleName = (add ? "增加数值" : "减少数值");
	}

	protected override void OnMouseEnter(EventArgs e)
	{
		base.OnMouseEnter(e);
		_hover = true;
		Invalidate();
	}

	protected override void OnMouseLeave(EventArgs e)
	{
		base.OnMouseLeave(e);
		_hover = (_pressed = false);
		Invalidate();
	}

	protected override void OnMouseDown(MouseEventArgs e)
	{
		base.OnMouseDown(e);
		_pressed = e.Button == MouseButtons.Left;
		Invalidate();
	}

	protected override void OnMouseUp(MouseEventArgs e)
	{
		base.OnMouseUp(e);
		_pressed = false;
		Invalidate();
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

	protected override void OnEnabledChanged(EventArgs e)
	{
		base.OnEnabledChanged(e);
		Invalidate();
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		bool flag = base.Enabled;
		if (flag)
		{
			Keys keyCode = e.KeyCode;
			bool flag2 = ((keyCode == Keys.Return || keyCode == Keys.Space) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			OnClick(EventArgs.Empty);
			flag = (e.SuppressKeyPress = true);
			e.Handled = flag;
		}
		base.OnKeyDown(e);
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		Skin.FillRound(graphics, base.ClientRectangle, 4, (!base.Enabled) ? Skin.CardBg2 : (_pressed ? Skin.Pressed : (_hover ? Skin.Hover : Skin.BtnBg)));
		Skin.StrokeRound(graphics, base.ClientRectangle, 4, Focused ? Skin.GoldDim : Skin.BtnLine);
		using Pen pen = new Pen(base.Enabled ? Skin.GoldText : Skin.ArrowDim, 1.3f);
		float num = (float)(base.Width - 1) / 2f;
		float num2 = (float)(base.Height - 1) / 2f;
		graphics.DrawLine(pen, num - 3.5f, num2, num + 3.5f, num2);
		if (_add)
		{
			graphics.DrawLine(pen, num, num2 - 3.5f, num, num2 + 3.5f);
		}
	}
}
