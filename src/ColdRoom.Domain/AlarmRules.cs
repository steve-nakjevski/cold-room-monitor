namespace ColdRoom.Domain;

public static class AlarmRules
{
    public static readonly TimeSpan OutsideLimits = TimeSpan.FromMinutes(10);

    public static readonly TimeSpan Silence = TimeSpan.FromMinutes(5);

    // A sensor clock may run this far ahead of the server before a reading is refused.
    public static readonly TimeSpan AllowedAhead = TimeSpan.FromMinutes(1);
}
