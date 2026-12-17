using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace KillNetSelector
{
    // Draw in low resolution once per dialog. Integer steps keep the silhouette sharp at any DPI.
    internal static class Skyline
    {
        internal static Bitmap Create()
        {
            var sky = new Bitmap(224, 88);
            using var g = Graphics.FromImage(sky);
            var random = new Random(666);
            using var dusk = new LinearGradientBrush(new Rectangle(0, 0, 224, 88),
                Color.FromArgb(35, 0, 5), Color.FromArgb(255, 29, 11), 90f);
            g.FillRectangle(dusk, 0, 0, 224, 88);

            using var ember = new SolidBrush(Color.FromArgb(255, 78, 39));
            using var sun = new SolidBrush(Color.FromArgb(255, 227, 186));
            for (int i = 0; i < 76; i++)
                g.FillRectangle(i % 7 == 0 ? sun : ember, random.Next(224), random.Next(58), 1, 1);

            // Thin strips of cloud across the sun.
            g.FillEllipse(ember, 111, 13, 54, 54);
            g.FillEllipse(sun, 113, 15, 50, 50);
            for (int i = 0; i < 20; i++)
                g.FillRectangle(dusk, random.Next(60, 191), random.Next(28, 57), random.Next(7, 51), 1);

            using var distant = new SolidBrush(Color.FromArgb(136, 8, 13));
            using var middle = new SolidBrush(Color.FromArgb(73, 0, 6));
            void Tower(Brush stone, int x, int y, int r)
            {
                g.FillRectangle(stone, x - r, y, r * 2 + 1, 88 - y);
                g.FillRectangle(stone, x - r - 1, y + 2, 2 * r + 3, 2);
                g.FillPolygon(stone, new[] { new Point(x - r, y), new Point(x, y - r * 3), new Point(x + r, y) });
                g.FillRectangle(stone, x, y - r * 3 - 4, 1, 6);
                for (int i = -r + 2; i < r; i += 3)
                    g.FillRectangle(ember, x + i, y + 6, 1, r);
            }

            for (int x = 3; x < 224; x += random.Next(3, 9))
            {
                int y = random.Next(51, 72);
                g.FillRectangle(distant, x, y, 7, 88 - y);
                if (x % 3 == 0) Tower(distant, x, y, 2);
            }
            for (int x = 0; x < 224; x += 8)
                g.FillRectangle(middle, x, random.Next(61, 78), 9, 28);
            Tower(middle, 106, 45, 5);
            Tower(middle, 147, 54, 3);
            Tower(middle, 194, 39, 6);

            // A viaduct and suspended cables in front of the skyline.
            using var bridge = new Pen(Color.Black, 3);
            g.FillRectangle(Brushes.Black, 56, 59, 155, 4);
            for (int x = 58; x < 205; x += 19)
            {
                g.DrawArc(bridge, x, 62, 19, 30, 180, 180);
                g.FillRectangle(Brushes.Black, x - 2, 69, 5, 19);
            }
            Tower(Brushes.Black, 83, 37, 6);
            Tower(Brushes.Black, 168, 34, 8);
            Tower(Brushes.Black, 158, 48, 4);
            Tower(Brushes.Black, 180, 43, 5);
            Tower(Brushes.Black, 215, 26, 8);
            g.DrawBezier(Pens.Black, 81, 33, 115, 62, 141, 53, 168, 22);
            g.DrawBezier(Pens.Black, 168, 21, 182, 49, 210, 20, 224, 1);
            g.DrawBezier(Pens.Black, 168, 23, 184, 54, 210, 22, 224, 3);

            using var shade = new LinearGradientBrush(new Rectangle(0, 0, 107, 88),
                Color.Black, Color.FromArgb(0, 0, 0, 0), 0f);
            using var ground = new LinearGradientBrush(new Rectangle(0, 62, 224, 25),
                Color.FromArgb(0, 0, 0, 0), Color.Black, 90f);
            g.FillRectangle(ground, 0, 62, 224, 25);
            g.FillRectangle(Brushes.Black, 0, 87, 224, 1);
            g.FillRectangle(shade, 0, 0, 107, 88);
            using var scan = new Pen(Color.FromArgb(36, 0, 0, 0));
            for (int y = 1; y < 88; y += 2) g.DrawLine(scan, 0, y, 224, y);
            return sky;
        }
    }
}
