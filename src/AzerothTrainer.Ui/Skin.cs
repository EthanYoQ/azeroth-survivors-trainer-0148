using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AzerothTrainer.Ui;

internal static class Skin
{
	public static readonly Color AppBg = C(15, 12, 8);

	public static readonly Color TitleBg = C(28, 23, 15);

	public static readonly Color NavBg = C(25, 19, 9);

	public static readonly Color SideBg = C(27, 21, 14);

	public static readonly Color BarBg = C(28, 22, 15);

	public static readonly Color Line = C(74, 56, 34);

	public static readonly Color LineSoft = C(51, 40, 24);

	public static readonly Color OuterLine = C(58, 45, 29);

	public static readonly Color CardBg = C(38, 30, 20);

	public static readonly Color CardBg2 = C(30, 24, 16);

	public static readonly Color CardLine = C(74, 57, 37);

	public static readonly Color CardLineSoft = C(67, 51, 31);

	public static readonly Color CardLineHi = C(110, 85, 51);

	public static readonly Color CardOn = C(45, 42, 24);

	public static readonly Color CardOnLine = C(108, 114, 60);

	public static readonly Color OnBar = C(156, 191, 102);

	public static readonly Color Inset = C(10, 8, 6);

	public static readonly Color InsetLine = C(78, 60, 36);

	public static readonly Color HotkeyBg = C(17, 13, 9);

	public static readonly Color ArrowDim = C(150, 136, 111);

	public static readonly Color Hover = C(58, 46, 28);

	public static readonly Color Pressed = C(66, 53, 31);

	public static readonly Color ActiveBg = C(51, 40, 22);

	public static readonly Color RowHover = C(39, 31, 20);

	public static readonly Color BtnBg = C(43, 34, 23);

	public static readonly Color BtnLine = C(77, 60, 38);

	public static readonly Color Text = C(241, 233, 218);

	public static readonly Color TextSub = C(198, 186, 164);

	public static readonly Color TextMute = C(179, 167, 142);

	public static readonly Color Gold = C(217, 180, 64);

	public static readonly Color GoldText = C(245, 222, 156);

	public static readonly Color GoldDim = C(154, 123, 69);

	public static readonly Color Hotkey = C(240, 192, 96);

	public static readonly Color Cta = C(107, 36, 30);

	public static readonly Color CtaLine = C(200, 160, 74);

	public static readonly Color Ok = C(147, 226, 130);

	public static readonly Color OkBg = C(34, 48, 28);

	public static readonly Color OkLine = C(83, 122, 65);

	public static readonly Color Warn = C(232, 196, 100);

	public static readonly Color WarnBg = C(51, 42, 22);

	public static readonly Color WarnLine = C(110, 90, 42);

	public static readonly Color Err = C(228, 128, 120);

	public static readonly Color ErrBg = C(51, 30, 27);

	public static readonly Color ErrLine = C(116, 59, 53);

	public static readonly Color TrackOff = C(42, 34, 24);

	public static readonly Color TrackOffLine = C(85, 70, 49);

	public static readonly Color TrackOffKnob = C(131, 118, 96);

	public static readonly Color ChipBg = C(42, 34, 23);

	public static readonly Color ChipLine = C(69, 55, 34);

	public static readonly Color ChipOnBg = C(56, 46, 24);

	public static readonly Color StarOffBg = C(24, 19, 13);

	public static readonly Color StarOffLine = C(64, 51, 36);

	public static readonly Color StarOff = C(85, 70, 47);

	public static readonly Color StarOnBg = C(64, 51, 22);

	public static readonly Color PipOff = C(78, 64, 43);

	public static readonly Color BoxOn = C(44, 58, 34);

	public static readonly Color BoxOffLine = C(80, 66, 45);

	public static readonly Color[] Quality = new Color[7]
	{
		C(189, 182, 166),
		C(95, 208, 106),
		C(90, 169, 240),
		C(182, 121, 240),
		C(240, 128, 80),
		C(240, 169, 58),
		C(125, 210, 210)
	};

	public static readonly string[] QualityName = new string[7] { "普通", "优秀", "精良", "史诗", "PvP", "传说", "T0.5" };

	private static readonly Dictionary<(float, bool), Font> FontCache = new Dictionary<(float, bool), Font>();

	public static string DefaultFamily { get; set; } = "Microsoft YaHei UI";

	private static Color C(int r, int g, int b)
	{
		return Color.FromArgb(r, g, b);
	}

	public static Font F(float size, bool bold = false)
	{
		(float, bool) key = (size, bold);
		if (FontCache.TryGetValue(key, out Font value))
		{
			return value;
		}
		value = new Font(DefaultFamily, size * 96f / 72f, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
		FontCache[key] = value;
		return value;
	}

	public static Color SurfaceOf(Control c)
	{
		for (Control parent = c.Parent; parent != null; parent = parent.Parent)
		{
			if (parent.BackColor.A != 0)
			{
				return parent.BackColor;
			}
		}
		return AppBg;
	}

	public static GraphicsPath Round(Rectangle r, int rad)
	{
		GraphicsPath graphicsPath = new GraphicsPath();
		if (r.Width <= 0 || r.Height <= 0)
		{
			return graphicsPath;
		}
		int num = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
		if (num <= 2)
		{
			graphicsPath.AddRectangle(r);
			return graphicsPath;
		}
		graphicsPath.AddArc(r.X, r.Y, num, num, 180f, 90f);
		graphicsPath.AddArc(r.Right - num - 1, r.Y, num, num, 270f, 90f);
		graphicsPath.AddArc(r.Right - num - 1, r.Bottom - num - 1, num, num, 0f, 90f);
		graphicsPath.AddArc(r.X, r.Bottom - num - 1, num, num, 90f, 90f);
		graphicsPath.CloseFigure();
		return graphicsPath;
	}

	public static void FillRound(Graphics g, Rectangle r, int rad, Color c)
	{
		if (r.Width <= 0 || r.Height <= 0)
		{
			return;
		}
		SmoothingMode smoothingMode = g.SmoothingMode;
		g.SmoothingMode = SmoothingMode.AntiAlias;
		using GraphicsPath path = Round(r, rad);
		using SolidBrush brush = new SolidBrush(c);
		g.FillPath(brush, path);
		g.SmoothingMode = smoothingMode;
	}

	public static void StrokeRound(Graphics g, Rectangle r, int rad, Color c, float w = 1f)
	{
		if (r.Width <= 1 || r.Height <= 1)
		{
			return;
		}
		SmoothingMode smoothingMode = g.SmoothingMode;
		g.SmoothingMode = SmoothingMode.AntiAlias;
		using GraphicsPath path = Round(new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), rad);
		using Pen pen = new Pen(c, w);
		g.DrawPath(pen, path);
		g.SmoothingMode = smoothingMode;
	}

	public static void DrawText(Graphics g, string s, Font f, Color c, Rectangle r, TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding)
	{
		if (!string.IsNullOrEmpty(s))
		{
			TextFormatFlags textFormatFlags = flags | TextFormatFlags.NoPrefix;
			if ((textFormatFlags & TextFormatFlags.EndEllipsis) != TextFormatFlags.Default)
			{
				textFormatFlags |= TextFormatFlags.SingleLine;
			}
			TextRenderer.DrawText(g, s, f, r, c, textFormatFlags);
		}
	}

	public static void TextLeft(Graphics g, string s, Font f, Color c, int x, int y, int w, int h)
	{
		DrawText(g, s, f, c, new Rectangle(x, y, w, h), TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
	}

	public static void TextRight(Graphics g, string s, Font f, Color c, int x, int y, int w, int h)
	{
		DrawText(g, s, f, c, new Rectangle(x, y, w, h), TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
	}

	public static void TextCenter(Graphics g, string s, Font f, Color c, Rectangle r)
	{
		DrawText(g, s, f, c, r, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
	}

	public static void GoldRule(Graphics g, Rectangle r)
	{
		using LinearGradientBrush linearGradientBrush = new LinearGradientBrush(new Rectangle(r.X, r.Y, Math.Max(r.Width, 2), Math.Max(r.Height, 1)), Color.FromArgb(0, GoldDim), GoldDim, LinearGradientMode.Horizontal);
		ColorBlend colorBlend = new ColorBlend(3);
		colorBlend.Colors = new Color[3]
		{
			Color.FromArgb(40, GoldDim),
			GoldDim,
			Color.FromArgb(40, GoldDim)
		};
		colorBlend.Positions = new float[3] { 0f, 0.5f, 1f };
		ColorBlend interpolationColors = colorBlend;
		linearGradientBrush.InterpolationColors = interpolationColors;
		g.FillRectangle(linearGradientBrush, r);
	}

	public static void DrawBadge(Graphics g, Image img, Rectangle r, int rad = 4, Color? border = null)
	{
		InterpolationMode interpolationMode = g.InterpolationMode;
		g.InterpolationMode = InterpolationMode.HighQualityBicubic;
		g.PixelOffsetMode = PixelOffsetMode.HighQuality;
		GraphicsState gstate = g.Save();
		using (GraphicsPath path = Round(r, rad))
		{
			g.SetClip(path, CombineMode.Replace);
			g.DrawImage(img, r);
		}
		g.Restore(gstate);
		g.InterpolationMode = interpolationMode;
		using Pen pen = new Pen(border ?? CardLineHi, 1f);
		using GraphicsPath path2 = Round(new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), rad);
		g.DrawPath(pen, path2);
	}

	public static void Dot(Graphics g, int cx, int cy, int d, Color c)
	{
		SmoothingMode smoothingMode = g.SmoothingMode;
		g.SmoothingMode = SmoothingMode.AntiAlias;
		using SolidBrush brush = new SolidBrush(c);
		g.FillEllipse(brush, (float)cx - (float)d / 2f, (float)cy - (float)d / 2f, d, d);
		g.SmoothingMode = smoothingMode;
	}

	public static void Star(Graphics g, Rectangle r, Color c, bool filled)
	{
		if (r.Width < 6 || r.Height < 6)
		{
			return;
		}
		SmoothingMode smoothingMode = g.SmoothingMode;
		g.SmoothingMode = SmoothingMode.AntiAlias;
		float num = (float)r.X + (float)r.Width / 2f;
		float num2 = (float)r.Y + (float)r.Height / 2f;
		float num3 = (float)Math.Min(r.Width, r.Height) / 2f - 1f;
		float num4 = num3 * 0.42f;
		PointF[] array = new PointF[10];
		for (int i = 0; i < 10; i++)
		{
			double num5 = -Math.PI / 2.0 + (double)i * Math.PI / 5.0;
			float num6 = ((i % 2 == 0) ? num3 : num4);
			array[i] = new PointF(num + (float)(Math.Cos(num5) * (double)num6), num2 + (float)(Math.Sin(num5) * (double)num6));
		}
		if (filled)
		{
			using SolidBrush brush = new SolidBrush(c);
			g.FillPolygon(brush, array);
		}
		else
		{
			using Pen pen = new Pen(c, 1.2f);
			g.DrawPolygon(pen, array);
		}
		g.SmoothingMode = smoothingMode;
	}

	[DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
	private static extern int SetWindowTheme(nint hWnd, string? subApp, string? subIdList);

	public static void DarkScrollbars(Control c)
	{
		if (c.IsHandleCreated)
		{
			Apply();
		}
		c.HandleCreated += delegate
		{
			Apply();
		};
		void Apply()
		{
			try
			{
				SetWindowTheme(c.Handle, "DarkMode_Explorer", null);
			}
			catch
			{
			}
		}
	}
}
