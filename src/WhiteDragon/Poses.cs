using System;
using System.Drawing;
using System.Drawing.Drawing2D;

using WhiteDragon.Packs;
using System.Linq;
namespace WhiteDragon;

// Coordinates are in units of 1/616 of the pet's standing height, the same origin
// for every frame even when the cell has different dimensions or a lifted pose.
internal struct Pose
{
    internal int Row, Col;
    internal double H, W, Lift, Tilt;
    static double Wave(double t)
    {
        return Math.Sin(t * Math.PI);
    }
    static double Pulse(double t, double center, double width)
    {
        double q = (t - center) / width;
        return Math.Exp(-q * q);
    }
    static double Ease(double t)
    {
        t = Math.Min(1, Math.Max(0, t));
        return t * t * (3 - 2 * t);
    }
    internal static Pose Pick(string state, double d, double time, int side, double gx, double gy, bool blink, double blinkAge, int? direction = null)
    {
        Pose p = new Pose { Row = 24, Col = 0, H = 616 + 4.3 * Wave(time * .92), W = 1, Tilt = .36 * Wave(time * .75) };
        switch (state)
        {
            case "drag":
                p.Row = 27;
                p.Col = (int)(time * 2) % 4 == 3 ? 2 : 1;
                p.Tilt = 2.4 * Wave(time * 2);
                p.Lift = 5;
                break;
            case "pat":
                p.Row = 32;
                p.Col = d < .07 ? 0 : d < .13 ? 1 : d < .195 ? 2 : d < .265 ? 3 : d < 1.49 ? 4 : 5;
                double rub = Ease(d / .28) * (1 - Ease((d - 1.35) / .29));
                p.H += (-43 - 9 * Wave(5.9 * (d - .125))) * rub + 9 * Pulse(d, 1.54, .1);
                p.Tilt = -1.5 * Math.Cos((d - .24) * Math.PI * 3) * rub;
                p.W += .023 * rub;
                break;
            case "love":
                if (d < 1.19)
                {
                    p.Row = 27;
                    p.Col = d < .10 ? 0 : d < .21 ? 1 : d < .32 ? 2 : d < .62 ? 3 : d < .86 ? 4 : 5;
                    p.H += -15 * Pulse(d, .4, .12) + 15 * Pulse(d, .57, .105);
                    p.Tilt = -1.15 * Math.Sin(d * 5);
                }
                else if (d < 1.49)
                {
                    p.Row = 34;
                    p.Col = side > 0 ? 1 : 3;
                }
                else if (d < 2.19)
                {
                    p.Row = 28;
                    p.Col = d < 1.65 ? 1 : d < 1.96 ? 2 : 1;
                    p.Tilt = 1.15 * Wave(6 * d);
                }
                break;
            case "jump":
                p.Row = 26;
                if (d < .14)
                {
                    p.H = 579 - 34 * Wave(d / .14);
                    p.W += .055 * Wave(d / .14);
                }
                else if (d < 1.08)
                {
                    double u = (d - .14) / .94;
                    double a = 4 * u * (1 - u);
                    p.Col = u < .19 ? 1 : u < .79 ? 2 : 3;
                    p.Lift = 190 * a;
                    p.H = 608 - 18 * a;
                    p.Tilt = side * 2.6 * Wave(2 * u);
                    p.W += .04 * a;
                }
                else
                {
                    p.Col = 4;
                    p.H += -61 * Pulse(d, 1.144, .06) + 15 * Pulse(d, 1.26, .078);
                    p.W += .075 * Pulse(d, 1.144, .062);
                    if (d > 1.36)
                    {
                        p.Row = 24;
                        p.Col = 0;
                    }
                }
                break;
            case "wave":
                p.Row = 28;
                p.Col = d < .08 ? 0 : d < .26 ? 1 : d < .48 ? 2 : d < .67 ? 1 : d < .86 ? 2 : d < 1.06 ? 1 : d < 1.35 ? 2 : 3;
                p.H += -18 * Pulse(d, .045, .066) + 11 * Pulse(d, .156, .08);
                p.Lift = Math.Max(0, 1 - Math.Pow((d - .29) / .206, 2)) * 23;
                p.Tilt = 1.4 * Math.Sin(13 * d) * Wave(d / 1.5);
                break;
            case "run":
                p.Row = side > 0 ? 25 : 29;
                p.Col = (int)(d * 13.8) % 8;
                p.Lift = 25 * Math.Max(0, Math.Cos((d * 13.8 - .33) * Math.PI * .5));
                p.H = 582 + 10 * Wave(d * 6.9);
                p.Tilt = side * .75;
                break;
            case "think":
                p.Row = 30;
                p.Col = d < .42 ? 0 : d < 1.3 ? 1 : d < 1.54 ? 2 : d < 1.69 ? 3 : d < 1.87 ? 4 : 5;
                p.Tilt = 1.2 * Wave(d * .8);
                break;
            case "bow":
                p.Row = 31;
                p.Col = Math.Min(7, (int)(d * 6.4));
                p.H -= 41 * Pulse(d, .67, .25);
                break;
            default:
                if (blink)
                {
                    p.Row = 24;
                    p.Col = blinkAge < .048 ? 1 : blinkAge < .132 ? 2 : blinkAge < .19 ? 3 : 4;
                }
                else if (gx * gx + gy * gy > .018)
                {
                    // 16 directions in the two original gaze strips, clockwise from above.
                    int i = direction ?? ((int)Math.Round(Math.Atan2(gx, -gy) * 8 / Math.PI) + 16) % 16;
                    if (i % 4 == 0)
                    {
                        p.Row = 34;
                        p.Col = i / 4;
                    }
                    else if (i < 8)
                    {
                        p.Row = 35;
                        p.Col = i;
                    }
                    else
                    {
                        p.Row = 36;
                        p.Col = i - 8;
                    }
                    p.Tilt += 1.6 * gx;
                    p.H -= 4 * gy;
                }
                break;
        }
        return p;
    }

    static readonly string[] Keys = { "idle", "runRight", "jump", "love", "wave", "runLeft", "think", "bow", "pat", "idle", "look", "lookRight", "lookLeft" };
    internal Bitmap Resolve(PetPack pack, bool builtIn, double time, double age, string mode)
    {
        string key = Keys[Row - 24];
        if (builtIn)
            return pack.Frame(key, Col);
        bool Has(string action) => pack.Actions.Contains(action, StringComparer.OrdinalIgnoreCase);
        if (mode == "drag" && Has("drag"))
            key = "drag";
        else if (mode == "run" && !Has(key) && Has("run"))
            key = "run";
        else if (mode == "love" && Has("love"))
            key = "love";
        else if (mode == "jump" && Has("jump"))
            key = "jump";
        else if (mode == "idle" && Row >= 34)
        {
            if (Has(key))
                return pack.Frame(key, Col);
            if (Row != 34 && Has("look"))
                return pack.Frame("look", ((Row == 36 ? 8 : 0) + Col + 2) / 4 % 4);
            if (Row == 34 && Col == 0 && Has("lookRight"))
                return pack.Frame("lookRight", 0);
            if (Row == 34 && Col == 2 && Has("lookLeft"))
                return pack.Frame("lookLeft", 0);
            if (Row == 34 && Col == 1 && Has("lookRight"))
                return pack.Frame("lookRight", pack.Count("lookRight") / 2);
            if (Row == 34 && Col == 3 && Has("lookLeft"))
                return pack.Frame("lookLeft", pack.Count("lookLeft") / 2);
        }
        if (!Has(key))
            key = "idle";
        var seconds = key == "idle" ? time : age;
        int index = (int)(seconds * pack.Fps(key));
        if (key is not ("idle" or "run" or "runLeft" or "runRight" or "drag"))
            index = Math.Min(index, pack.Count(key) - 1);
        return pack.Frame(key, index);
    }
    internal void Paint(Graphics g, Bitmap frame, float s, int ox, int oy, bool mirror)
    {
        g.TranslateTransform(ox, oy - (float)Lift * s);
        g.RotateTransform((float)Tilt);
        if (mirror)
            g.ScaleTransform(-1, 1);
        float h = (float)H * s, w = (float)(h * W * frame.Width / frame.Height);
        float fit = Math.Min(1, 772 * s / w);
        h *= fit;
        w *= fit;
        g.DrawImage(frame, new RectangleF(-w * .5f, -h, w, h), new RectangleF(0, 0, frame.Width, frame.Height), GraphicsUnit.Pixel);
    }
}
