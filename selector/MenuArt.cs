using System;
using static KillNetSelector.StartupDialog;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace KillNetSelector
{
    // Same typeface, cut corners and palette as the launcher. Keep the font private to this window.
    internal sealed class MenuArt : IDisposable
    {
        private readonly PrivateFontCollection fonts = new PrivateFontCollection();
        private readonly IntPtr memory;
        private readonly FontFamily family;
        private readonly MenuText text;
        private readonly Bitmap skyline;
        private static readonly Color Red = Color.FromArgb(255, 40, 40);

        internal MenuArt(MenuText text)
        {
            this.text = text;
            using var stream = typeof(MenuArt).Assembly.GetManifestResourceStream("vcr.ttf");
            using var reader = new System.IO.BinaryReader(stream);
            byte[] bytes = reader.ReadBytes(checked((int)stream.Length));
            memory = Marshal.AllocCoTaskMem(bytes.Length);
            try
            {
                Marshal.Copy(bytes, 0, memory, bytes.Length);
                fonts.AddMemoryFont(memory, bytes.Length);
                family = fonts.Families[0];
                skyline = Skyline.Create();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Dispose()
        {
            skyline?.Dispose();
            family?.Dispose();
            fonts.Dispose();
            Marshal.FreeCoTaskMem(memory);
        }

        private void Label(Graphics g, string value, Color color, float size, float x, float y,
            float available, StringAlignment alignment = StringAlignment.Near)
        {
            using var brush = new SolidBrush(color);
            using var font = new Font(family, size, FontStyle.Regular, GraphicsUnit.Pixel);
            using var format = new StringFormat { Alignment = alignment, LineAlignment = StringAlignment.Center };
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            float fit = Math.Min(1f, available / g.MeasureString(value, font).Width);
            var saved = g.Save();
            g.TranslateTransform(x, y);
            g.ScaleTransform(fit, fit);
            g.DrawString(value, font, brush, 0, 0, format);
            g.Restore(saved);
        }

        private void Key(Graphics g, string name, float x, float y, float width, Color ink)
        {
            using var outline = new Pen(ink);
            g.DrawRectangle(outline, x, y - 7, width, 14);
            Label(g, name, ink, 9, x + width / 2, y, width - 2, StringAlignment.Center);
        }

        private static void Slashes(Graphics g, Color color, int x, int y, int count)
        {
            using var pen = new Pen(color, 3);
            for (int i = 0; i < count; i++, x += 6)
                g.DrawLine(pen, x, y + 5, x + 5, y - 5);
        }

        internal void Background(IntPtr dc, int w, int h, int height)
        {
            using var g = Graphics.FromHdc(dc);
            g.ScaleTransform((float)w / Width, (float)h / height);
            g.Clear(Color.Black);
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(skyline, Width - skyline.Width, 0, skyline.Width, skyline.Height);
            g.PixelOffsetMode = PixelOffsetMode.Default;
            using var red = new Pen(Red, 1.5f);
            g.DrawRectangle(red, 1, 1, Width - 2, height - 2);
            Slashes(g, Red, Left + 1, 17, 3);
            Label(g, text.Header, Red, 11, Left + 24, 17, 160);
            Label(g, text.Title, Color.FromArgb(128, 0, 6), 24, Left, 41, 228);
            Label(g, text.Title, Color.White, 24, Left - 2, 39, 228);
            Label(g, text.Warning, Color.White, 11, Left - 1, 61, 222);
            Label(g, text.Session, Color.FromArgb(205, 205, 205), 10, Left - 1, 74, 229);
            Key(g, "TAB", Left, height - 17, 24, Color.Silver);
            Label(g, text.Navigate, Color.Silver, 9, Left + 30, height - 17, 100);
        }

        // These glyphs remain distinct when the menu is viewed in grayscale.
        private static void Symbol(Graphics g, string name, Color ink)
        {
            using var brush = new SolidBrush(ink);
            using var pen = new Pen(ink, 2);
            if (name == "KILLNET")
            {
                g.DrawLines(pen, new[] { new Point(12, 25), new Point(21, 12), new Point(30, 25) });
                g.FillRectangle(brush, 17, 8, 8, 8);
                g.FillRectangle(brush, 9, 22, 7, 7);
                g.FillRectangle(brush, 26, 22, 7, 7);
            }
            else if (name == "POLARITE")
            {
                g.FillPolygon(brush, new[] { new Point(22, 7), new Point(31, 7), new Point(23, 17),
                    new Point(31, 17), new Point(14, 32), new Point(19, 21), new Point(11, 21) });
            }
            else if (name == "BLOODLINK")
            {
                g.FillPolygon(brush, new[] { new Point(21, 6), new Point(29, 19), new Point(13, 19) });
                g.FillEllipse(brush, 13, 14, 16, 16);
            }
            else if (name == "ULTRAKILL PVP")
            {
                g.DrawEllipse(pen, 12, 10, 18, 18);
                g.DrawLine(pen, 21, 6, 21, 14);
                g.DrawLine(pen, 21, 24, 21, 32);
                g.DrawLine(pen, 8, 19, 16, 19);
                g.DrawLine(pen, 26, 19, 34, 19);
            }
            else if (name == "JAKET")
            {
                for (int y = 9; y <= 18; y += 9)
                    g.FillPolygon(brush, new[] { new Point(10, y), new Point(21, y + 6), new Point(32, y),
                        new Point(32, y + 5), new Point(21, y + 11), new Point(10, y + 5) });
            }
            else
            {
                g.DrawLine(pen, 15, 9, 27, 9);
                g.DrawLines(pen, new[] { new Point(18, 9), new Point(18, 16), new Point(11, 28),
                    new Point(31, 28), new Point(24, 16), new Point(24, 9) });
                g.FillPolygon(brush, new[] { new Point(15, 22), new Point(27, 22),
                    new Point(31, 28), new Point(11, 28) });
            }
        }

        internal void Button(IntPtr dc, int w, int h, string name, bool focused, bool pressed)
        {
            using var g = Graphics.FromHdc(dc);
            g.Clear(Color.Black);
            if (name == null)
            {
                g.ScaleTransform((float)w / SkipWidth, (float)h / SkipHeight);
                Color color = pressed ? Color.Black : focused ? Color.White : Color.Silver;
                if (pressed || focused) g.Clear(pressed ? Color.White : Color.DarkRed);
                Key(g, text.Escape, 6, SkipHeight / 2, 36, color);
                Label(g, text.Skip, color, 9, 48, SkipHeight / 2, SkipWidth - 50);
                return;
            }

            g.ScaleTransform((float)w / ButtonWidth, (float)h / ButtonHeight);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            const int right = ButtonWidth - 1, bottom = ButtonHeight - 1, mid = ButtonHeight / 2;
            Point[] edge = { new Point(1, 1), new Point(right - 8, 1), new Point(right, 9),
                new Point(right, bottom), new Point(9, bottom), new Point(1, bottom - 8) };
            Color ink = pressed ? Color.Black : Color.White;
            Color start = focused ? Color.FromArgb(190, 7, 10) : Color.FromArgb(30, 30, 32);
            Color end = focused ? Color.FromArgb(110, 0, 4) : Color.FromArgb(12, 12, 14);
            using var fill = new LinearGradientBrush(new Point(0, 0), new Point(right, 0), start, end);
            using var outline = new Pen(pressed ? Color.White : focused ? Red : Color.FromArgb(123, 123, 126), 1.5f);
            g.FillPolygon(pressed ? (Brush)Brushes.White : fill, edge);
            g.DrawPolygon(outline, edge);
            using var divider = new Pen(Color.FromArgb(115, ink));
            g.DrawLine(divider, 42, 8, 42, bottom - 7);
            Symbol(g, name, focused || pressed ? ink : Color.Silver);
            Label(g, name, ink, 19, 53, mid, 185);
            if (focused) Slashes(g, Color.FromArgb(105, ink), right - 67, mid, 4);
            using var arrow = new Pen(focused || pressed ? ink : Color.Gray, 2.5f);
            g.DrawLines(arrow, new[] { new Point(right - 24, mid - 6), new Point(right - 18, mid), new Point(right - 24, mid + 6) });
        }
    }
}
