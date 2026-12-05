using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace AzerothTrainer.Ui;

internal class BottomBar : BufferedPanel
{
	private readonly Label _left;

	private readonly List<Control> _btns = new List<Control>();

	public BottomBar()
	{
		BackColor = Skin.BarBg;
		_left = new Label
		{
			AutoSize = false,
			ForeColor = Skin.TextSub,
			Font = Skin.F(9f),
			BackColor = Color.Transparent,
			TextAlign = ContentAlignment.MiddleLeft,
			Location = new Point(16, 0),
			Height = 54
		};
		base.Controls.Add(_left);
		base.Paint += delegate(object? _, PaintEventArgs e)
		{
			using Pen pen = new Pen(Skin.Line);
			e.Graphics.DrawLine(pen, 0, 0, base.Width, 0);
		};
	}

	protected override void OnResize(EventArgs e)
	{
		base.OnResize(e);
		_left.Width = Math.Max(60, base.Width - 20 - _btns.Sum((Control b) => b.Width + 10) - 20);
		LayoutButtons();
	}

	public void SetLeft(string text, Color color)
	{
		_left.Text = text;
		_left.ForeColor = color;
	}

	public void Configure(string left, Color color, params (string Text, BtnKind Kind, Action? Act)[] buttons)
	{
		foreach (Control btn in _btns)
		{
			btn.Dispose();
		}
		_btns.Clear();
		for (int i = 0; i < buttons.Length; i++)
		{
			(string Text, BtnKind Kind, Action? Act) tuple = buttons[i];
			string item = tuple.Text;
			BtnKind item2 = tuple.Kind;
			Action item3 = tuple.Act;
			FlatBtn flatBtn = new FlatBtn(item, item2, 9.5f, Math.Max(88, TextRenderer.MeasureText(item, Skin.F(9.5f, bold: true)).Width + 34), 32);
			Action a = item3;
			flatBtn.Click += delegate
			{
				a?.Invoke();
			};
			_btns.Add(flatBtn);
			base.Controls.Add(flatBtn);
		}
		SetLeft(left, color);
		_left.Width = Math.Max(60, base.Width - 20 - _btns.Sum((Control x) => x.Width + 10) - 20);
		LayoutButtons();
	}

	private void LayoutButtons()
	{
		int num = base.Width - 14;
		for (int num2 = _btns.Count - 1; num2 >= 0; num2--)
		{
			num -= _btns[num2].Width;
			_btns[num2].Location = new Point(num, (base.Height - _btns[num2].Height) / 2);
			num -= 10;
		}
	}
}
