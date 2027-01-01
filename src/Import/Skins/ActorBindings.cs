using System.Text.RegularExpressions;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Import.Skins;

internal sealed class ActorBindings(EtternaLayers layers)
{
    private static readonly Regex Live = new(@"\b(?:SetUpdateFunction(?:Interval)?|GetChild(?:ren)?|GetParent|GetSongBeat(?:Visible)?|GetSongPosition|GetCurMusicSeconds|GetMusicSeconds|GetTimeSinceStart|Get(?:Cur|Song)BPS|GetEffectDelta|GetSecsIntoEffect|UpdateCommand|JudgmentCommand|\w+MessageCommand)\b",
        RegexOptions.NonBacktracking);
    private readonly bool dynamicLoader = layers.Scripts.Any(s => Live.IsMatch(s));
    private readonly List<ActorScript> programs = [];
    private int slots, characters;

    public void Clear()
    {
        programs.Clear();
        slots = characters = 0;
    }

    public bool NeedsUpdates(string? code) => programs.Count < 48 && slots < 128 &&
        (code == null ? dynamicLoader : characters + code.Length <= 262144 && Live.IsMatch(code));

    public Sprite Attach(Sprite sprite, string? code, string button, string element, int lane, List<int[]> paths)
    {
        int first = slots;
        bool accepted = first + paths.Count <= 128 && programs.Count < 48;
        if (accepted)
        {
            programs.Add(new(code, button, element, lane, first, paths.ToArray()));
            slots += paths.Count;
            characters += code?.Length ?? 0;
        }
        Sprite Bind(Sprite value) => value.ScriptSlot is not < 0 ? value : value with
        {
            ScriptSlot = accepted ? first - value.ScriptSlot - 1 : null,
            Layers = value.Layers?.Select(Bind).ToArray()
        };
        return Bind(sprite);
    }

    public ScriptedActors? Snapshot() => programs.Count == 0 ? null :
        new(layers.Scripts.ToArray(), layers.Metrics, programs.ToArray(), slots);
}
