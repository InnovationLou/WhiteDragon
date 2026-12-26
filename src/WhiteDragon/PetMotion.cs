using System;
using System.Drawing;

namespace WhiteDragon;

// Integrate in desktop pixels. Only the layered window's final position is integral.
internal sealed class PetMotion
{
    double x, y, vx, vy;
    bool active;

    internal void Reset() => active = false;

    Point Position => new((int)Math.Round(x), (int)Math.Round(y));

    void Sync(Point feet)
    {
        if (active && Position == feet)
            return;
        active = false;
        (x, y) = (feet.X, feet.Y);
        vx = vy = 0;
    }

    internal bool Follow(ref Point feet, Point mouse, Rectangle area, int pixels, int speed, double dt, ref int heading)
    {
        Sync(feet);
        double dx = mouse.X - x, dy = mouse.Y + .55 * pixels - y;
        double distance = Math.Sqrt(dx * dx + dy * dy);
        double gap = .81 * pixels;
        // A larger start radius keeps the pet still while the user reaches for it.
        if (!active && distance < gap + .24 * pixels)
            return false;

        int margin = (int)(pixels * .64) + 3;
        int left = area.Left + margin, right = Math.Max(left, area.Right - margin);
        int top = area.Top + (int)(pixels * 1.08) + 4, bottom = Math.Max(top, area.Bottom - 5);
        // Constrain the destination, not the current position. A second display
        // can be thousands of pixels away or have negative desktop coordinates.
        double fraction = distance > gap ? 1 - gap / distance : 0;
        double targetX = Math.Clamp(x + dx * fraction, left, right);
        double targetY = Math.Clamp(y + dy * fraction, top, bottom);
        double limit = speed * .01 * Math.Max(2.48 * pixels, Math.Min(distance * 2.7, 1540));
        double oldX = x, oldY = y;
        Advance(targetX, targetY, limit, dt);
        // Don't coast beyond a desktop edge after a sharp turn.
        x = Math.Clamp(x, Math.Min(left, oldX), Math.Max(right, oldX));
        y = Math.Clamp(y, Math.Min(top, oldY), Math.Max(bottom, oldY));
        if (Math.Abs(vx) > Math.Max(8, Math.Abs(vy) * .08))
            heading = Math.Sign(vx);
        feet = Position;
        return active;
    }

    internal bool Wander(ref Point feet, int destination, int pixels, int speed, double dt)
    {
        Sync(feet);
        Advance(destination, feet.Y, pixels * 1.35 * speed / 100, dt);
        feet = Position;
        return active;
    }

    void Advance(double targetX, double targetY, double limit, double dt)
    {
        // A critically damped response near the destination, with a speed cap
        // on longer trips. Short steps keep the same feel across refresh rates.
        int steps = Math.Max(1, (int)Math.Ceiling(dt * 240));
        double seconds = dt / steps;
        const double response = 32;
        double blend = 1 - Math.Exp(-response * seconds);
        for (int i = 0; i < steps; i++)
        {
            double dx = targetX - x, dy = targetY - y;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            if (distance <= .5)
            {
                (x, y) = (targetX, targetY);
                Reset();
                return;
            }
            double gain = Math.Min(response / 4, limit / distance);
            double desiredX = dx * gain, desiredY = dy * gain;
            double dvx = (desiredX - vx) * blend, dvy = (desiredY - vy) * blend;
            x += desiredX * seconds - dvx / response;
            y += desiredY * seconds - dvy / response;
            vx += dvx;
            vy += dvy;
        }
        active = true;
    }
}
