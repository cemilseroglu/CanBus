using System.Reflection;
using System.Text.Json;
using CanTelemetry.Consumer.Models;

namespace CanTelemetry.Consumer.Services;

public interface ICanDecoderService
{
    VehicleStatsDto? Decode(RawCanMessage message);
}

public class CanDecoderService : ICanDecoderService
{
    private readonly List<SignalDefinition> _signalDefinitions;
    private readonly ILogger<CanDecoderService> _logger;

    public CanDecoderService(ILogger<CanDecoderService> logger)
    {
        _logger = logger;
        _signalDefinitions = LoadSignalDefinitions();
    }

    private List<SignalDefinition> LoadSignalDefinitions()
    {
        var possiblePaths = new[]
        {
            "signals.json",
            "../signals.json",
            "../../signals.json", 
            Path.Combine(AppContext.BaseDirectory, "signals.json")
        };

        foreach (var path in possiblePaths)
        {
            if (File.Exists(path))
            {
                try 
                {
                    var json = File.ReadAllText(path);
                    var signals = JsonSerializer.Deserialize<List<SignalDefinition>>(json);
                    _logger.LogInformation("Signals definitions loaded from {Path}. Count: {Count}", path, signals?.Count ?? 0);
                    return signals ?? new List<SignalDefinition>();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error reading signals.json from {Path}", path);
                }
            }
        }

        _logger.LogWarning("signals.json not found in any common location. Decoding will not work.");
        return new List<SignalDefinition>();
    }

    public VehicleStatsDto? Decode(RawCanMessage message)
    {
        // Hex string to byte array
        byte[] data;
        try
        {
            data = HexStringToByteArray(message.Data);
        }
        catch
        {
            return null;
        }

        // Ilgili mesaj ID'sine ait sinyalleri bul
        // JSON'da ID'ler "0x4C2" seklinde, gelen mesaj da "0x4C2" (case insensitive check)
        var signals = _signalDefinitions
            .Where(s => string.Equals(s.MessageId, message.Id, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (signals.Count == 0)
        {
            // Tanimli sinyal yoksa null donelim (veya bos dto)
            return null;
        }

        var dto = new VehicleStatsDto
        {
            MessageId = message.Id,
            Timestamp = message.Timestamp
        };

        // Little Endian Decoding (Intel)
        // Tum veriyi 64-bit ulong'a cevirip bitwise islemler yapmak en kolayi (standart CAN <= 8 byte icin)
        ulong rawContainer = 0;
        for (int i = 0; i < data.Length && i < 8; i++)
        {
            rawContainer |= (ulong)data[i] << (i * 8);
        }

        foreach (var signal in signals)
        {
            // Raw degeri hesapla
            // StartBit = ByteOffset * 8 + BitOffset
            int startBit = (signal.ByteOffset * 8) + signal.BitOffset;
            
            // Verilen uzunluk kadar maske olustur (Orn: 2 bit icin 11 -> 0x3)
            ulong mask = (1UL << signal.Length) - 1;
            
            // Kaydir ve maskele
            ulong rawValue = (rawContainer >> startBit) & mask;

            // Scale ve Offset uygula
            double physValue = (rawValue * signal.Scale) + signal.Offset;

            // Dictionary'e ekle
            dto.Signals[signal.Name] = physValue;

            // Reflection ile DTO property'lerini doldurmayi dene (Geriye donuk uyumluluk icin)
            // JSON Name: X_Spd_TCU -> DTO Property: SpeedTcu
            // Basit bir map mantigi: "X_", "S_", "C_" kaldir, "_" kaldir, lowercase yap karsilastir.
            TryMapToProperty(dto, signal.Name, physValue);
        }

        return dto;
    }

    private void TryMapToProperty(VehicleStatsDto dto, string signalName, double value)
    {
        // Ornek: "X_Spd_TCU" -> "SpdTCU" -> Match "SpeedTcu" ? Zor.
        // Manuel mapping tablosu daha saglikli olurdu ama generic isteniyor.
        // O yuzden sadece cok belirgin olanlari veya direkt isim eslesmelerini deneyelim.
        // Mevcut kodda: X_SOC -> Soc, X_SOH -> Soh.
        
        string normalizedSignal = signalName.Replace("_", "").Replace("X", "").Replace("S", "").Replace("C", "");
        // "SpdTCU", "SOC", "SOH", "Accl", "ConsuAvg"
        
        // Property isimleri: SpeedTcu, SpeedEbs, Soc, Soh, AccI, ConsuAvg
        
        var properties = typeof(VehicleStatsDto).GetProperties(BindingFlags.Public | BindingFlags.Instance);
        
        foreach (var prop in properties)
        {
            // Basit heuristic: 
            // Signal "SOC" == Prop "Soc" (Case insensitive) -> Match
            // Signal "SpdTCU" contains "Speed" degil.
            
            // Ozel durumlar icin hardcoded map (baska care yok reflection ile tam tutturmak zor)
            if (signalName == "X_Spd_TCU" && prop.Name == "SpeedTcu") { prop.SetValue(dto, value); return; }
            if (signalName == "X_Spd_EBS" && prop.Name == "SpeedEbs") { prop.SetValue(dto, value); return; }
            if (signalName == "X_SOC" && prop.Name == "Soc") { prop.SetValue(dto, Convert.ToDouble(value)); return; }
            if (signalName == "X_SOH" && prop.Name == "Soh") { prop.SetValue(dto, Convert.ToDouble(value)); return; }
            if (signalName == "X_Accl" && prop.Name == "AccI") { prop.SetValue(dto, value); return; }
            if (signalName == "X_Cosu_Avg" && prop.Name == "ConsuAvg") { prop.SetValue(dto, value); return; }
            
            // Sarj verileri icin property yoksa Dictionary kullanilacak zaten.
        }
    }

    private static byte[] HexStringToByteArray(string hex)
    {
        if (string.IsNullOrEmpty(hex)) return Array.Empty<byte>();
        
        if (hex.Length % 2 != 0) throw new ArgumentException("Hex string must have an even length");

        byte[] bytes = new byte[hex.Length / 2];
        for (int i = 0; i < hex.Length; i += 2)
        {
            bytes[i / 2] = Convert.ToByte(hex.Substring(i, 2), 16);
        }
        return bytes;
    }
}
