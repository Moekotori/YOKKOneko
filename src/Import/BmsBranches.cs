namespace YokkoNeko.Import;

// Scan, playback and replay must pick the same variant of the chart. Keep the
// first random choice unless it was explicitly set by the author.
internal sealed class BmsBranches
{
    private readonly Stack<int> choices = [];
    private readonly Stack<(bool Parent, bool Matched)> conditions = [];
    private readonly Stack<(bool Parent, int Choice, bool Matched, bool Skipped)> switches = [];
    public bool Active { get; private set; } = true;

    public bool Consume(string key, string value)
    {
        int Number() => int.TryParse(value, out int n) ? n : 0;
        switch (key)
        {
            case "RANDOM" or "RONDAM": choices.Push(1); break;
            case "SETRANDOM": choices.Push(Number()); break;
            case "ENDRANDOM": choices.TryPop(out _); break;
            case "IF":
                bool selected = choices.TryPeek(out int choice) && Number() == choice;
                conditions.Push((Active, selected));
                Active &= selected;
                break;
            case "ELSEIF" or "ELSE" when conditions.TryPop(out var branch):
                bool match = key == "ELSE" || choices.TryPeek(out int target) && Number() == target;
                Active = branch.Parent && !branch.Matched && match;
                conditions.Push((branch.Parent, branch.Matched || match));
                break;
            case "ENDIF" or "END" when conditions.TryPop(out var parent):
                Active = parent.Parent;
                break;
            case "SWITCH" or "SETSWITCH":
                switches.Push((Active, key == "SWITCH" ? 1 : Number(), false, false));
                Active = false;
                break;
            case "CASE" or "DEF" when switches.TryPop(out var current):
                // A matched CASE falls through to every subsequent CASE, including DEF, until SKIP.
                current.Matched |= key == "DEF" || current.Choice == Number();
                Active = current.Parent && current.Matched && !current.Skipped;
                switches.Push(current);
                break;
            case "SKIP" when Active && switches.TryPop(out var stop):
                switches.Push((stop.Parent, stop.Choice, stop.Matched, true));
                Active = false;
                break;
            case "ENDSW" when switches.TryPop(out var done):
                Active = done.Parent;
                break;
            default: return false;
        }
        return true;
    }
}
