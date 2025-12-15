using System.Text;
using System.Text.Json;
using CanTelemetry.Consumer.Hubs;
using CanTelemetry.Consumer.Models;
using Microsoft.AspNetCore.SignalR;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace CanTelemetry.Consumer.Services;

public class RabbitMqConsumer : BackgroundService
{
    private readonly ILogger<RabbitMqConsumer> _logger;
    private readonly ICanDecoderService _decoder;
    private readonly IHubContext<TelemetryHub> _hubContext;
    private readonly IConfiguration _configuration;
    
    private IConnection? _connection;
    private IChannel? _channel;
    
    private int _messageCount = 0;

    public RabbitMqConsumer(
        ILogger<RabbitMqConsumer> logger,
        ICanDecoderService decoder,
        IHubContext<TelemetryHub> hubContext,
        IConfiguration configuration)
    {
        _logger = logger;
        _decoder = decoder;
        _hubContext = hubContext;
        _configuration = configuration;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await StartConsumerAsync(stoppingToken);
                
                // Eger baglanti koparsa ve StartConsumerAsync donerse (ki normalde bekler), tekrar dene
                // Ancak AsyncConsumer kullanacagiz, connection logic burada olmali.
                // Donguyu bekletelim.
                await Task.Delay(5000, stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "RabbitMQ baglantisi sirasinda hata olustu. 5 saniye sonra tekrar denenecek.");
                await Task.Delay(5000, stoppingToken);
            }
        }
    }

    private async Task StartConsumerAsync(CancellationToken stoppingToken)
    {
        var hostName = _configuration["RabbitMQ:HostName"] ?? "localhost";
        var portStr = _configuration["RabbitMQ:Port"] ?? "5672";
        var userName = _configuration["RabbitMQ:UserName"] ?? "guest";
        var password = _configuration["RabbitMQ:Password"] ?? "guest";
        var queueName = _configuration["RabbitMQ:QueueName"] ?? "can.telemetry";

        int port = int.TryParse(portStr, out int p) ? p : 5672;

        var factory = new ConnectionFactory 
        { 
            HostName = hostName,
            Port = port,
            UserName = userName,
            Password = password
        };

        Console.WriteLine($"RabbitMQ'ya baglaniyor... Host: {hostName}:{port}, Queue: {queueName}");
        _logger.LogInformation($"RabbitMQ'ya baglaniyor... Host: {hostName}:{port}, Queue: {queueName}");
        
        // Baglantiyi olustur
        _connection = await factory.CreateConnectionAsync(stoppingToken);
        _channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);

        // Kuyrugun var oldugundan emin ol (Publisher olusturuyor ama garanti olsun)
        await _channel.QueueDeclareAsync(queue: queueName,
                                 durable: false,
                                 exclusive: false,
                                 autoDelete: false,
                                 arguments: null,
                                 cancellationToken: stoppingToken);

        Console.WriteLine($"RabbitMQ baglantisi saglandi. '{queueName}' kuyrugu dinleniyor.");
        _logger.LogInformation($"RabbitMQ baglantisi saglandi. '{queueName}' kuyrugu dinleniyor.");

        var consumer = new AsyncEventingBasicConsumer(_channel);
        
        consumer.ReceivedAsync += async (model, ea) =>
        {
            try 
            {
                var body = ea.Body.ToArray();
                var messageJson = Encoding.UTF8.GetString(body);
                
                // RawCanMessage olarak deserialize et
                var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                var rawMsg = JsonSerializer.Deserialize<RawCanMessage>(messageJson, options);

                if (rawMsg != null)
                {
                    // Decode et
                    var stats = _decoder.Decode(rawMsg);
                    
                    if (stats != null)
                    {
                        // SignalR ile gonder (Her mesaji gonderiyoruz)
                        await _hubContext.Clients.All.SendAsync("TelemetryUpdated", stats, cancellationToken: stoppingToken);
                        
                        // Console loglari kaldirildi. Sadece SignalR uzerinden veri akiyor.
                    }
                    // Tanimli olmayan mesajlari sessizce yoksay

                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Hata: {ex.Message}");
                _logger.LogError(ex, "Mesaj islenirken hata olustu.");
            }
        };

        await _channel.BasicConsumeAsync(queue: queueName,
                                 autoAck: true,
                                 consumer: consumer,
                                 cancellationToken: stoppingToken);

        // Baglanti kopana kadar veya iptal edilene kadar bekle
        
        var tcs = new TaskCompletionSource();
        _connection.ConnectionShutdownAsync += async (o, e) => 
        {
            Console.WriteLine("RabbitMQ baglantisi koptu.");
            _logger.LogWarning("RabbitMQ baglantisi koptu.");
            tcs.TrySetResult();
            await Task.CompletedTask;
        };

        using (stoppingToken.Register(() => tcs.TrySetResult()))
        {
            await tcs.Task;
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_channel != null) await _channel.CloseAsync(cancellationToken);
        if (_connection != null) await _connection.CloseAsync(cancellationToken);
        
        await base.StopAsync(cancellationToken);
    }
}
