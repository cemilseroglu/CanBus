# CanTelemetry - CAN Bus Veri İzleme ve Görselleştirme

Bu proje, bir araçtan (simüle edilmiş) gelen CAN Bus verilerini (Hız, SOC, Şarj Durumu vb.) RabbitMQ üzerinden alıp işleyen ve gerçek zamanlı bir Web Dashboard üzerinde görselleştiren bir sistemdir.

## Proje Bileşenleri

1.  **Publisher (Simülatör):** `can.json` dosyasındaki örnek verileri okuyup RabbitMQ kuyruğuna basar. Dockerize edilmiştir.
2.  **RabbitMQ:** Mesaj kuyruk sistemi. Docker üzerinde çalışır.
3.  **Consumer (Backend & Dashboard):** Kuyruktan veriyi okur, `signals.json` tanımlarına göre decode eder ve SignalR ile Web Arayüzüne basar. .NET 9.0 üzerinde çalışır.

## Gereksinimler

*   Docker Desktop
*   .NET 9.0 SDK

## Kurulum ve Çalıştırma

### Adım 1: RabbitMQ ve Publisher'ı Başlatma

Projenin `publisher` klasöründe bulunan `docker-compose.yml` dosyasını kullanarak servisleri ayağa kaldırın. Bu işlem RabbitMQ sunucusunu ve veri basan Publisher uygulamasını başlatır.

```bash
cd publisher
docker-compose up -d --build
```

Bu komut:
*   RabbitMQ'yu `localhost:5672` (Yönetim paneli: `localhost:15672`, kullanıcı: guest/guest) üzerinde başlatır.
*   Publisher uygulamasını başlatır ve RabbitMQ'ya veri göndermeye başlar.

### Adım 2: Consumer (Dashboard) Uygulamasını Başlatma

Consumer uygulaması hem verileri işler hem de web arayüzünü sunar. Proje kök dizininden aşağıdaki komutla başlatabilirsiniz:

```bash
cd consumer
dotnet run
```

Uygulama başladığında terminalde hangi portta çalıştığını görebilirsiniz (Genellikle `http://localhost:5057`).

### Adım 3: Dashboard'a Erişim

Consumer uygulaması çalıştıktan sonra tarayıcınızdan aşağıdaki adrese gidin:

**URL:** [http://localhost:5057](http://localhost:5057)

Dashboard üzerinde:
*   **Hız (Speed TCU/EBS)** ve **Batarya (SOC/SOH)** verilerini canlı kartlarda görebilirsiniz.
*   **Canlı Grafikler:** Hız ve SOC verileri için akan grafikler mevcuttur.
*   **Şarj Durumu:** 0x4A0 mesajından gelen şarj durum bilgileri dinamik olarak listelenir.
*   **Bağlantı Durumu:** Sağ üst köşedeki indikatör SignalR bağlantı durumunu gösterir.

## Konfigürasyon

### RabbitMQ Ayarları
Consumer uygulamasının RabbitMQ bağlantı ayarları `consumer/appsettings.json` dosyasında bulunur:

```json
"RabbitMQ": {
  "HostName": "localhost",
  "Port": 5672,
  "UserName": "guest",
  "Password": "guest",
  "QueueName": "can.telemetry"
}
```

### Sinyal Tanımları
CAN mesajlarının nasıl decode edileceği `signals.json` dosyasında tanımlıdır. Yeni mesaj tipleri veya sinyaller eklemek için bu dosyayı düzenleyip uygulamayı yeniden başlatmanız yeterlidir.

## Sorun Giderme

*   **Veri Gelmiyor:**
    *   RabbitMQ'nun çalıştığından emin olun (`docker ps`).
    *   Publisher'ın çalıştığından emin olun (`docker logs publisher_can_telemetry`).
    *   Consumer loglarında "RabbitMQ baglantisi saglandi" yazdığını teyit edin.
    *   `localhost:15672` adresinden RabbitMQ yönetimine girip `can.telemetry` kuyruğunda mesaj birikip birikmediğini kontrol edebilirsiniz.

*   **Port Hatası:**
    *   Eğer 5057 portu doluysa, `consumer/Properties/launchSettings.json` dosyasından portu değiştirebilirsiniz.

