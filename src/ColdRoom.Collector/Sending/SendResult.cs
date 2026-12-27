namespace ColdRoom.Collector.Sending;

/// <summary>What one send step did. Failed means the broker did not take the next reading.</summary>
public readonly record struct SendResult(int Sent, bool Failed);
