namespace YokkoNeko.Core.Play;

internal readonly record struct DanCourse(double Centre, string Name)
{
    public static string Nearest(DanCourse[] courses, double value)
    {
        if (value < courses[0].Centre - (courses[1].Centre - courses[0].Centre) / 2)
            return "<" + courses[0].Name;
        for (int i = 1; i < courses.Length; i++)
            if (value < (courses[i - 1].Centre + courses[i].Centre) / 2)
                return courses[i - 1].Name;
        return value > courses[^1].Centre + (courses[^1].Centre - courses[^2].Centre) / 2
            ? courses[^1].Name + "+" : courses[^1].Name;
    }
}
