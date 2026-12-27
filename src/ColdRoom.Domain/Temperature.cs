namespace ColdRoom.Domain;

internal static class Temperature
{
    public static decimal Round(decimal value) => Math.Round(value, 1, MidpointRounding.AwayFromZero);
}
