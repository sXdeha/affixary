using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Lens
{
    // The Affixary mark: one folded ribbon that reads as a triangle and the letter A.
    // scripts/build-icon.ps1 compiles this same file for lens.ico, so it stays plain C# 5.
    internal static class BrandMark
    {
        const float Left = 557f, Top = 89f, Right = 977f, Bottom = 454f, Middle = 363f;

        // The fold lines keep one width. Small sizes get wider folds, otherwise they blur into grey.
        internal static float Fold(float pixels) { return Math.Max(12f, Math.Min(27f, 440f / Math.Max(1f, pixels))); }

        internal static void Draw(Graphics g, RectangleF box, Color color)
        {
            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TranslateTransform(box.Left, box.Top);
            g.ScaleTransform(box.Width / 420f, box.Height / 420f);
            g.TranslateTransform(-Left, -61.5f);
            using (var ink = new SolidBrush(color))
            using (var path = box.Width <= 20f ? Tiny() : Ribbon(Fold(box.Width)))
                g.FillPath(ink, path);
            g.Restore(state);
        }

        internal static GraphicsPath Ribbon(float fold)
        {
            // Wider folds are taken equally from both sides.
            float half = (fold - 12f) / 2f, side = half / 0.864f;
            var path = new GraphicsPath(FillMode.Winding);

            // Left arm
            var pen = new Outline(path, 637f, 226f);
            pen.Corner(717f, Top, 810f - side, Top, 24f);
            pen.Line(810f - side, Top);
            pen.Line(661f - side * 0.6f, 344f - half);
            pen.Curve(612f, 366f - half, 567f - half * 0.5f, 380f - half);
            pen.Corner(Left, Middle, 637f, 226f, 17f);
            pen.Close();

            // Right arm and crossbar
            float slope = 0.584f, near = 824f + side, tip = (near - 817f) / (2f * slope);
            pen = new Outline(path, near - slope * 101f, 190f);
            pen.Corner(817f + slope * tip, Top + tip, 926f, 276f, 13f);
            pen.Line(926f - half * 0.5f, 276f - half);
            pen.Curve(785f, 338f - half, 632f - half * 1.6f, Bottom);
            pen.Corner(610f, Bottom, 574f + half * 0.5f, 392f + half, 20f);
            pen.Line(574f + half * 0.5f, 392f + half);
            pen.Curve(640f, 372f + half, 829f, 290f + half * 0.4f);
            pen.Close();

            // Right corner
            pen = new Outline(path, 935f + half * 0.5f, 291f + half);
            pen.Corner(Right, Middle, 924f, Bottom, 24f);
            pen.Corner(924f, Bottom, 906f + half, Bottom, 17f);
            pen.Line(906f + half, Bottom);
            pen.Curve(900f + half, 385f, 861f + half * 0.6f, 332f + half * 0.6f);
            pen.Close();

            // Base
            pen = new Outline(path, 652f + half * 1.6f, Bottom);
            pen.Curve(702f + half, 414f + half, 753f + half, 383f + half * 0.4f);
            pen.Line(875f - half, 383f + half * 0.4f);
            pen.Curve(891f - half, 415f, 893f - half, Bottom);
            pen.Close();
            return path;
        }

        // Tray size has room for about two pixels per detail: the silhouette, the opening of the A and its foot.
        static GraphicsPath Tiny()
        {
            var path = new GraphicsPath(FillMode.Alternate);
            var pen = new Outline(path, 767f, Top);
            pen.Corner(817f, Top, Right, Middle, 20f);
            pen.Corner(Right, Middle, 924f, Bottom, 24f);
            pen.Corner(924f, Bottom, 610f, Bottom, 24f);
            pen.Corner(610f, Bottom, Left, Middle, 24f);
            pen.Corner(Left, Middle, 717f, Top, 24f);
            pen.Corner(717f, Top, 817f, Top, 20f);
            pen.Close();
            pen = new Outline(path, 772f, 176f);
            pen.Line(668f, 354f);
            pen.Line(846f, 292f);
            pen.Close();
            pen = new Outline(path, 878f, 322f);
            pen.Line(668f, 414f);
            pen.Line(906f, 414f);
            pen.Close();
            return path;
        }

        sealed class Outline
        {
            readonly GraphicsPath path;
            PointF at;
            public Outline(GraphicsPath target, float x, float y) { path = target; at = new PointF(x, y); path.StartFigure(); }
            public void Line(float x, float y) { path.AddLine(at.X, at.Y, x, y); at = new PointF(x, y); }
            public void Curve(float cx, float cy, float x, float y)
            {
                path.AddBezier(at.X, at.Y, at.X + (cx - at.X) * 2f / 3f, at.Y + (cy - at.Y) * 2f / 3f, x + (cx - x) * 2f / 3f, y + (cy - y) * 2f / 3f, x, y);
                at = new PointF(x, y);
            }
            // Rounds the corner at x,y on the way to the next point. Never eats more than the next edge.
            public void Corner(float x, float y, float nextX, float nextY, float radius)
            {
                float outX = nextX - x, outY = nextY - y, outLength = (float)Math.Sqrt(outX * outX + outY * outY);
                float inX = at.X - x, inY = at.Y - y, inLength = (float)Math.Sqrt(inX * inX + inY * inY);
                float before = Math.Min(radius, inLength), after = Math.Min(radius, outLength);
                Line(x + inX / inLength * before, y + inY / inLength * before);
                Curve(x, y, x + outX / outLength * after, y + outY / outLength * after);
            }
            public void Close() { path.CloseFigure(); }
        }
    }
}
