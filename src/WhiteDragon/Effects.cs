using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace WhiteDragon;

// Stage coordinates are relative to the pet's feet. The caller supplies the DPI scale.
internal static class Effects
{
    const double Tau = Math.PI * 2;
    static readonly Color Cream = Color.FromArgb(255, 252, 221);
    static readonly Color Gold = Color.FromArgb(255, 202, 82);
    static readonly Color Rose = Color.FromArgb(255, 129, 179);
    static readonly Color Ink = Color.FromArgb(108, 46, 92);
    static readonly Color Violet = Color.FromArgb(110, 66, 139);

    static double Clamp(double x)
    {
        return Math.Max(0, Math.Min(1, x));
    }
    static double Ease(double x)
    {
        x = Clamp(x);
        return x * x * (3 - 2 * x);
    }
    static double Pop(double x)
    {
        x = Clamp(x) - 1;
        return 1 + x * x * (1.65 + 2.65 * x);
    }
    static Color Fade(Color color, double opacity)
    {
        return Color.FromArgb((int)Math.Round(Clamp(opacity) * color.A), color);
    }
    static Pen Stroke(Color c, double opacity, float w)
    {
        Pen p = new Pen(Fade(c, opacity), w);
        p.LineJoin = LineJoin.Round;
        p.StartCap = p.EndCap = LineCap.Round;
        return p;
    }
    static void Ellipse(Graphics g, double x, double y, double rx, double ry, Color c, double a)
    {
        using (Brush b = new SolidBrush(Fade(c, a)))
            g.FillEllipse(b, (float)(x - rx), (float)(y - ry), (float)(2 * rx), (float)(2 * ry));
    }
    static void Glow(Graphics g, double x, double y, double r, Color color, double opacity)
    {
        if (r < 2 || opacity < .008)
            return;
        using (GraphicsPath p = new GraphicsPath())
        {
            p.AddEllipse((float)(x - r), (float)(y - r), (float)(2 * r), (float)(2 * r));
            using (PathGradientBrush b = new PathGradientBrush(p))
            {
                b.CenterColor = Fade(color, opacity);
                b.SurroundColors = new Color[] { Fade(color, 0) };
                g.FillPath(b, p);
            }
        }
    }
    static GraphicsState Local(Graphics g, double x, double y, double r, double angle)
    {
        GraphicsState gs = g.Save();
        g.TranslateTransform((float)x, (float)y);
        g.RotateTransform((float)angle);
        g.ScaleTransform((float)(r / 50), (float)(r / 50));
        return gs;
    }
    static void Spark(Graphics g, double x, double y, double r, double angle, Color color, double a)
    {
        if (r < 1.6 || a < .02)
            return;
        GraphicsState gs = Local(g, x, y, r, angle);
        using (GraphicsPath p = new GraphicsPath())
        {
            p.AddBezier(0, -50, 7, -12, 9, -10, 41, 0);
            p.AddBezier(41, 0, 9, 10, 7, 12, 0, 50);
            p.AddBezier(0, 50, -7, 12, -9, 10, -41, 0);
            p.AddBezier(-41, 0, -9, -10, -7, -12, 0, -50);
            p.CloseFigure();
            using (Pen pen = Stroke(Ink, a * .75f, 12))
                g.DrawPath(pen, p);
            using (Brush b = new SolidBrush(Fade(color, a)))
                g.FillPath(b, p);
            Ellipse(g, 0, 0, 9, 10, Color.White, a);
        }
        g.Restore(gs);
    }
    static void Heart(Graphics g, double x, double y, double r, double angle, double a)
    {
        if (r < 2 || a < .01)
            return;
        if (r > 22)
            Glow(g, x, y, r * 1.85, Rose, a * .45);
        GraphicsState gs = Local(g, x, y, r, angle);
        using (GraphicsPath p = new GraphicsPath())
        {
            p.AddBezier(0, -25, -19, -59, -60, -36, -46, -4);
            p.AddBezier(-46, -4, -39, 12, -18, 29, 0, 43);
            p.AddBezier(0, 43, 18, 29, 39, 12, 46, -4);
            p.AddBezier(46, -4, 60, -36, 19, -59, 0, -25);
            p.CloseFigure();
            using (Pen edge = Stroke(Ink, a, 12))
                g.DrawPath(edge, p);
            using (Pen rim = Stroke(Color.FromArgb(255, 248, 235), a, 7))
                g.DrawPath(rim, p);
            using (LinearGradientBrush b = new LinearGradientBrush(
                new Point(0, -43), new Point(0, 45), Fade(Color.FromArgb(255, 183, 212), a),
                Fade(Color.FromArgb(230, 50, 118), a)))
                g.FillPath(b, p);
            using (Pen pen = Stroke(Color.White, a, 7))
                g.DrawBezier(pen, -35, -16, -34, -23, -29, -28, -22, -28);
            Ellipse(g, -36, -7, 2.4, 2.4, Color.White, a);
        }
        g.Restore(gs);
    }
    static PointF Lerp(PointF a, PointF b, float t)
    {
        return new PointF(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
    }
    static void Candy(Graphics g, double x, double y, double r, double angle)
    {
        if (r < 2)
            return;
        Glow(g, x, y, r * 2.25, Gold, .65);
        GraphicsState gs = Local(g, x, y, r, angle);
        PointF[] pts = new PointF[10];
        for (int i = 0; i < 10; i++)
        {
            int rad = i % 2 == 0 ? 55 : 30;
            pts[i] = new PointF((float)(Math.Sin(i * Tau / 10) * rad), (float)(-Math.Cos(i * Tau / 10) * rad));
        }
        using (GraphicsPath p = new GraphicsPath())
        {
            for (int i = 0; i < 10; i++)
            {
                PointF mid = pts[i], from = Lerp(mid, pts[(i + 9) % 10], .21f), to = Lerp(mid, pts[(i + 1) % 10], .21f);
                p.AddBezier(from, Lerp(from, mid, .7f), Lerp(to, mid, .7f), to);
            }
            p.CloseFigure();
            using (Pen edge = Stroke(Color.FromArgb(139, 75, 58), 1, 12))
                g.DrawPath(edge, p);
            using (Pen rim = Stroke(Cream, 1, 7))
                g.DrawPath(rim, p);
            using (LinearGradientBrush b = new LinearGradientBrush(new Point(0, -48), new Point(0, 45),
                Color.FromArgb(255, 255, 177), Color.FromArgb(255, 159, 53)))
                g.FillPath(b, p);
        }
        Color eye = Color.FromArgb(103, 51, 58);
        for (int i = -1; i <= 1; i += 2)
        {
            Ellipse(g, i * 11, -1, 3.35, 6.3, eye, 1);
            Ellipse(g, i * 18, 6, 5, 3, Color.FromArgb(255, 122, 118), .9);
        }
        using (Pen p = Stroke(eye, 1, 2.7f))
            g.DrawBezier(p, -4, 4, -2, 8, 2, 8, 4, 4);
        Ellipse(g, -5, -29, 3.6, 5, Color.White, .95);
        g.Restore(gs);
    }
    static void Burst(Graphics g, double x, double y, double age, bool pink)
    {
        if (age < 0 || age > 1.08)
            return;
        double pulse = Clamp(age / .41);
        if (pulse < 1)
        {
            float r = (float)(9 + 121 * pulse * (2 - pulse));
            Glow(g, x, y, r * 1.22, pink ? Rose : Gold, (1 - pulse) * .56);
            using (Pen ring = Stroke(pink ? Color.Pink : Cream, .85 * (1 - pulse) * (1 - pulse), 6))
                g.DrawEllipse(ring, (float)x - r, (float)y - r, 2 * r, 2 * r);
        }
        for (int i = 0; i < 16; i++)
        {
            double u = age / (.59 + .034 * (i * 9 % 15));
            if (u >= 1)
                continue;
            double a = Tau * (i + .18 * Math.Sin(i * 20)) / 16;
            double length = 21 + (97 + (i * 41 % 99)) * u * (2 - u);
            double px = x + Math.Cos(a) * length;
            double py = y + Math.Sin(a) * length * .89 - 106 * u + 138 * u * u;
            double opacity = 1 - Ease((u - .43) / .57);
            double r = (14 + i * 23 % 14) * (1 - .52 * u);
            if (pink && i % 4 == 1)
                Heart(g, px, py, r * 1.13, 26 * Math.Sin(i + u * 6), opacity);
            else if (i % 4 == 0)
                Ellipse(g, px, py, r * .33, r * .33, i % 8 == 0 ? Cream : Gold, opacity);
            else
                Spark(g, px, py, r, 101 * u + i * 13, i % 3 == 0 ? Cream : (pink ? Rose : Gold), opacity);
        }
    }
    static void Petting(Graphics g, double t, int side)
    {
        for (int i = 0; i < 3; i++)
        {
            double age = t - .05 - .39 * i;
            if (age <= 0 || age > 1.04)
                continue;
            int dir = i == 1 ? -side : side;
            double u = age / 1.04, alpha = 1 - Ease((u - .55) / .45);
            double x = dir * (153 + 54 * u + 22 * Math.Sin(u * 8));
            double y = -501 - 188 * u + (i == 2 ? -43 : 0);
            double r = (i == 1 ? 44 : 36) * Pop(age / .21) * (1 - .085 * Math.Sin(14 * u));
            Heart(g, x, y, r, dir * (14 * Math.Sin(u * 7) + 6), alpha);
            Spark(g, x + dir * r * .91, y - r * .73, r * .4, 58 * u, Cream, alpha);
        }
    }
    static void SendLove(Graphics g, double t, int side)
    {
        const double from = .42, finish = 1.17;
        double power = Ease(t / from) * (1 - Ease((t - from) / .28));
        if (power > 0)
        {
            Glow(g, 0, -295, 121, Rose, power * .6);
            for (int i = 0; i < 5; i++)
            {
                double a = Tau * i / 5 + t * 3.6, r = 102 - 58 * power;
                Spark(g, Math.Cos(a) * r, -295 + Math.Sin(a) * r, 16 * power, 113 * t, Cream, power);
            }
        }
        double d = t - from;
        if (d >= 0 && t < finish + .075)
        {
            double u = Ease(d / (finish - from));
            double x = side * 224 * u * (2 - u), y = -295 - 265 * u * u - 32 * Math.Sin(u * Math.PI);
            double r = (58 + 5 * Math.Sin(16 * d)) * Pop(d / .19) * (1 - Ease((t - finish + .03) / .105));
            Heart(g, x, y, r, -11 * Math.Sin(8 * d) * side, 1);
            Spark(g, x + r * .62, y - r * .58, r * .29, t * 74, Cream, 1);
        }
        Burst(g, 224 * side, -560, t - finish, true);
    }
    static void Jump(Graphics g, double t, int side)
    {
        if (t < .69)
        {
            double u = Ease(t / .61);
            double x = side * (274 - 118 * u), y = -600 + 122 * u - 37 * Math.Sin(Math.PI * u);
            double r = (57 + 4 * Math.Sin(t * 14)) * Pop(t / .185) * (1 - Ease((t - .58) / .11));
            Candy(g, x, y, r, side * 13 * Math.Sin(t * 7));
            Spark(g, x - side * r * .91, y - r * .79, r * .33, t * 82, Cream, 1);
        }
        Burst(g, side * 156, -478, t - .61, false);
    }
    static void Wave(Graphics g, double t)
    {
        for (int i = 0; i < 3; i++)
        {
            double u = (t - .095 - .063 * i) / .53;
            if (u < 0 || u >= 2)
                continue;
            u -= Math.Floor(u);
            double opacity = Pop(u / .31) * (1 - Ease((u - .62) / .38));
            double a = -1.07 + .58 * i;
            double r = 48 + 31 * u, len = (i == 1 ? 41 : 28) * opacity;
            float x = (float)(-122 - r * Math.Cos(a)), y = (float)(-318 + r * Math.Sin(a));
            float xx = x - (float)(len * Math.Cos(a)), yy = y + (float)(len * Math.Sin(a));
            using (Pen edge = Stroke(Violet, opacity * .92, 21))
                g.DrawLine(edge, x, y, xx, yy);
            using (Pen rim = Stroke(Cream, opacity, 15))
                g.DrawLine(rim, x, y, xx, yy);
            using (Pen fill = Stroke(Gold, opacity, 8))
                g.DrawLine(fill, x, y, xx, yy);
        }
    }
    static void Running(Graphics g, double t, int side)
    {
        for (int i = 0; i < 5; i++)
        {
            double u = t / .49 + i * .2;
            u -= Math.Floor(u);
            double a = Math.Sin(u * Math.PI);
            double x = -side * (93 + 171 * u), y = -19 - 47 * u - 24 * Math.Sin(u * 3.1 + i * .9);
            if (i % 2 == 0)
                Spark(g, x, y, 18 * a, 36 * u, Cream, a * .95);
            else
            {
                Ellipse(g, x, y, 14 * a, 11 * a, Violet, a * .58);
                Ellipse(g, x, y, 11 * a, 8 * a, Cream, a * .81);
            }
        }
    }
    internal static void Draw(Graphics g, string act, double t, int side)
    {
        if (t < 0)
            return;
        side = side < 0 ? -1 : 1;
        GraphicsState save = g.Save();
        try
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.CompositingMode = CompositingMode.SourceOver;
            switch (act)
            {
                case "pat":
                    Petting(g, t, side);
                    break;
                case "love":
                    SendLove(g, t, side);
                    break;
                case "jump":
                    Jump(g, t, side);
                    break;
                case "wave":
                    Wave(g, t);
                    break;
                case "run":
                    Running(g, t, side);
                    break;
            }
        }
        finally { g.Restore(save); }
    }
}
