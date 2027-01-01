namespace YokkoNeko.Runtime.Online;

// Only the lane view is shared. No screen capture, paths, song files or device keys.
public sealed record LiveRequest(string Action, string Code = "", string Title = "", LiveFrame? Frame = null);
public sealed record LiveFrame(int Keys, int Time, int End, int Score, double Accuracy, int Combo,
    int Down, double Rate, int[] Notes, int[] Hits);
public sealed record LiveReply(string Code, string Player, string Title, LiveFrame? Frame, long Sequence);
