namespace ColdRoom.Collector.Sensors;

public interface ISensorReader
{
    Task<decimal> ReadAsync(int roomId, CancellationToken cancellationToken);
}
