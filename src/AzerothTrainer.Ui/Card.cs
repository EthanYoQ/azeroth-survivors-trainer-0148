using System.Drawing;
using System.Windows.Forms;

namespace AzerothTrainer.Ui;

internal class Card : BufferedPanel
{
	public int Radius = 8;

	public Color Fill = Skin.CardBg;

	public Color Border = Skin.CardLine;

	public Color? Accent;

	public bool HoverLine;

	private bool _hover;

	private readonly bool _trackHover;

	public Card(bool trackHover = false)
	{
		_trackHover = trackHover;
		BackColor = Color.Transparent;
		if (trackHover)
		{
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
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.Clear(Skin.SurfaceOf(this));
		Rectangle r = new Rectangle(0, 0, base.Width, base.Height);
		Skin.FillRound(graphics, r, Radius, (_hover && _trackHover) ? Skin.Hover : Fill);
		Skin.StrokeRound(graphics, r, Radius, (_hover && _trackHover) ? Skin.CardLineHi : Border);
		Color? accent = Accent;
		if (accent.HasValue)
		{
			Color valueOrDefault = accent.GetValueOrDefault();
			Skin.FillRound(graphics, new Rectangle(1, 8, 3, base.Height - 16), 2, valueOrDefault);
		}
		base.OnPaint(e);
	}
}
