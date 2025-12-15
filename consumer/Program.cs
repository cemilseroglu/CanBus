using CanTelemetry.Consumer.Hubs;
using CanTelemetry.Consumer.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddOpenApi();

// SignalR servisini ekle
builder.Services.AddSignalR()
    .AddJsonProtocol(options => {
        options.PayloadSerializerOptions.PropertyNamingPolicy = null; // PascalCase kullan (JS tarafinda MessageId, Timestamp seklinde erisilecek)
    });

// Domain servislerini ekle
builder.Services.AddSingleton<ICanDecoderService, CanDecoderService>();

// RabbitMQ Consumer'i arka plan servisi olarak ekle
builder.Services.AddHostedService<RabbitMqConsumer>();

// CORS politikasi (Frontend entegrasyonu icin gerekli olabilir)
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll",
        builder => builder
            .AllowAnyMethod()
            .AllowAnyHeader()
            .SetIsOriginAllowed((host) => true)
            .AllowCredentials());
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

// Statik dosyalari (HTML, JS, CSS) sunmak icin
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseCors("AllowAll");

// SignalR Hub'i endpoint olarak eslestir
app.MapHub<TelemetryHub>("/telemetryHub");

// Ana sayfa icin fallback
app.MapFallbackToFile("index.html");

app.Run();
