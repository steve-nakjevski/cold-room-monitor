namespace ColdRoom.Domain;

public static class AlarmRules
{
    public static readonly TimeSpan OutsideLimits = TimeSpan.FromMinutes(10);

    public static readonly TimeSpan Silence = TimeSpan.FromMinutes(5);
}
