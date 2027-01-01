using System;
using System.Collections.Generic;
using System.Text;
using Godot;
using Settings = Godot.Collections.Dictionary;

namespace YokkoNeko.Gameplay;

// Parse once on edit. User text and metadata are literal label content, never
// BBCode or expressions. Unknown tokens survive intact for future versions.
public partial class HudText : Label
{
    private readonly record struct Part(string Literal, HudValue? Value);
    private readonly List<Part> parts = new();
    private readonly StringBuilder buffer = new(128);
    private string? source;
    private int[] last = [];
    private bool invalid;
    internal bool WantsPP { get; private set; }
    internal bool WantsCps { get; private set; }

    internal void Configure(Settings? settings)
    {
        string template = settings?.TryGetValue("template", out var value) == true
            ? value.AsString() : "";
        if (source == template) return;
        source = template;
        parts.Clear();
        WantsPP = WantsCps = false;
        int start = 0;
        for (int i = 0; i < template.Length; i++)
        {
            if (template[i] != '{') continue;
            int close = template.IndexOf('}', i + 1);
            if (close == -1) break;
            var name = template[(i + 1)..close];
            if (name.Equals("StarRating", StringComparison.OrdinalIgnoreCase)) name = "Stars";
            if (name.Equals("Length", StringComparison.OrdinalIgnoreCase)) name = "Duration";
            if (name.Length == 0 || !char.IsLetter(name[0]) ||
                !Enum.TryParse<HudValue>(name, true, out var token) ||
                !string.Equals(token.ToString(), name, StringComparison.OrdinalIgnoreCase)) continue;
            parts.Add(new(template[start..i], token));
            WantsPP |= token is HudValue.PP or HudValue.MaxPP;
            WantsCps |= token == HudValue.CPS;
            start = close + 1;
            i = close;
        }
        if (start < template.Length) parts.Add(new(template[start..], null));
        last = new int[parts.Count];
        invalid = true;
    }

    internal void Present(in HudValues values, bool reset)
    {
        bool dirty = invalid || reset;
        for (int i = 0; i < parts.Count; i++)
        {
            if (parts[i].Value is not { } field) continue;
            int current = values.Read(field);
            dirty |= last[i] != current;
            last[i] = current;
        }
        if (!dirty) return;
        invalid = false;
        buffer.Clear();
        for (int i = 0; i < parts.Count; i++)
        {
            buffer.Append(parts[i].Literal);
            if (parts[i].Value is { } field) buffer.Append(values.Format(field, last[i]));
        }
        Text = buffer.ToString();
    }
}
