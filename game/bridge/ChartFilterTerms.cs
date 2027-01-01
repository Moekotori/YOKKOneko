using Godot;
using Godot.Collections;
using YokkoNeko.Library.Selection;

namespace YokkoNeko.Bridge;

// The toolbar, F3 and the isolated picker preview share the library parser.
public partial class ChartFilterTerms : RefCounted
{
    public Dictionary Read(string query)
    {
        var flags = new Dictionary();
        foreach (var (field, value) in RatedSongQuery.Flags(query)) flags[field] = value;
        return flags;
    }

    public string Edit(string query, string field, int state) => RatedSongQuery.WithFlag(query, field, state);
    public string Clear(string query) => RatedSongQuery.ClearFlags(query);
}
