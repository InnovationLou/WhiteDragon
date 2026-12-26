using System;
using System.Drawing;

namespace WhiteDragon.Tests;

internal static class MotionChecks
{
    private static readonly Rectangle Screen = new(0, 0, 1920, 1040);

    internal static void Run(Action<bool, string> check)
    {
        foreach (int fps in new[] { 15, 30, 60, 90, 120 })
        {
            var motion = new PetMotion();
            var feet = new Point(220, 510);
            var mouse = new Point(1700, 400);
            int heading = -1;
            int firstStep = 0, largestStep = 0, lastStep = 0;
            bool moving = true, monotone = true;
            for (int i = 0; i < 4 * fps && moving; i++)
            {
                int prev = feet.X;
                moving = motion.Follow(ref feet, mouse, Screen, 200, 100, 1d / fps, ref heading);
                monotone &= feet.X >= prev && feet.X <= 1538 && feet.Y == 510;
                int step = feet.X - prev;
                if (i == 0)
                    firstStep = step;
                largestStep = Math.Max(largestStep, step);
                if (step != 0)
                    lastStep = step;
            }
            check(monotone && heading == 1, $"no backwards motion or overshoot at {fps} FPS");
            check(!moving && feet.X == 1538, $"settles at cursor gap at {fps} FPS");
            check(firstStep < largestStep && lastStep < largestStep, $"eases in and out at {fps} FPS");
            mouse.X += 13;
            check(!motion.Follow(ref feet, mouse, Screen, 200, 100, 1d / fps, ref heading)
                && feet.X == 1538, $"small mouse jitter does not restart a run at {fps} FPS");

            // At this speed the entire pet travels only 27 pixels per second.
            feet = new Point(200, 510);
            bool walking = true;
            for (int i = 0; i < fps; i++)
                walking &= motion.Wander(ref feet, 250, 80, 25, 1d / fps);
            check(walking && feet.X == 226, $"subpixel walking speed at {fps} FPS");
            for (int i = 0; i < 3 * fps && walking; i++)
                walking = motion.Wander(ref feet, 250, 80, 25, 1d / fps);
            check(!walking && feet == new Point(250, 510), $"exact wander destination at {fps} FPS");
        }
        CheckTiming(check);
        CheckGaze(check);
        CheckClock(check);
        CheckTurns(check);
        CheckDisplays(check);
    }

    private static void CheckGaze(Action<bool, string> check)
    {
        var gaze = new Gaze();
        for (int i = 0; i < 45; i++)
            gaze.Update(0, -1, true, 1d / 120);
        check(gaze.Direction == 0 && !gaze.Turning && gaze.Y < -.99, "gaze settles upward");
        bool steady = true;
        for (int i = 0; i < 30; i++)
        {
            double radians = (.50 + .02 * (i % 2)) * Math.PI / 8;
            gaze.Update(Math.Sin(radians), -Math.Cos(radians), true, 1d / 120);
            steady &= gaze.Direction == 0;
        }
        check(steady, "jitter near direction boundary does not alternate images");
        var seen = new System.Collections.Generic.HashSet<int>();
        for (int i = 0; i < 75; i++)
        {
            gaze.Update(0, 1, true, 1d / 120);
            seen.Add(gaze.Direction);
        }
        check(gaze.Direction == 8 && seen.Count >= 7 && !gaze.Turning, "reversing gaze turns through intermediate poses");
        for (int i = 0; i < 40; i++)
            gaze.Update(0, 1, false, 1d / 120);
        check(!gaze.Turning && Math.Abs(gaze.Y) < .01, "gaze eases back to idle");
    }

    private static void CheckClock(Action<bool, string> check)
    {
        check(FrameClock.Rate(120, true, 0) == 120 && FrameClock.Rate(90, true, 24) == 90, "full rate for interaction");
        check(FrameClock.Rate(120, false, 0) == 24 && FrameClock.Rate(90, false, 10) == 24, "quiet idle rate");
        check(FrameClock.Rate(120, false, 60) == 60, "custom idle animation gets enough frames");
        check(FrameClock.Rate(15, false, 60) == 15, "idle respects user cap");
        foreach (int fps in new[] { 24, 60, 90, 120 })
        {
            double deadline = 0;
            for (int i = 0; i < fps; i++)
                deadline = FrameClock.NextDeadline(deadline, deadline + .0007, deadline + .003, 1d / fps);
            check(Math.Abs(deadline - 1) < .000001, $"render cost does not accumulate at {fps} FPS");
        }
        var stall = FrameClock.NextDeadline(1, 1.2, 1.3, 1d / 120);
        check(stall > 1.3 && stall < 1.31, "skip missed frames after a stall");
    }

    private static void CheckTiming(Action<bool, string> check)
    {
        static Point Simulate(int[] ticks, int speed)
        {
            var motion = new PetMotion();
            var feet = new Point(220, 510);
            int heading = 1;
            for (int i = 0; i < 10; i++)
                foreach (int tick in ticks)
                    motion.Follow(ref feet, new Point(1700, 400), Screen, 200, speed, tick / 240d, ref heading);
            return feet;
        }

        // Each schedule advances the same 1/3 second, including a missed frame.
        Point steady = Simulate([2, 2, 2, 2], 100);
        check(steady == Simulate([1, 4, 1, 2], 100) && steady == Simulate([4, 4], 100),
            "uneven frame timing preserves travel distance");
        int slow = Simulate([4, 4], 50).X - 220;
        check(Math.Abs(steady.X - 220 - 2 * slow) <= 1, "follow respects speed setting");
    }

    private static void CheckTurns(Action<bool, string> check)
    {
        var motion = new PetMotion();
        var feet = new Point(750, 510);
        int heading = 1;
        for (int i = 0; i < 12; i++)
            motion.Follow(ref feet, new Point(1800, 400), Screen, 200, 100, 1d / 120, ref heading);
        int beforeTurn = feet.X;
        motion.Follow(ref feet, new Point(50, 400), Screen, 200, 100, 1d / 120, ref heading);
        check(feet.X > beforeTurn && heading == 1, "a sudden reversal brakes before changing direction");
        for (int i = 0; i < 24; i++)
            motion.Follow(ref feet, new Point(50, 400), Screen, 200, 100, 1d / 120, ref heading);
        check(feet.X < beforeTurn && heading == -1, "reversal changes heading promptly");
        Point beforeClick = feet;
        check(!motion.Follow(ref feet, new Point(feet.X, feet.Y - 110), Screen, 200, 100, 1d / 120, ref heading)
            && feet == beforeClick, "no coasting when the user points at the pet");
        motion.Reset();
        feet = new Point(800, 360);
        for (int i = 0; i < 45; i++)
            motion.Follow(ref feet, new Point(800 + i % 2, 930), Screen, 200, 100, 1d / 120, ref heading);
        check(feet.Y > 360 && heading == -1, "near-vertical motion ignores horizontal noise");
    }

    private static void CheckDisplays(Action<bool, string> check)
    {
        var monitor = new Rectangle(-1920, -200, 1920, 1040);
        var motion = new PetMotion();
        var feet = new Point(600, 510);
        int heading = 1;
        bool moving = true, continuous = true;
        for (int i = 0; i < 500 && moving; i++)
        {
            Point prior = feet;
            moving = motion.Follow(ref feet, new Point(-1500, 400), monitor, 200, 100, 1d / 120, ref heading);
            continuous &= Math.Abs(prior.X - feet.X) <= 13 && prior.Y == feet.Y;
        }
        check(continuous && !moving && feet.X == -1338, "continuous travel across monitor boundaries");
        motion.Reset();
        feet = new Point(600, 510);
        moving = true;
        for (int i = 0; i < 500 && moving; i++)
            moving = motion.Follow(ref feet, new Point(-1, -199), monitor, 200, 100, 1d / 120, ref heading);
        check(!moving && feet.X <= -131 && feet.Y >= 20, "pet settles inside destination monitor at a corner");
    }
}
