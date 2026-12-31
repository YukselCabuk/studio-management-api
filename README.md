# Studio Management API

**Studio Pilates yönetim paneli**nin backend'i: ders programı, üyeler, aidatlar,
ders paketleri, katılımcılar, demo kart ödemesi ve fatura için REST API.
.NET 10 ASP.NET Core ile yazılmıştır. Veriler bellekte (örnek veri) veya
Supabase PostgreSQL'de (kalıcı) saklanabilir.

Arayüz ayrı depodadır: [studio-management-starter](https://github.com/YukselCabuk/studio-management-starter)
(React + Vite). Ekran görüntüleri o deponun README'sinde.

> İzmir Tınaztepe Üniversitesi BPR215 dersinin başlangıç şablonundan yola
> çıkılarak geliştirilmiştir.

## Öne çıkanlar

- **37 açıklayıcı endpoint:** her URL işlemin adını taşır (`getMembers`,
  `createBooking/{id}`, `deleteMember/{id}` …). Swagger ile belgelenir.
- **Katmanlı yapı:** Controller → Service → Repository. İş kuralları serviste,
  veri erişimi `IStudioRepository` arkasındadır. Aynı sözleşmenin iki uygulaması vardır:
  bellekte çalışan `MockStudioRepository` ve PostgreSQL'de çalışan `PostgresStudioRepository`.
- **Eşzamanlılığa dayanıklı satış:** rezervasyon, ödeme ve üye silme tek işlemde
  (transaction) ve satır kilidiyle yapılır. Son boş yer veya paketin son dersi iki
  isteğe birden verilemez; aynı aidat iki kez tahsil edilemez.
- **Demo ödeme ve fatura:** kart numarası API'ye hiç gelmez. Ödeme, fatura numarası,
  fatura, paket ve aidat kaydı tek işlemde yazılır; KDV ve yıllık fatura sırası API'de hesaplanır.
- **Güvenli veritabanı erişimi:** backend yalnızca gerektiği kadar yetkisi olan
  `studio_backend` rolüyle bağlanır; tablolarda RLS zorunludur. Bağlantı dizesi
  yalnızca user-secrets veya ortam değişkeninde durur.
- **Bağlantı durumu:** `GET /api/health/getStatus` hangi depolamanın kullanıldığını ve
  veritabanına ulaşılıp ulaşılmadığını bildirir. Panel bunu rozet ve uyarı olarak gösterir.
- **Public demo modu:** internete açık dağıtımda yalnızca üç sentetik okuma
  endpoint'i açıktır; yazma işlemleri ve Swagger kapalıdır.

## Çalıştırma

Ön koşul: [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```sh
git clone https://github.com/YukselCabuk/studio-management-api.git
cd studio-management-api
dotnet restore --locked-mode
```

**Depolama seçimi.** `appsettings.Development.json`, geliştirmede (`http` profili)
**Postgres**'i seçer. Veritabanı bağlantısı ayarlanmamışsa API anlaşılır bir hatayla
durur; sessizce belleğe dönmez.

| Mod | Komut (Mac / Linux) | Windows PowerShell |
|---|---|---|
| Bellek: örnek veri, kurulum gerektirmez, yeniden başlatınca sıfırlanır | `Storage__Provider=Memory dotnet run --launch-profile http` | `$env:Storage__Provider="Memory"; dotnet run --launch-profile http` |
| Supabase / PostgreSQL: kalıcı ([kurulum](#supabase-postgresql-kurulumu)) | `dotnet run --launch-profile http` | `dotnet run --launch-profile http` |

- API: **http://localhost:5050**
- Swagger: **http://localhost:5050/swagger/index.html** (yalnızca Development ortamında açılır)
- Bağlantı durumu: http://localhost:5050/api/health/getStatus

Durdurmak için `Ctrl+C`. Visual Studio'da `StudioManagement.csproj` dosyasını açıp
`http` profiliyle de çalıştırabilirsiniz.

İlk deneme için Swagger'da `GET /api/dashboard/getDashboardSummary` → **Try it out**
→ **Execute**. Bellek modunda yanıt `{"rooms":3,"members":12,"trainers":4}` olur.

## Proje yapısı

```text
Controllers/   HTTP giriş noktaları ve ApiExceptionFilter (hata → HTTP durum kodu)
Services/      İş kuralları: oturum, üye, aidat, paket, rezervasyon, ödeme, fatura, durum
Repositories/  IStudioRepository; Mock (bellek) ve Postgres uygulamaları
Models/        Veri kayıtları (C# record)
DTOs/          JSON istek ve yanıt sözleşmeleri
database/      01_schema · 02_seed · 03_sales · 04_member_delete SQL dosyaları
scripts/       verify-api / verify-postgres / verify-public PowerShell testleri
Program.cs     Servis kayıtları, depolama seçimi, CORS ve public demo sınırı
```

Bir isteğin yolu, örneğin `PUT /api/trainers/updateTrainerFee/1`:
`TrainersController.UpdateFee` → `TrainerService.UpdateTrainerFee` (tutarı doğrular)
→ `IStudioRepository.UpdateTrainer` (kaydeder).

| Alan | Controller | Servis |
|---|---|---|
| Özet kartları | `DashboardController` | `DashboardService` |
| Bağlantı durumu | `HealthController` | `StatusService` |
| Salonlar ve kapasite | `RoomsController` | `RoomService` |
| Eğitmenler ve saatlik ücret | `TrainersController` | `TrainerService` |
| Ders türleri | `LessonTypesController` | `LessonTypeService` |
| Ders programı ve katılımcılar | `SessionsController` | `SessionService`, `BookingService` |
| Üyeler (ekleme, düzenleme, silme) | `MembersController` | `MemberService` |
| Üyenin ders seçimleri | `MembersController` | `MemberLessonService` |
| Aylık aidat ve dönem ödemesi | `MembersController` | `MembershipFeeService` |
| Paketler ve üye paketleri | `PackagesController`, `MembersController` | `PackageService`, `PackageRules` |
| Ödeme | `PaymentsController` | `PaymentService`, `DemoPaymentGateway` |
| Faturalar | `InvoicesController` | `InvoiceService` |

Hata yanıtları: doğrulama **400**, bulunamayan kayıt **404**, reddedilen kart **402**,
çakışma (dolu oturum, ödenmiş aidat) **409**, veritabanına ulaşılamıyor **503**.
Yanıt gövdesindeki `title`, `detail` ve `errors` alanları nedeni açıklar.

## Endpoint'ler

Tablolardaki JSON örnek yanıttır; listeler kısaltılmıştır. `{id}` sayıdır,
`{period}` `yyyy-MM` biçimindedir. Tutarlar TRY'dir. POST işlemleri **201** ve kaydın
`Location` başlığını, PUT işlemleri **200** ve güncel kaydı döndürür.

### Temel işlemler

| UI ekranı | HTTP metodu / route | Service metodu | Örnek yanıt JSON |
|---|---|---|---|
| Bağlantı rozeti / uyarı şeridi | GET `/api/health/getStatus` | StatusService.GetStatus | `{"storage":"postgres","persistent":true,"database":"connected","latencyMs":97,"checkedAt":"2026-12-24T12:09:22Z"}` (bellek modunda `database:"none"`, veritabanı düşerse `"unavailable"`) |
| HomePage kartları | GET `/api/dashboard/getDashboardSummary` | DashboardService.GetSummary | `{"rooms":3,"members":12,"trainers":4}` |
| ScheduleTable | GET `/api/sessions/getTodaySessions` | SessionService.GetToday | `[{"id":1,"time":"17.00","lesson":"Reformer","room":"Salon 1","trainer":"Ece"}]` |
| Salonlar / oturum seçimi | GET `/api/rooms/getRooms` | RoomService.GetRooms | `[{"id":1,"name":"Salon 1"}]` |
| Eğitmenler / oturum seçimi | GET `/api/trainers/getTrainers` | TrainerService.GetTrainers | `[{"id":1,"name":"Ece"}]` |
| Eğitmen ücreti | GET `/api/trainers/getTrainerFee/{id}`, PUT `/api/trainers/updateTrainerFee/{id}` | TrainerService.GetTrainerFee / UpdateTrainerFee | `{"trainerId":1,"hourlyFee":600,"currency":"TRY"}` |
| Ders türü seçimi | GET `/api/lesson-types/getLessonTypes` | LessonTypeService.GetLessonTypes | `[{"id":1,"name":"Reformer"}]` |
| Ders Programı | GET `/api/sessions/getSessions?date=2026-12-03&roomId=1` | SessionService.GetSessions | `[{"id":1,"date":"2026-12-03","time":"17.00","lessonTypeId":1,"lesson":"Reformer","roomId":1,"room":"Salon 1","trainerId":1,"trainer":"Ece"}]` |
| Oturum detayı / kaydet | GET `/api/sessions/getSessionById/{id}`, PUT `/api/sessions/updateSession/{id}`, POST `/api/sessions/createSession` | SessionService.GetById / Update / Create | `{"id":5,"date":"2026-12-03","time":"19.00","lessonTypeId":1,"lesson":"Reformer","roomId":1,"room":"Salon 1","trainerId":1,"trainer":"Ece"}` |
| Üyeler | GET `/api/members/getMembers` | MemberService.GetMembers | `[{"id":1,"name":"Örnek Üye 01"}]` |
| Üye sil | PUT `/api/members/deleteMember/{id}` | MemberService.Delete | `{"id":13,"name":"Kurgusal Üye","cancelledBookings":1}` (üye listelerden kalkar; bugün ve sonraki rezervasyonları iptal edilir; faturalar, ödemeler ve geçmiş katılımlar saklanır) |
| Üye detayı / kaydet | GET `/api/members/getMemberById/{id}`, PUT `/api/members/updateMember/{id}`, POST `/api/members/createMember` | MemberService.GetById / Update / Create | `{"id":13,"name":"Kurgusal Üye"}` |
| Üyenin dersleri | GET `/api/members/getMemberLessons/{id}`, PUT `/api/members/updateMemberLessons/{id}` | MemberLessonService.GetLessons / UpdateLessons | `{"memberId":1,"lessons":[{"id":1,"name":"Reformer"}]}` |
| Aylık aidat tanımı | GET `/api/members/getMemberMonthlyFee/{id}`, PUT `/api/members/updateMemberMonthlyFee/{id}` | MembershipFeeService.GetMonthlyFee / UpdateMonthlyFee | `{"memberId":1,"monthlyFee":1800,"currency":"TRY"}` |
| Dönem ödeme durumu | GET `/api/members/getMemberDue/{id}/{period}`, PUT `/api/members/updateMemberDue/{id}/{period}` | MembershipFeeService.GetDue / UpdateDue | `{"memberId":1,"period":"2026-12","amount":1800,"isPaid":true,"isRecorded":true,"currency":"TRY"}` |

### Satış: kapasite, katılımcı, paket, ödeme ve fatura

| UI ekranı | HTTP metodu / route | Service metodu | Örnek yanıt JSON |
|---|---|---|---|
| Salon kapasitesi | GET `/api/rooms/getRoomCapacities`, PUT `/api/rooms/updateRoomCapacity/{id}` | RoomService.GetCapacities / UpdateCapacity | `{"1":10,"2":8}` · `{"roomId":1,"capacity":12}` |
| Doluluk sütunu | GET `/api/sessions/getOccupancy?ids=1,2` | BookingService.GetOccupancy | `{"1":{"booked":7,"capacity":10}}` |
| Katılımcılar | GET `/api/sessions/getSessionBookings/{id}` | BookingService.GetSessionBookings | `{"sessionId":1,"capacity":10,"bookings":[{"id":1,"memberId":3,"memberName":"Örnek Üye 03","memberPackageId":1,"packageName":"4 Ders Paketi"}]}` |
| Katılımcı ekle / çıkar | POST `/api/sessions/createBooking/{id}`, PUT `/api/sessions/cancelBooking/{id}` | BookingService.Create / Cancel | `{"id":1,"memberId":3,"packageName":"4 Ders Paketi","remaining":3}` |
| Paket tanımları | GET `/api/packages/getPackages`, POST `/api/packages/createPackage`, PUT `/api/packages/updatePackage/{id}` | PackageService | `[{"id":1,"name":"4 Ders Paketi","lessonCount":4,"price":2400,"validityDays":30,"active":true}]` |
| Üye paketleri | GET `/api/members/getMemberPackages/{id}`, GET `/api/members/getUsablePackage/{id}?date=` | PackageService.GetMemberPackages / GetUsable | `[{"id":1,"name":"4 Ders Paketi","used":1,"remaining":3,"status":"active"}]` · `{"package":null}` |
| Ödeme al | POST `/api/payments/createPayment` | PaymentService.Pay | `{"invoice":{…},"payment":{"brand":"Visa","last4":"4242"},"memberPackage":{…}}` |
| Faturalar | GET `/api/invoices/getInvoices?memberId=`, GET `/api/invoices/getInvoiceById/{id}` | InvoiceService | `[{"id":1,"number":"STD-2026-000001","net":2000,"vat":400,"total":2400,"rate":20}]` |


### Kurallar

- **Rezervasyon:** üyenin o tarihte geçerli ve dersi kalan bir paketi varsa (bitişi en
  yakın olan) bir ders düşülür; yoksa kayıt paketsiz olur. İptal dersi geri verir.
  Oturum doluysa veya üye zaten kayıtlıysa **409** döner.
- **Ödeme demodur:** `DemoPaymentGateway` para çekmez. Arayüz kart numarası yerine
  `tok_demo_{visa|mastercard|amex|troy}_{son4}` biçiminde bir token gönderir;
  `tok_demo_declined` **402** ile reddedilir. Gerçek bir sağlayıcı için
  `IPaymentGateway` uygulayan bir sınıf `Program.cs`'e kaydedilir.
- **Tek işlem:** ödeme, fatura numarası, fatura, üye paketi ve aidatın "ödendi"
  işareti birlikte kaydedilir. Aidat zaten ödenmişse **409** döner ve hiçbir şey yazılmaz.
- **KDV:** fiyatlar KDV dahildir. Oran ve fatura öneki `appsettings.json` →
  `Studio:VatRate` / `Studio:InvoicePrefix` ayarlarıdır; fatura numarası her yıl baştan başlar.
- **Üye silme:** üye listelerden kalkar (`deleted_at` işareti), bugün ve sonraki
  rezervasyonları iptal edilir. Faturalar, ödemeler ve geçmiş katılımlar muhasebe için
  saklanır. Silinen üye için yeni işlem **404** döner.
- **Üye adı:** 2–100 karakter, rakam içeremez.
- **Tarih:** "bugün" İzmir saatine (`Europe/Istanbul`) göre hesaplanır. Saat `17.00`,
  tarih `yyyy-MM-dd` biçimindedir. Para JSON sayısıdır (`725.50`); negatif değer ve
  ikiden fazla kuruş basamağı reddedilir.
- **CORS** yalnızca GET, POST ve PUT'a izin verir; bu yüzden iptal ve silme işlemleri PUT'tur.
- Oturum süresi ile eğitmen ve salon çakışması modellenmemiştir.

Swagger'ın **Request body** alanı için yazma örnekleri:

| İşlem | Gönderilecek JSON |
|---|---|
| Oturum POST / PUT | `{"date":"2026-12-03","time":"19.00","lessonTypeId":1,"roomId":1,"trainerId":1}` |
| Üye POST / PUT | `{"name":"Kurgusal Üye"}` |
| Üyenin derslerini PUT | `{"lessonTypeIds":[1,3]}` (`[]` tüm kayıtları kaldırır) |
| Aylık aidatı PUT | `{"monthlyFee":2200}` |
| Dönem ödemesini PUT | `{"amount":2200,"isPaid":true}` |
| Eğitmen ücretini PUT | `{"hourlyFee":650}` |
| Salon kapasitesi PUT | `{"capacity":12}` |
| Katılımcı POST | `{"memberId":3}` |
| Paket POST / PUT | `{"name":"8 Ders Paketi","lessonCount":8,"price":4400,"validityDays":45,"active":true}` |
| Ödeme POST | `{"memberId":3,"item":{"kind":"package","packageId":1},"cardToken":"tok_demo_visa_4242","holder":"Ada Yılmaz"}`; aidat için `"item":{"kind":"due","period":"2026-12"}` |

## Arayüz bağlantısı

Panelin geliştirme adresi `http://localhost:5173`, `appsettings.json` →
`Cors:AllowedOrigins` içinde izinlidir. Başka bir port kullanılıyorsa o origin'i
ekleyip API'yi yeniden başlatın (`127.0.0.1` ile `localhost` farklı origin'lerdir).
Panel API adresini `VITE_API_URL` ayarından okur; ayrıntılar panel deposunun README'sinde.

## Örnek veri

Bellek modunda veriler `Repositories/MockStudioRepository.cs` içindedir: üç salon,
dört eğitmen, on iki kurgusal üye, üç ders türü, üç paket, ders kayıtları ve ödenmiş
ve ödenmemiş aidat örnekleri. Oturumlar başlangıçta dün, bugün ve yarına yerleştirilir;
yeni gün örnekleri için API'yi yeniden başlatın. PostgreSQL'deki karşılığı
`database/02_seed.sql` ve `03_sales.sql` içindeki paketlerdir.

## Supabase PostgreSQL kurulumu

| `studio` şemasındaki tablo | İçerik |
|---|---|
| `rooms`, `trainers`, `lesson_types` | Salon (kapasiteyle), eğitmen (saatlik ücretle), ders türü |
| `sessions` | Oturum: tarih, saat, ders türü, salon, eğitmen |
| `members`, `enrollments`, `membership_dues` | Üye (`deleted_at` ile silme), ders seçimleri, dönem aidatları |
| `packages`, `member_packages`, `bookings` | Paket tanımı, üyenin satın aldığı paket, oturum katılımcısı |
| `payments`, `invoices`, `invoice_items`, `invoice_sequences` | Demo ödeme, fatura, fatura kalemleri, yıllık numara sırası |

1. Supabase **SQL Editor**'da yönetici (`postgres`) rolüyle dosyaları sırayla çalıştırın:
   - `database/01_schema.sql`: `studio` şeması, temel tablolar, RLS ve `studio_backend` rolü.
     İsimler zaten varsa hata verir; mevcut şemayı silmeyin.
   - `database/02_seed.sql`: sentetik örnek veri; tekrar çalıştırılırsa mevcut kayıtları ezmez.
   - `database/03_sales.sql`: kapasite, paket, katılımcı, ödeme ve fatura tabloları.
     **Bir kez** çalıştırın.
   - `database/04_member_delete.sql`: üye silme için `deleted_at` sütunu.
     Tekrar çalıştırmak zararsızdır.
2. `studio_backend` rolüne güçlü bir parola atayın:
   `ALTER ROLE studio_backend PASSWORD '<yalnızca sizin bildiğiniz parola>';`.
   Parolayı proje dosyalarına veya paylaşılan SQL'e yazmayın.
3. Supabase **Connect** panelinden host ve portu alın. IPv4 gereken ortamlarda
   **Session pooler** kullanın; kullanıcı adı `studio_backend.<project-ref>` olur.
   Direct bağlantıda kullanıcı adı yalnızca `studio_backend`'dir.
4. Bağlantıyı yalnızca user-secrets'e kaydedin (proje klasöründe):

   ```sh
   dotnet user-secrets set "ConnectionStrings:StudioDatabase" "Host=<host>;Port=<port>;Database=postgres;Username=<kullanıcı>;Password=<parola>;SSL Mode=VerifyFull;Root Certificate=<CA-dosyası>;Timeout=15"
   ```

   `Root Certificate`, Supabase panelinden indirilen CA sertifikasının yereldeki yoludur;
   sertifika doğrulamasını kapatmayın. Alternatif olarak `ConnectionStrings__StudioDatabase`
   ortam değişkeni kullanılabilir (önceliklidir). Bağlantı dizesi `appsettings.json`
   dosyasından ve komut satırından okunmaz.
5. `dotnet run --launch-profile http` ile başlatın ve `GET /api/health/getStatus`
   yanıtında `"database":"connected"` olduğunu kontrol edin.

Başlangıçta bağlantı veya şema eksikse API anlaşılır bir hatayla durur.

Güvenlik notları:
- `studio` şemasını Supabase Data API exposed schemas listesine eklemeyin.
- `studio_backend` tablo sahibi değildir ve RLS'i aşamaz; yalnızca repository'nin gerektirdiği
  okuma ve yazma yetkilerine sahiptir. Örneğin üyeyi silemez, yalnızca silindi olarak işaretleyebilir.
- `anon`, `authenticated` ve `service_role` için bu şemanın erişimi kaldırılmıştır.
- Panele veritabanı parolası, bağlantı dizesi veya Supabase anahtarı verilmez.

**Kalıcılığı denemek:** Swagger ile `POST /api/members/createMember` →
`{"name":"Kalıcı Örnek Üye"}`, API'yi durdurup yeniden başlatın ve aynı üyeyi
`GET /api/members/getMemberById/{id}` ile okuyun.

## Render'da public demo

Repo kökündeki çok aşamalı `Dockerfile`, uygulamayı .NET 10 ile derler ve root olmayan
kullanıcıyla çalıştırır. `PORT` değişkenini okur (varsayılan `10000`).

Render'da **New → Web Service → Docker**:

| Ayar | Değer |
|---|---|
| Root Directory | Repo kökü (`.`) |
| Dockerfile Path | `./Dockerfile` |
| Health Check Path | `/api/health/getStatus` |
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `Storage__Provider` | `Memory` |
| `Demo__Public` | `true` |
| `Cors__AllowedOrigins__0` | Panelin gerçek adresi, ör. `https://panel.example.com` (sonda `/` olmadan) |

Public modda yalnızca şu sentetik okuma işlemleri açıktır:

```text
GET /api/dashboard/getDashboardSummary
GET /api/sessions/getTodaySessions
GET /api/health/getStatus
```

Diğer tüm yollar, yazma işlemleri ve Swagger **404** döner. Development dışındaki her
ortamda, Render'da (`RENDER=true`) ve container içinde bu sınır her zaman uygulanır;
`Demo__Public=false` onu kaldırmaz. Public mod ile Postgres birlikte seçilirse API
başlamaz, yani public demo kalıcı veritabanını okuyamaz. Tam yönetici API'si yalnızca
yerel Development içindir.

Panel tarafında `VITE_API_URL=https://<servis-adınız>.onrender.com` ayarlayıp yeniden
derleyin. Yerel container denemesi:

```sh
docker build -t studio-management-api .
docker run --rm -p 5052:10000 -e Cors__AllowedOrigins__0=http://localhost:5173 studio-management-api
curl http://localhost:5052/api/dashboard/getDashboardSummary
```

## Doğrulama betikleri

API temiz bellek verisiyle çalışırken ikinci bir terminalde (PowerShell 5+ veya `pwsh` 7):

```powershell
# 37 endpoint'in sözleşmesi, kurallar, satış akışı ve üye silme
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/verify-api.ps1
# Docker ile geçici PostgreSQL 17 kurar, dört SQL dosyasını yükler, test edip kaldırır; Supabase'e bağlanmaz
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/verify-postgres.ps1
# Public container çalışırken
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/verify-public.ps1 -BaseUrl http://localhost:5052 -Origin http://localhost:5173
```

`verify-api.ps1` kayıt ekler ve değiştirir: bellek modunda çalıştırın, Supabase'e karşı
çalıştırmayın. Bittikten sonra API'yi yeniden başlatın.

## Sık karşılaşılan sorunlar

- **`Postgres seçildi: ConnectionStrings__StudioDatabase … ayarlayın`:** bağlantı
  ayarlanmamış. Ya Supabase kurulumunu yapın ya da bellek modunda başlatın.
- **`PostgreSQL bağlantısı/şeması doğrulanamadı`:** bağlantı bilgisi yanlış, sunucuya
  ulaşılamıyor veya SQL dosyalarından biri (özellikle 03 veya 04) çalıştırılmamış.
- **`dotnet` bulunamıyor:** runtime değil **.NET 10 SDK** kurun ve terminali yeniden açın.
- **5050 kullanımda:** açık kalan API'yi durdurun.
- **Swagger 404:** `--launch-profile http` ile (Development ortamında) çalıştırın.
- **Panelde ağ hatası:** API'nin açık olduğunu, portu ve CORS origin'ini kontrol edin.

Kullanılan paketler: [Swashbuckle.AspNetCore 10.3.1](https://www.nuget.org/packages/Swashbuckle.AspNetCore/10.3.1),
[Npgsql 10](https://www.npgsql.org/doc/basic-usage.html). Sürümler `packages.lock.json` ile kilitlidir.
Kurulum referansları: [Supabase bağlantıları](https://supabase.com/docs/guides/database/connecting-to-postgres),
[Render Web Services](https://render.com/docs/web-services).
