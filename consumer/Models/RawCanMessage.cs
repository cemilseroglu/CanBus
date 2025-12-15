namespace CanTelemetry.Consumer.Models;

public class RawCanMessage
{
    public string Id { get; set; } = default!; // "0x437"
    public string Data { get; set; } = default!; // "0000307530750000"
    public double Timestamp { get; set; } // 1759864121.93...
}

