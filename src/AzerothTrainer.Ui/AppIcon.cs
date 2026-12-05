using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;

namespace AzerothTrainer.Ui;

internal static class AppIcon
{
	private const string ResourceName = "AzerothTrainer.app.ico";

	private static readonly int[] Frames = new int[7] { 16, 24, 32, 48, 64, 128, 256 };

	private static readonly Dictionary<int, Bitmap> Cache = new Dictionary<int, Bitmap>();

	private static Icon? _master;

	public static Icon Master => _master ?? (_master = new Icon(OpenStream(), 64, 64));

	private static Stream OpenStream()
	{
		Stream? obj = Assembly.GetExecutingAssembly().GetManifestResourceStream("AzerothTrainer.app.ico") ?? throw new InvalidOperationException("缺少嵌入图标 AzerothTrainer.app.ico");
		MemoryStream memoryStream = new MemoryStream();
		obj.CopyTo(memoryStream);
		obj.Dispose();
		memoryStream.Position = 0L;
		return memoryStream;
	}

	public static Bitmap Get(int px)
	{
		if (Cache.TryGetValue(px, out Bitmap value))
		{
			return value;
		}
		int num = Frames.FirstOrDefault((int f) => f >= px, Frames[^1]);
		using Icon icon = new Icon(OpenStream(), num, num);
		using Bitmap bitmap = icon.ToBitmap();
		int num2 = Math.Max(1, bitmap.Width * 6 / 100);
		Rectangle srcRect = new Rectangle(num2, num2, bitmap.Width - num2 * 2, bitmap.Height - num2 * 2);
		Bitmap bitmap2 = new Bitmap(px, px, PixelFormat.Format32bppArgb);
		using (Graphics graphics = Graphics.FromImage(bitmap2))
		{
			graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
			graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.DrawImage(bitmap, new Rectangle(0, 0, px, px), srcRect, GraphicsUnit.Pixel);
		}
		Cache[px] = bitmap2;
		return bitmap2;
	}
}
