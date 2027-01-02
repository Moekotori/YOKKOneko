using YokkoNeko.Core.Skins;
using YokkoNeko.Runtime.Skins;
using static YokkoNeko.Windows.Watari.SkinArt;

namespace YokkoNeko.Windows.Watari;

// The game lays skins out at 480 high. Watari uses a 768-high stage, measured
// with notes falling down and the contact point at the lower edge of a tap.
internal sealed class SkinProjection(PreparedSkin skin, SkinLayout display, ConversionHost host)
{
    private const float Unit = 768f / 480;
    private readonly SkinMode mode = skin.Mode;
    private readonly SkinArt art = new(skin, host);

    public object Build(SkinInfo info, IReadOnlyDictionary<string, byte[]>? sounds)
    {
        var hud = mode.Hud;
        var stage = mode.Stage;
        var gauge = hud?.Gauge;
        var extras = new Dictionary<string, Picture>();
        if (art.First(gauge?.Back) is { } back) extras["health-background"] = back;
        if (art.First(gauge?.Fill) is { } fill) extras["health-foreground"] = fill;
        string game = stage != null ? "quaver" : mode.Centered ? "etterna" : "osu";
        return new
        {
            game, info.Name, author = info.Format == "YOKKO" ? "YOKKO" : info.Author,
            layout = Layout(), cursorCentred = true, extras,
            ratings = (mode.Ratings ?? []).Select((s, i) => Rating(s, i)).ToArray(),
            combo = Digits(hud?.Combo, stage != null ? hud?.OverlayScale ?? 1 : 1),
            score = Digits(hud?.Score, hud?.Counters?.ScoreScale ?? .96f),
            sounds = sounds != null ? Sounds(sounds) : []
        };
    }

    private object? Rating(Sprite? sprite, int rank)
    {
        if (art.Frames(sprite) is not { } strip) return null;
        float height = mode.Hud?.Counters is { } scale ? scale.RatingHeight * Unit :
            strip.First().Units() * (rank == 5 ? 1 : .7f);
        return new { strip, height };
    }

    private object? Digits(DigitFont? font, float scale)
    {
        if (font == null) return null;
        var glyphs = new Dictionary<string, object>();
        for (int i = 0; i < Math.Min(12, font.Glyphs.Length); i++)
        {
            if (art.First(font.Glyphs[i]) is not { } image) continue;
            string key = i switch { 10 => "dot", 11 => "percent", _ => i.ToString() };
            glyphs[key] = new { art = image, height = image.Units() * scale };
        }
        return glyphs.ContainsKey("0") ? new { glyphs, overlap = font.Overlap * scale } : null;
    }

    private IEnumerable<object> Sounds(IReadOnlyDictionary<string, byte[]> sounds)
    {
        foreach (var (name, bytes) in sounds)
        {
            var parts = Path.GetFileNameWithoutExtension(name).Split('-');
            string? sound = parts[^1] switch
            {
                "hitnormal" => "hit", "hitclap" => "clap", "hitfinish" => "finish",
                "hitwhistle" => "whistle", "combobreak" => "miss", _ => null
            };
            if (sound != null) yield return new { set = parts.Length == 1 ? "normal" : parts[0], sound,
                id = host.Store(bytes), extension = Path.GetExtension(name)[1..] };
        }
    }

    private object Layout()
    {
        var lanes = mode.Lanes;
        var stage = mode.Stage;
        float width = lanes.Sum(l => l.Width + l.Gap) - lanes[^1].Gap;
        float noteBase = (mode.HeightScale > 0 ? mode.HeightScale : lanes.Min(l => l.Width)) * Unit;
        var firstKey = art.First(display.KeyImage(mode, 0, false));
        float keyHeight = (firstKey?.Aspect() ?? 0) * lanes[0].Width * Unit;
        float contact = mode.HitPosition * Unit;
        float hit = contact;
        if (mode.Centered && art.First(lanes[0].Tap ?? lanes[0].Head) is { } note)
            hit += noteBase * note.Aspect() / 2;
        if (stage != null && firstKey != null)
            hit = 768 + (stage.HitOffset - stage.ReceptorInset) * Unit - keyHeight;
        float centre = stage?.OffsetX * Unit ?? (mode.ColumnStart + width / 2) * Unit - 768 * 8f / 9 ?? 0;
        var mask = art.First(stage?.Mask);
        var hint = art.First(mode.Hint ?? (stage == null || display.Variant == SkinLayout.HideStageCover ? null : mode.Bottom));
        var light = art.First(mode.StageLight);
        float lightHeight = stage == null ? light?.Units() ?? 0 :
            (light?.Aspect() ?? 0) * lanes[0].Width * Unit * stage.LightScale;
        float hintHeight = stage == null ? (hint?.Units() ?? 0) * 1.44225f :
            (hint?.Aspect() ?? 0) * (width + 2 * stage.Padding) * Unit;
        var tap = art.Frames(lanes[0].Flash, trigger: ActorEvent.W1);
        var hold = art.Frames(lanes[0].Glow, trigger: ActorEvent.Holding);
        // The mania importer has already applied the skin's native scroll direction.
        // Return to Watari's down-facing space before each writer applies its own flips.
        bool flipNotes = mode.UpsideDown && lanes.Any(l => l.Tap?.Flip == true);
        if (mode.UpsideDown)
        {
            hint = hint?.Flipped();
            light = light?.Flipped();
            tap = tap?.Flipped();
            hold = hold?.Flipped();
        }
        object? Side(Sprite? sprite) => art.First(sprite) is { } image
            ? new { art = image, width = stage != null ? 768 / image.Aspect() : (float)image.Width / image.Density } : null;
        return new
        {
            mode.Keys, centre = display.Center ? 0 : centre, hitY = Math.Clamp(hit, 0, 768), noteBase,
            scroll = mode.UpsideDown ? "up" : "down", receptorsOnTop = !mode.KeysUnderNotes,
            flipNotes, flipTails = true, bodyRepeats = lanes.Any(l => l.BodyStyle != 0),
            comboY = (mode.Hud?.ComboPosition ?? 111) * Unit, judgementY = mode.ScorePosition * Unit,
            barLine = Rgba(mode.BarHeight > 0 ? mode.BarColor : 0),
            lines = mode.Lines == null ? null : new { widths = mode.Lines.Select(x => x * .74f), colour = Rgba(mode.LineColor) },
            backdrop = mask == null ? null : new { art = mask, alpha = (lanes[0].Color & 255) / 255f },
            left = Side(mode.Left), right = Side(mode.Right), padding = (stage?.Padding ?? 0) * Unit,
            hint = hint == null ? null : new { art = hint, height = hintHeight, y = stage == null ? 0 : -hintHeight / 2 },
            hitLine = mode.JudgementLine ? Rgba(mode.JudgementColor) : null,
            light = light == null ? null : new { art = light, height = lightHeight, bottom = stage == null ?
                mode.LightPosition * Unit : hit - (stage.HitOffset + stage.LightOffset) * Unit },
            tap, hold, glow = new { x = (stage?.EffectX ?? 0) * Unit, y = stage == null ? 0 :
                768 - stage.ReceptorInset * Unit - keyHeight / 2 + stage.EffectY * Unit - hit },
            columns = lanes.Select((lane, i) => Column(lane, i, contact, tap, hold, flipNotes)).ToArray()
        };
    }

    private object Column(SkinLane lane, int i, float contact, Strip? tap, Strip? hold, bool flipNotes)
    {
        float width = lane.Width * Unit;
        var stage = mode.Stage;
        var notes = art.Notes(lane.Tap ?? lane.Head, []);
        if (notes.Length == 0) throw new InvalidDataException("issue.skin.export_notes");
        var body = art.Frames(lane.Body ?? lane.ActiveBody) ??
            Strip.Still(new("hold", 128, 4, Shape: "fill", Colour: Rgba(0xccccccbb)));
        var idle = art.First(display.KeyImage(mode, i, false));
        var pressed = art.First(display.KeyImage(mode, i, true), true);
        object Key(Picture? key, bool down)
        {
            var image = key ?? new Picture(down ? "pressed" : "key", 128, 46, Shape: "fill",
                Colour: Rgba(down ? 0xbbedffff : 0x35466cff));
            float height = stage != null ? width * (idle ?? image).Aspect() :
                mode.Centered || key == null ? image.Aspect() * width : image.Units();
            float bottom = stage != null ? 768 - stage.ReceptorInset * Unit :
                mode.Centered ? contact + height / 2 : key == null ? Math.Min(768, contact + height) : 768;
            if (mode.UpsideDown) image = image.Flipped();
            return new { art = image, height, bottom };
        }
        float Scale(Strip? effect, float scale, float customWidth) => effect == null ? 0 :
            (stage != null ? scale * (768f / 1080) : (customWidth > 0 ? customWidth : lane.Width) / 30)
            / effect.First().Density;
        var tile = body.First();
        var tail = stage?.HideTail == true ? null : art.First(lane.Tail ?? lane.ActiveTail);
        if (mode.Centered) tail = tail?.CenterIn(notes[0].First());
        if (mode.UpsideDown) tail = tail?.Flipped();
        var heads = art.Notes(lane.Head, notes);
        if (flipNotes)
        {
            notes = notes.Select(s => s.Flipped()).ToArray();
            heads = heads.Select(s => s.Flipped()).ToArray();
            body = body.Flipped();
        }
        return new
        {
            width, gap = i == mode.Keys - 1 ? 0 : lane.Gap * Unit, note = notes,
            head = heads, body,
            bodyHeight = lane.BodyStyle != 0 && tile.Height > tile.Width * 8 && tile.Width > 1 ? (int?)32800 : null,
            tail, halfTail = mode.Centered,
            receptor = Key(idle, false), pressed = Key(pressed ?? idle, true),
            tapScale = Scale(tap, stage?.FlashScale ?? 1, lane.FlashWidth),
            holdScale = Scale(hold, stage?.GlowScale ?? 1, lane.GlowWidth),
            background = Rgba(lane.Color), light = mode.SolidLanes ? null : Rgba(lane.LightColor)
        };
    }
}
