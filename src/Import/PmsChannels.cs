namespace YokkoNeko.Import;

// Both 9-button conventions use 11–15. Standard PMS continues on the right deck,
// while the single-deck variant uses 18, 19, 16, 17 (including the old free zone).
internal struct PmsChannels
{
    private bool right, extended;

    public void Observe(int channel)
    {
        right |= channel >= 20;
        extended |= channel is >= 16 and <= 19;
        if (right && extended || channel >= 20 && channel is not (>= 22 and <= 25))
            throw new InvalidDataException("issue.pms.single");
    }

    public static int Lane(int channel) => channel switch
    {
        >= 11 and <= 15 => channel - 11,
        >= 22 and <= 25 => channel - 17,
        18 => 5, 19 => 6, 16 => 7, 17 => 8,
        _ => throw new InvalidDataException("issue.pms.lane")
    };
}
