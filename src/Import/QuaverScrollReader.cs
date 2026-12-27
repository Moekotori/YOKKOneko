using YokkoNeko.Core;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using static YokkoNeko.Import.QuaverDocument;

namespace YokkoNeko.Import;

// Resolve only completed numeric values, pairs, lists and scroll groups. Never
// expand a YAML node graph. Copies count against the document's event limit.
internal sealed class QuaverScrollReader
{
    private readonly record struct Event(float At, float Multiplier);
    private Dictionary<AnchorName, object>? anchors;

    private void Remember(AnchorName name, object value) => (anchors ??= [])[name] = value;

    private T Resolve<T>(AnchorAlias alias) =>
        anchors != null && anchors.TryGetValue(alias.Value, out var value) && value is T resolved
            ? resolved : throw new InvalidDataException("issue.quaver.scroll");

    public string GroupName(IParser p)
    {
        if (p.TryConsume<AnchorAlias>(out var alias)) return Resolve<string>(alias);
        var field = p.Consume<Scalar>();
        if (!field.Anchor.IsEmpty) Remember(field.Anchor, field.Value);
        return field.Value;
    }

    public float Number(IParser p, bool velocity = false)
    {
        if (p.TryConsume<AnchorAlias>(out var alias)) return Resolve<float>(alias);
        var field = p.Consume<Scalar>();
        // A NaN velocity represents a stationary interval in Quaver.
        bool stopped = velocity && (field.Value.Equals(".nan", StringComparison.OrdinalIgnoreCase) ||
            field.Value.Equals("nan", StringComparison.OrdinalIgnoreCase));
        float value = stopped || field.Value.Length == 0 ? 0 : (float)ChartReader.Number(field.Value);
        if (!field.Anchor.IsEmpty) Remember(field.Anchor, value);
        return value;
    }

    public void ReadGroups(IParser p, Dictionary<string, Group> groups, ref int records, CancellationToken token)
    {
        p.Consume<MappingStart>();
        while (!p.TryConsume<MappingEnd>(out _))
        {
            token.ThrowIfCancellationRequested();
            string id = GroupName(p);
            if (groups.Count >= 4096 || groups.ContainsKey(id))
                throw new InvalidDataException("issue.quaver.groups");
            if (p.TryConsume<AnchorAlias>(out var alias))
            {
                groups.Add(id, Resolve<Group>(alias));
                continue;
            }
            if (!p.TryConsume<MappingStart>(out var map)) { p.SkipThisAndNestedEvents(); continue; }
            var group = new Group();
            while (!p.TryConsume<MappingEnd>(out _))
            {
                string key = p.Consume<Scalar>().Value;
                if (key is "ScrollVelocities" or "SliderVelocities" or "ScrollSpeedFactors")
                    ReadList(p, key, group, true, ref records, token);
                else if (key == "InitialScrollVelocity") group.Initial = Number(p, true);
                else p.SkipThisAndNestedEvents();
            }
            if (!map.Anchor.IsEmpty) Remember(map.Anchor, group);
            groups.Add(id, group);
        }
    }

    public void ReadList(IParser p, string section, Group group, bool playing, ref int records, CancellationToken token)
    {
        bool factor = section == "ScrollSpeedFactors";
        if (p.TryConsume<Scalar>(out var empty))
        {
            if (empty.Value is "" or "null" or "~") return;
            throw new InvalidDataException(Issue.With("issue.quaver.list", section));
        }
        if (p.TryConsume<AnchorAlias>(out var alias))
        {
            // Scans skip named groups, which can own aliases used by the root.
            if (!playing) return;
            var list = Resolve<List<Event>>(alias);
            if ((records += list.Count) > 750_000) throw new InvalidDataException("issue.quaver.events");
            foreach (var item in list)
            {
                token.ThrowIfCancellationRequested();
                Append(item);
            }
            return;
        }
        var anchor = p.Consume<SequenceStart>().Anchor;
        List<Event>? saved = !playing || anchor.IsEmpty ? null : [];
        while (!p.TryConsume<SequenceEnd>(out _))
        {
            token.ThrowIfCancellationRequested();
            if (++records > 750_000) throw new InvalidDataException("issue.quaver.events");
            if (!playing) { p.SkipThisAndNestedEvents(); continue; }
            var item = ReadEvent(p, factor);
            saved?.Add(item);
            Append(item);
        }
        if (saved != null) Remember(anchor, saved);

        void Append(Event item)
        {
            if (factor) group.Factors.Add(new(item.At, item.Multiplier));
            else group.Velocities.Add(new(item.At, item.Multiplier));
        }
    }

    private Event ReadEvent(IParser p, bool factor)
    {
        if (p.TryConsume<AnchorAlias>(out var alias)) return Resolve<Event>(alias);
        var anchor = p.Consume<MappingStart>().Anchor;
        float at = 0, multiplier = 0;
        while (!p.TryConsume<MappingEnd>(out _))
        {
            switch (p.Consume<Scalar>().Value)
            {
                case "StartTime": at = Number(p); break;
                case "Multiplier": multiplier = Number(p, !factor); break;
                default: p.SkipThisAndNestedEvents(); break;
            }
        }
        if (Math.Abs(at) > 100_000_000) throw new InvalidDataException("issue.quaver.timing");
        var item = new Event(at, multiplier);
        if (!anchor.IsEmpty) Remember(anchor, item);
        return item;
    }
}
