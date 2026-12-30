# RICH

Kadın, erkek, bebek giyim ve aksesuar satan bir e-ticaret uygulaması. ASP.NET Core API, PostgreSQL ve React ile yazıldı.

![Ana sayfa](docs/ana-sayfa.jpg)

> Portfolyo projesidir. Ödeme test modundadır: para çekilmez, ürün gönderilmez.

## Neler yapılabiliyor?

**Mağaza:** Kategori, beden, renk, fiyat ve stok filtreleri; Türkçe karakterden bağımsız arama; beden bazında stok; sepet, kupon ve kargo eşiği; üye olmadan sipariş ve sipariş takibi; favoriler, kayıtlı adresler, sipariş iptali; yalnızca ürünü teslim alanların yazabildiği değerlendirmeler.

**Yönetim paneli:** Ciro ve azalan stok özeti, sipariş durumu yönetimi, ürün, beden, stok ve kupon düzenleme.

| Ürün listesi | Yönetim paneli |
| --- | --- |
| ![Ürün listesi](docs/liste.jpg) | ![Yönetim paneli](docs/yonetim.jpg) |

## Çalıştırma

Yalnızca Docker gerekir.

```bash
cp .env.example .env      # JWT_KEY, ADMIN_EMAIL ve ADMIN_PASSWORD değerlerini doldurun
docker compose up --build
```

Site http://localhost:8080 adresinde açılır. Veritabanı şeması ve 50 ürünlük katalog ilk açılışta kurulur.

Test kartı: `4242 4242 4242 4242`, ileri bir tarih, herhangi bir CVC. Limiti yetersiz kart: `4000 0000 0000 9995`. Kupon: `HOSGELDIN`.

### Geliştirme

.NET 10 SDK, Node.js 24 ve Docker gerekir.

```bash
docker compose up -d db                  # PostgreSQL, port 5434 (.env gerekli)
cd api/Rich.Api && dotnet run            # API, http://localhost:5227
cd web && npm install && npm run dev     # Arayüz, http://localhost:5174
```

Yerel yönetici hesabı `api/Rich.Api/appsettings.Development.json` içindedir.

```bash
cd api && dotnet test    # Gerçek PostgreSQL üzerinde API testleri
cd web && npm test       # Sepet, kart ve biçimlendirme testleri
```

### Vercel'de yayınlama

`Dockerfile.vercel` sayesinde Vercel projeyi konteyner olarak derler. Projeye bir PostgreSQL bağlayın ve şu ortam değişkenlerini tanımlayın:

| Değişken | Değer |
| --- | --- |
| `DATABASE_URL` | `postgresql://...` (veritabanı entegrasyonu eklemiyorsa elle) |
| `Jwt__Key` | En az 32 karakterlik rastgele değer |
| `Seed__AdminEmail`, `Seed__AdminPassword` | İlk açılışta oluşturulacak yönetici |
| `BehindProxy` | `true` |
| `PORT` | `8080` |

## Mimari

```
web/                React 19, TypeScript, Vite, TanStack Query
api/Rich.Api/       ASP.NET Core 10
  Controllers/      HTTP uçları ve girdi doğrulama
  Services/         Fiyatlandırma, sipariş, oturum, ödeme sözleşmesi
  Domain/, Data/    Varlıklar, EF Core eşlemesi, göçler, katalog verisi
api/Rich.Api.Tests/ Uçtan uca API testleri
```

Üretimde API, derlenmiş arayüzü de aynı adresten sunar; tek konteyner ve bir PostgreSQL yeterlidir. OpenAPI şeması `/openapi/v1.json`, sağlık kontrolü `/health` adresindedir.

### Öne çıkan kararlar

- **Fiyat sunucuda hesaplanır.** Sepet yalnızca beden kimliği ve adet taşır. Onaylanan tutar güncel fiyatla uyuşmazsa sipariş oluşmaz, kullanıcıya yeni tutar gösterilir.
- **Stok aşılamaz.** Stok, `Stock >= adet` koşullu tek bir `UPDATE` ile düşülür; veritabanında da eksi stoğu engelleyen bir kısıt vardır. Testlerde 3 adetlik ürüne eşzamanlı 12 sipariş verilir, tam 3'ü başarılı olur.
- **Çift sipariş oluşmaz.** Her ödeme denemesi benzersiz bir anahtar taşır; aynı anahtarla gelen istekler tek siparişe bağlanır.
- **Ödeme reddedilirse her şey geri alınır.** Sipariş, stok ve kupon aynı veritabanı işlemindedir.
- **Oturum JWT ile, HttpOnly çerezde tutulur.** Erişim belirteci 15 dakikalıktır; tek kullanımlık yenileme belirtecinin yalnızca özeti saklanır.
- **Kart numarası sunucuya gelmez.** Tarayıcı kartı bir belirtece çevirir. Gerçek bir ödeme kuruluşu, `IPaymentProvider` arayüzüyle eklenebilir.

### Henüz olmayanlar

E-posta bildirimi, kargo firması entegrasyonu, panelden görsel yükleme (görseller adresle eklenir) ve gerçek ödeme sağlayıcısı.

## Geçmişi

RICH, Süleyman Demirel Üniversitesi Bilgisayar Mühendisliği'nde Arzu Küçük, Rojda Yıldız ve Buket Karaçalı'nın grup projesi olarak başladı. Bu depodaki sürüm, projenin baştan yazılmış hâlidir. Ürün fotoğrafları [Unsplash](https://unsplash.com/license)'tandır.
