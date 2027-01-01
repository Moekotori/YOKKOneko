namespace YokkoNeko.Core.Storyboards;

// Legacy osu! easing numbers. Reflect the in-curves to get out and in/out.
// Correct the exponential and elastic endpoints as in osu!framework.
internal static class StoryEasing
{
    public static double At(byte easing, double t)
    {
        if (t <= 0) return 0;
        if (t >= 1) return 1;
        if (easing == 0 || easing > 35) return t;
        if (easing == 35) return 1 - Math.Pow(1 - t, 11);
        if (easing is 26 or 27) return Elastic(t, easing == 26 ? .6 : 1.2);
        if (easing is 1 or 2) easing = (byte)(5 - easing);
        int id = easing > 25 ? easing - 2 : easing;
        int direction = id % 3;
        bool both = direction == 2;
        bool reverse = direction == 1 || both && t >= .5;
        double x = reverse ? 1 - t : t;
        if (both) x *= 2;
        double y = (id / 3) switch
        {
            1 => x * x,
            2 => x * x * x,
            3 => x * x * x * x,
            4 => x * x * x * x * x,
            5 => 1 - Math.Cos(Math.PI * .5 * x),
            6 => Math.Pow(2, 10 * (x - 1)) + (x - 1) / 1024,
            7 => 1 - Math.Sqrt(1 - x * x),
            8 => 1 - Elastic(1 - x, both ? .45 : .3),
            9 => x * x * (x + (x - 1) * 1.70158 * (both ? 1.525 : 1)),
            10 => 1 - Bounce(1 - x),
            _ => x
        };
        if (both) y *= .5;
        return reverse ? 1 - y : y;
    }

    private static double Elastic(double t, double period)
    {
        double omega = Math.Tau / period;
        return 1 - Math.Pow(2, -10 * t) * Math.Cos(t * omega) + t * Math.Cos(omega) / 1024;
    }

    private static double Bounce(double t)
    {
        double x = 2.75 * t;
        if (x < 1) return x * x;
        if (x < 2) return .75 + (x - 1.5) * (x - 1.5);
        if (x < 2.5) return .9375 + (x - 2.25) * (x - 2.25);
        return .984375 + (x - 2.625) * (x - 2.625);
    }
}
