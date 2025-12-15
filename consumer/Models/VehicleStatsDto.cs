namespace CanTelemetry.Consumer.Models;

public class VehicleStatsDto
{
    public string MessageId { get; set; } = default!;
    public double Timestamp { get; set; }

    // Generik cozum: Tum sinyaller burada tutulur
    public Dictionary<string, object> Signals { get; set; } = new();

    // Geriye donuk uyumluluk veya kolay erisim icin eski property'ler (Opsiyonel: Generic decoder bunlari doldurmayabilir)
    public double SpeedTcu { get; set; }
    public double SpeedEbs { get; set; }
    public double Soc { get; set; }
    public double Soh { get; set; }
    public double AccI { get; set; }
    public double ConsuAvg { get; set; }
}
