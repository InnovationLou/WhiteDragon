using System;

namespace WhiteDragon;

// Ease the direction and the strength separately so even an abrupt reversal
// turns through intermediate poses instead of snapping through the idle frame.
internal sealed class Gaze
{
    const double Sector = Math.PI / 8;
    double angle, strength;
    public double X => Math.Sin(angle) * strength;
    public double Y => -Math.Cos(angle) * strength;
    public int Direction
    {
        get; private set;
    }
    public bool Turning
    {
        get; private set;
    }

    public void Update(double x, double y, bool tracking, double dt)
    {
        var distance = Math.Sqrt(x * x + y * y);
        var aim = tracking && distance > (strength > .15 ? .12 : .17);
        var target = aim ? Math.Min(1, distance * 2) : 0;
        var turn = 0.0;
        if (aim)
        {
            var bearing = Math.Atan2(x, -y);
            if (strength < .02)
                angle = bearing;
            turn = Math.IEEERemainder(bearing - angle, Math.Tau);
            angle += Math.Clamp(turn * (1 - Math.Exp(-dt * 24)), -dt * 17, dt * 17);
        }
        strength += (target - strength) * (1 - Math.Exp(-dt * 19));
        Turning = Math.Abs(turn) > .005 || Math.Abs(strength - target) > .005;
        // Keep the same drawing near a sector boundary when the hand trembles.
        if (Math.Abs(Math.IEEERemainder(angle / Sector - Direction, 16)) > .59)
            Direction = (int)Math.Round(angle / Sector) & 15;
    }
}
