using System;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace AzerothTrainer.Ui;

internal class NumBox : Ctl
{
	private readonly TextBox _tb;

	private bool _hover;

	private readonly NumStepButton _decrease;

	private readonly NumStepButton _increase;

	public double Step = 1.0;

	public int Decimals = 2;

	private const int ButtonWidth = 20;

	private const int ButtonGap = 4;

	private const int TextPadding = 4;

	private string _suffix = "";

	public double Minimum;

	public double Maximum = 1000000000000000.0;

	private double _committed;

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public string Suffix
	{
		get
		{
			return _suffix;
		}
		set
		{
			_suffix = value ?? "";
			PerformLayout();
			Invalidate();
		}
	}

	private int SuffixWidth
	{
		get
		{
			if (!string.IsNullOrEmpty(Suffix))
			{
				return TextRenderer.MeasureText(Suffix, Skin.F(9f), Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width + 2;
			}
			return 0;
		}
	}

	private Rectangle FieldBounds => new Rectangle(24, 0, Math.Max(1, base.Width - 48), base.Height);

	public bool Editing => _tb.Focused;

	public TextBox Inner => _tb;

	public bool HasPendingEdit => _tb.Text != Format(_committed);

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public double Value
	{
		get
		{
			if (!TryValue(out var value))
			{
				return _committed;
			}
			return value;
		}
		set
		{
			if (double.IsFinite(value))
			{
				_committed = Math.Clamp(value, Minimum, Maximum);
				_tb.Text = Format(_committed);
				UpdateStepButtons();
			}
		}
	}

	public event EventHandler? ValueChanged;

	private string Format(double value)
	{
		return value.ToString((Decimals > 0) ? ("0." + new string('#', Decimals)) : "0", CultureInfo.InvariantCulture);
	}

	private bool TryValue(out double value)
	{
		if (double.TryParse(_tb.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value) && value >= Minimum)
		{
			return value <= Maximum;
		}
		return false;
	}

	public void Commit()
	{
		if (!TryValue(out var value))
		{
			_tb.Text = Format(_committed);
			return;
		}
		value = Math.Round(value, Math.Clamp(Decimals, 0, 12));
		bool num = value != _committed;
		Value = value;
		if (num)
		{
			this.ValueChanged?.Invoke(this, EventArgs.Empty);
		}
	}

	public NumBox(string value = "0")
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		base.Size = new Size(124, 30);
		BackColor = Color.Transparent;
		_tb = new CenteredNumberTextBox
		{
			Text = value,
			BorderStyle = BorderStyle.None,
			BackColor = Skin.Inset,
			ForeColor = Skin.Text,
			Font = Skin.F(9.5f),
			TextAlign = HorizontalAlignment.Center,
			TabIndex = 0
		};
		_tb.GotFocus += delegate
		{
			Invalidate();
		};
		_tb.LostFocus += delegate
		{
			Normalize();
			Invalidate();
		};
		_tb.KeyDown += delegate(object? _, KeyEventArgs e)
		{
			if (e.KeyCode == Keys.Return)
			{
				Normalize();
				base.Parent?.Focus();
				e.SuppressKeyPress = true;
			}
			else if (e.KeyCode == Keys.Up)
			{
				Bump(1);
				e.SuppressKeyPress = true;
			}
			else if (e.KeyCode == Keys.Down)
			{
				Bump(-1);
				e.SuppressKeyPress = true;
			}
		};
		_tb.MouseWheel += delegate(object? _, MouseEventArgs e)
		{
			Bump((e.Delta > 0) ? 1 : (-1));
		};
		_tb.TextChanged += delegate
		{
			UpdateStepButtons();
		};
		_decrease = new NumStepButton(add: false)
		{
			TabIndex = 1
		};
		_increase = new NumStepButton(add: true)
		{
			TabIndex = 2
		};
		_decrease.Click += delegate
		{
			Bump(-1);
		};
		_increase.Click += delegate
		{
			Bump(1);
		};
		base.Controls.Add(_tb);
		base.Controls.Add(_decrease);
		base.Controls.Add(_increase);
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
		base.MouseDown += delegate(object? _, MouseEventArgs e)
		{
			if (e.Button == MouseButtons.Left && FieldBounds.Contains(e.Location))
			{
				_tb.Focus();
			}
		};
		base.MouseWheel += delegate(object? _, MouseEventArgs e)
		{
			Bump((e.Delta > 0) ? 1 : (-1));
		};
		PerformLayout();
		UpdateStepButtons();
	}

	private void Normalize()
	{
		Commit();
	}

	private void UpdateStepButtons()
	{
		if (_tb != null && _decrease != null && _increase != null)
		{
			_decrease.Enabled = base.Enabled && Value > Minimum;
			_increase.Enabled = base.Enabled && Value < Maximum;
		}
	}

	protected override void OnEnabledChanged(EventArgs e)
	{
		base.OnEnabledChanged(e);
		UpdateStepButtons();
		Invalidate();
	}

	private void Bump(int dir)
	{
		double num = Math.Clamp(Math.Round(Value + (double)dir * Step, Math.Clamp(Decimals, 0, 12)), Minimum, Maximum);
		bool num2 = num != _committed;
		Value = num;
		Invalidate();
		if (num2)
		{
			this.ValueChanged?.Invoke(this, EventArgs.Empty);
		}
	}

	protected override void OnLayout(LayoutEventArgs e)
	{
		base.OnLayout(e);
		if (_tb != null && _decrease != null && _increase != null)
		{
			Rectangle fieldBounds = FieldBounds;
			int num = 4 + SuffixWidth;
			_tb.SetBounds(fieldBounds.Left + num, 2, Math.Max(10, fieldBounds.Width - num * 2), Math.Max(1, base.Height - 4));
			_decrease.SetBounds(0, 2, 20, Math.Max(1, base.Height - 4));
			_increase.SetBounds(base.Width - 20, 2, 20, Math.Max(1, base.Height - 4));
		}
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		Rectangle fieldBounds = FieldBounds;
		Skin.FillRound(graphics, fieldBounds, 5, Skin.Inset);
		Skin.StrokeRound(graphics, fieldBounds, 5, Editing ? Skin.GoldDim : (_hover ? Skin.CardLineHi : Skin.InsetLine));
		if (!string.IsNullOrEmpty(Suffix))
		{
			Skin.TextCenter(r: new Rectangle(fieldBounds.Right - 4 - SuffixWidth, 0, SuffixWidth, base.Height), g: graphics, s: Suffix, f: Skin.F(9f), c: base.Enabled ? Skin.TextSub : Skin.TextMute);
		}
	}
}
