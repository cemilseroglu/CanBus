using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using RabbitMQ.Client;

namespace CanTelemetry.Publisher;

public class Program
{
    // Veri modeli
    public class CanMessage
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("data")]
        public string Data { get; set; } = string.Empty;

        [JsonPropertyName("timestamp")]
        public double Timestamp { get; set; }
    }

    public static async Task Main(string[] args)
    {
        Console.WriteLine("CanTelemetry Publisher Baslatiliyor...");

        // 1. JSON dosyasını oku
        // Proje dizininden bir üst dizine çıkıp can.json'ı bulmaya çalışıyoruz
        // veya derlenmiş dizine kopyalanmasını bekliyoruz.
        // Garanti olsun diye varsayılan olarak working directory'de arayalım, 
        // bulamazsak parent dizinlere bakalım.
        string jsonPath = "can.json";
        if (!File.Exists(jsonPath))
        {
            // Debug/Release klasöründen bir kaç seviye yukarıda olabilir
            string candidate = Path.Combine("..", "..", "..", "..", "can.json");
            if (File.Exists(candidate)) jsonPath = candidate;
            else 
            {
                 // Direkt solution root'ta olabilir (Console App çalıştırıldığında cwd genelde proje dizini olur)
                 candidate = Path.Combine("..", "can.json");
                 if (File.Exists(candidate)) jsonPath = candidate;
            }
        }

        if (!File.Exists(jsonPath))
        {
            Console.Error.WriteLine($"HATA: can.json dosyasi bulunamadi! Aranan yol: {Path.GetFullPath(jsonPath)}");
            return;
        }

        Console.WriteLine($"Dosya okunuyor: {jsonPath}");
        var jsonContent = await File.ReadAllTextAsync(jsonPath);
        
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var messages = JsonSerializer.Deserialize<List<CanMessage>>(jsonContent, options);

        if (messages == null || messages.Count == 0)
        {
            Console.WriteLine("Dosya bos veya hatali format.");
            return;
        }

        Console.WriteLine($"{messages.Count} adet mesaj bulundu. RabbitMQ'ya gonderiliyor...");

        // 2. RabbitMQ Bağlantısı
        string hostName = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "localhost";
        var factory = new ConnectionFactory { HostName = hostName };
        Console.WriteLine($"RabbitMQ Host: {hostName}");
        
        // RabbitMQ 7.0+ asenkron çalışır
        try 
        {
            IConnection connection = null;
            // Retry Loop
            while (connection == null)
            {
                try 
                {
                    connection = await factory.CreateConnectionAsync();
                    Console.WriteLine("Baglanti basarili!");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"RabbitMQ'ya baglanilamadi ({ex.Message}), 3 saniye sonra tekrar deneniyor...");
                    await Task.Delay(3000);
                }
            }

            using var activeConnection = connection;
            using var channel = await activeConnection.CreateChannelAsync();


            // 3. Exchange ve Queue Tanımları
            // Exchange: can.exchange (direct)
            await channel.ExchangeDeclareAsync(exchange: "can.exchange", type: ExchangeType.Direct);

            // Queue: can.telemetry
            await channel.QueueDeclareAsync(queue: "can.telemetry",
                                     durable: false,
                                     exclusive: false,
                                     autoDelete: false,
                                     arguments: null);

            // Binding: can.raw
            await channel.QueueBindAsync(queue: "can.telemetry",
                                  exchange: "can.exchange",
                                  routingKey: "can.raw");

            while (true)
            {
                foreach (var msg in messages)
                {
                    // Veri doğrulama: Data alanı 16 karakter (8 byte hex) olmalı
                    if (msg.Data.Length != 16)
                    {
                        Console.WriteLine($"[UYARI] Gecersiz veri uzunlugu, atlaniyor. ID: {msg.Id}, Data: {msg.Data}");
                        continue;
                    }

                    // Mesajı JSON olarak hazırla
                    var messageBody = JsonSerializer.Serialize(msg);
                    var body = Encoding.UTF8.GetBytes(messageBody);

                    // Publish
                    await channel.BasicPublishAsync(exchange: "can.exchange",
                                         routingKey: "can.raw",
                                         mandatory: false,
                                         body: body);

                    Console.WriteLine($"[Gonderildi] ID: {msg.Id}, TS: {msg.Timestamp}");
                    
                    // Gerçek zamanlı akışı simüle etmek için bekleme
                    await Task.Delay(100); 
                }
                Console.WriteLine("Dosya sonuna gelindi, basa donuluyor...");
                await Task.Delay(1000);
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"RabbitMQ Hatasi: {ex.Message}");
            Console.WriteLine("RabbitMQ konteynerinin calistigindan emin olun (docker ps).");
        }

        Console.WriteLine("Tum mesajlar islendi. Cikmak icin bir tusa basin.");
        // Console.ReadKey(); // Otomatik kapanmaması için, ama testlerde engel olabilir.
    }
}
