using System;
using System.Threading;
using System.Threading.Tasks;
using YokkoNeko.Core.Play;
using YokkoNeko.Gameplay;
using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Bridge;

public partial class PauseSkins : ChartSkins
{
    private PlayBridge round = null!;
    private PlayField field = null!;
    private PlayChart? chart;

    public void BindRound(PlayBridge play, PlayField target) => (round, field) = (play, target);

    protected override void Run(Action<SkinTarget, CancellationToken> work, Action<string> done) =>
        round.DuringPause((session, _, token) =>
        {
            chart = session.Chart;
            work(chart, token);
            return Task.CompletedTask;
        }, done);

    public override void ReleasePreview()
    {
        chart = null;
        base.ReleasePreview();
    }

    protected override void Apply(RoundSkinPreview next, float cut, SkinLayout layout, bool changeSounds)
    {
        var paused = chart ?? throw new InvalidOperationException("issue.skin.pause");
        StageClearance? clearance = null;
        round.DuringPause(async (session, files, token) =>
        {
            if (!ReferenceEquals(paused, session.Chart)) throw new InvalidOperationException("issue.skin.changed");
            clearance = StageClearance.Measure(next.Skin, layout, token);
            Skins.ApplyRound(next, cut, layout, token);
            if (changeSounds)
                await session.PrepareSoundsAsync(Skins, next.Skin, token, files.SamplePaths,
                    files.MusicRendered).ConfigureAwait(false);
        }, error =>
        {
            if (error.Length == 0)
            {
                field.PrepareSkin(next.Skin, cut, layout, clearance);
                round.Storyboard?.BindSkin(paused.Storyboard, field.Textures, next.Skin?.ImageNames);
            }
            AppliedResult(error);
        });
    }
}
