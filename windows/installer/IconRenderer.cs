using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal static class IconRenderer
{
    [STAThread]
    private static void Main(string[] args)
    {
        SvgArtwork art = SvgArtwork.Load("warmwarm-avatar.svg", new string[0], null, null,
            null, null, null, null, null, null);
        Rect bounds = art.Base.Bounds;
        double margin = 4;
        double scale = Math.Min((256 - margin * 2) / bounds.Width, (256 - margin * 2) / bounds.Height);
        double x = (256 - bounds.Width * scale) * .5 - bounds.X * scale;
        double y = (256 - bounds.Height * scale) * .5 - bounds.Y * scale;
        DrawingVisual visual = new DrawingVisual();
        using (DrawingContext dc = visual.RenderOpen())
        {
            dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, x, y));
            dc.DrawDrawing(art.Base);
            dc.Pop();
        }
        RenderTargetBitmap render = new RenderTargetBitmap(256, 256, 96, 96, PixelFormats.Pbgra32);
        render.Render(visual);
        PngBitmapEncoder encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(render));
        MemoryStream original = new MemoryStream();
        encoder.Save(original);
        original.Position = 0;
        using (Bitmap source = new Bitmap(original))
        using (FileStream output = File.Create(args[0]))
        using (BinaryWriter writer = new BinaryWriter(output))
        {
            int[] sizes = new int[] { 16, 24, 32, 48, 64, 128, 256 };
            byte[][] frames = new byte[sizes.Length][];
            for (int i = 0; i < sizes.Length; i++)
            {
                using (Bitmap image = new Bitmap(sizes[i], sizes[i], System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                using (Graphics graphics = Graphics.FromImage(image))
                using (MemoryStream data = new MemoryStream())
                {
                    graphics.Clear(System.Drawing.Color.Transparent);
                    graphics.CompositingQuality = System.Drawing.Drawing2D.CompositingQuality.HighQuality;
                    graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                    graphics.DrawImage(source, new Rectangle(0, 0, sizes[i], sizes[i]));
                    image.Save(data, ImageFormat.Png);
                    frames[i] = data.ToArray();
                }
            }
            writer.Write((short)0); writer.Write((short)1); writer.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                byte dimension = sizes[i] == 256 ? (byte)0 : (byte)sizes[i];
                writer.Write(dimension); writer.Write(dimension); writer.Write((byte)0); writer.Write((byte)0);
                writer.Write((short)1); writer.Write((short)32); writer.Write(frames[i].Length); writer.Write(offset);
                offset += frames[i].Length;
            }
            foreach (byte[] frame in frames) writer.Write(frame);
        }
        original.Dispose();
    }
}
