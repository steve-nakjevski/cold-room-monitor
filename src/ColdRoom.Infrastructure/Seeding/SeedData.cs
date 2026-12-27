namespace ColdRoom.Infrastructure.Seeding;

public sealed record SeedRoom(int Id, string Name, decimal LowestAllowed, decimal HighestAllowed);

/// <summary>
/// The invented warehouse for the demo. The limits leave room for the simulated sensors
/// of the collector, so a normal run raises no alarm.
/// </summary>
public static class SeedData
{
    // Public on purpose. It is why seeding is refused outside Development and Demo.
    public const string DemoPassword = "ColdRoom-demo-1";

    public static IReadOnlyList<SeedRoom> Rooms { get; } =
    [
        new(1, "Dairy", 2.0m, 6.0m),
        new(2, "Meat", 1.0m, 5.0m),
        new(3, "Cheese", 3.0m, 8.0m),
        new(4, "Fish", -1.0m, 3.0m),
        new(5, "Poultry", -1.0m, 2.0m),
        new(6, "Fruit", 5.0m, 9.0m),
        new(7, "Vegetables", 8.0m, 12.0m),
        new(8, "Bananas", 10.0m, 14.0m),
        new(9, "Frozen vegetables", -23.0m, -18.0m),
        new(10, "Frozen meat", -25.0m, -18.0m),
        new(11, "Ice cream", -22.0m, -18.0m),
        new(12, "Frozen fish", -27.0m, -21.0m),
    ];

    public static IReadOnlyList<string> UserEmails { get; } = ["maria@example.com", "jonas@example.com"];
}
