using System;
using System.Globalization;
using Godot;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

// The root label is the first gap. All other rows live in the same HUD
// widget, so existing position, scale and visibility choices apply together.
public partial class ScoreDifference : Label
{
    private static readonly Color ahead = new("70f2dd"), behind = new("ff93a9"), self = new("fff0c4");
    private readonly Label[] names = new Label[RivalBoard.Capacity], points = new Label[RivalBoard.Capacity];
    private readonly RivalBoard.Standing[] previous = new RivalBoard.Standing[RivalBoard.Capacity];
    private readonly string[] players = new string[RivalBoard.Capacity];
    private RivalBoard? board;
    private Label skipped = null!;
    private int playerScore;

    public override void _Ready()
    {
        VisibilityChanged += OnVisibilityChanged;
        var font = GetThemeFont("font");
        var outline = GetThemeColor("font_outline_color");
        for (int i = 0; i < names.Length; i++)
        {
            names[i] = Make(i, true);
            points[i] = i == 0 ? this : Make(i, false);
        }

        skipped = Make(0, true);
        skipped.Size = new(Size.X, 34);
        skipped.AddThemeFontSizeOverride("font_size", 18);
        skipped.SelfModulate = behind;

        Label Make(int index, bool title)
        {
            Label field = new()
            {
                Position = new(title ? 0 : 174, index * 34), Size = new(title ? 176 : Size.X - 174, 34),
                MouseFilter = MouseFilterEnum.Ignore, HorizontalAlignment = title ? HorizontalAlignment.Left : HorizontalAlignment.Right,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                AutoTranslateMode = AutoTranslateModeEnum.Disabled, Visible = false
            };
            field.AddThemeColorOverride("font_outline_color", outline);
            field.AddThemeConstantOverride("outline_size", 5);
            field.AddThemeFontSizeOverride("font_size", title ? 21 : 23);
            if (!title) field.AddThemeFontOverride("font", font);
            AddChild(field);
            return field;
        }
    }

    private void OnVisibilityChanged()
    {
        // The field is kept alive between songs. Let completed timelines go.
        if (!IsVisibleInTree()) board = null;
    }

    private void Reset(RivalBoard opponents)
    {
        board = opponents;
        playerScore = -1;
        players[0] = Tr("race.you");
        for (int i = 1; i < players.Length; i++)
        {
            bool present = i < opponents.Count;
            points[i].Visible = names[i].Visible = present;
            if (!present) continue;
            var rival = opponents[i];
            players[i] = rival.Kind switch
            {
                RivalKind.Best => "PB", RivalKind.Last => Tr("race.last"),
                RivalKind.BestAndLast => "PB · " + Tr("race.last"),
                _ => string.IsNullOrWhiteSpace(rival.Name) ? Tr("race.guest") :
                    rival.Name.Replace('\n', ' ').Replace('\r', ' ').Trim()
            };
        }
        names[0].Visible = opponents.Count > 1;
        skipped.Visible = opponents.GuestUnavailable;
        if (skipped.Visible)
        {
            skipped.Position = new(0, opponents.Count == 1 ? 0 : opponents.Count * 34);
            skipped.Text = Tr("race.skipped");
        }
    }

    internal void Present(PlayFrame frame, RivalBoard? opponents)
    {
        if (opponents == null || frame.JudgementTimeMs < 0 ||
            opponents.Count == 1 && !opponents.GuestUnavailable)
        {
            if (Visible) Hide();
            return;
        }
        if (!Visible) Show();
        if (board != opponents)
        {
            Reset(opponents);
            if (opponents.Count == 1) Text = "";
        }
        if (opponents.Count == 1) return;
        Span<RivalBoard.Standing> rows = stackalloc RivalBoard.Standing[RivalBoard.Capacity];
        opponents.Rank(frame.JudgementTimeMs, frame.Score, rows);
        UpdateRows(rows[..opponents.Count], frame.Score);
    }

    private void UpdateRows(ReadOnlySpan<RivalBoard.Standing> rows, int score)
    {
        for (int i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            if (playerScore == score && previous[i] == row) continue;
            bool own = row.Slot == 0;
            if (playerScore < 0 || previous[i].Rank != row.Rank || previous[i].Slot != row.Slot)
            {
                names[i].Text = $"#{row.Rank}    {players[row.Slot]}";
                names[i].SelfModulate = own ? self : Colors.White;
            }
            int delta = score - row.Score;
            points[i].SelfModulate = own ? self : delta == 0 ? Colors.White : delta > 0 ? ahead : behind;
            points[i].Text = own ? score.ToString("N0", CultureInfo.InvariantCulture)
                : delta.ToString("+#,0;-#,0;±0", CultureInfo.InvariantCulture);
            previous[i] = row;
        }
        playerScore = score;
    }

    internal void Sample()
    {
        Reset(new([new(RivalKind.Best, new()), new(RivalKind.Last, new()), new(RivalKind.Guest, new(), "Haru")]));
        UpdateRows([new(1, 1, 759100), new(0, 2, 756320), new(3, 3, 743640), new(2, 4, 710920)], 756320);
    }
}
