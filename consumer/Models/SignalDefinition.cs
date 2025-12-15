using System.Text.Json.Serialization;

namespace CanTelemetry.Consumer.Models;

public class SignalDefinition
{
    [JsonPropertyName("MessageID")]
    public string MessageId { get; set; } = default!;

    [JsonPropertyName("MessageName")]
    public string MessageName { get; set; } = default!;

    public int ByteOffset { get; set; }
    public int BitOffset { get; set; }
    public string Name { get; set; } = default!;
    public string VariableType { get; set; } = default!; // "REAL", "BOOL"
    public int Length { get; set; }
    public double Scale { get; set; }
    public double Offset { get; set; }
}

