using YokkoNeko.Core.Mods;

namespace YokkoNeko.Runtime.Play;

public enum TargetSource { None, Personal, Challenge, Dan }

public readonly record struct TrainingTarget(TargetSource Source, double Accuracy, bool Invalid = false)
{
    public bool Active => Source != TargetSource.None;

    internal static TrainingTarget Resolve(PlaySession session)
    {
        if (session.HasRecordedInput) return default;
        if (session.Dan is { } dan)
            return new(TargetSource.Dan, dan.Challenge.Rules.ClearAccuracy(dan.Challenge.Prerequisite),
                dan.Disqualified);
        if (session.Mods.Contains(ManiaModId.AccuracyChallenge))
            return new(TargetSource.Challenge, session.Mods.AccuracyChallengeMinimum);
        if (!session.IsPractice && session.Plan.PersonalTarget is > 0 and <= 1)
            return new(TargetSource.Personal, session.Plan.PersonalTarget.Value);
        return default;
    }
}
