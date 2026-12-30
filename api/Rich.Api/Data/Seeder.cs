using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Rich.Api.Controllers;
using Rich.Api.Domain;
using Rich.Api.Services;

namespace Rich.Api.Data;

/// <summary>Boş veritabanına katalog, kupon ve (ayarlıysa) yönetici hesabı ekler; dolu veritabanına dokunmaz.</summary>
public class Seeder(RichDbContext db, IPasswordHasher<User> hasher, IConfiguration config)
{
    private static readonly (string Slug, string Name, (string Slug, string Name)[] Children)[] Tree =
    [
        ("kadin", "Kadın", [("kadin-dis-giyim", "Dış Giyim"), ("kadin-elbise", "Elbise"), ("kadin-ceket", "Ceket & Blazer"), ("kadin-ust", "Gömlek & Triko"), ("kadin-alt", "Pantolon & Etek")]),
        ("erkek", "Erkek", [("erkek-dis-giyim", "Dış Giyim"), ("erkek-takim", "Takım & Blazer"), ("erkek-gomlek", "Gömlek"), ("erkek-ust", "Tişört & Sweatshirt"), ("erkek-alt", "Pantolon")]),
        ("bebek", "Bebek", [("bebek-body", "Zıbın & Tişört"), ("bebek-takim", "Takım & Tulum"), ("bebek-elbise", "Elbise")]),
        ("aksesuar", "Aksesuar", [("canta", "Çanta"), ("ayakkabi", "Ayakkabı"), ("taki", "Takı"), ("diger-aksesuar", "Kemer, Şapka & Gözlük")]),
    ];

    private static readonly string[] Women = ["XS", "S", "M", "L", "XL"];
    private static readonly string[] Men = ["S", "M", "L", "XL", "XXL"];
    private static readonly string[] WomenBottom = ["34", "36", "38", "40", "42"];
    private static readonly string[] MenBottom = ["30", "31", "32", "33", "34", "36"];
    private static readonly string[] Baby = ["0-3 Ay", "3-6 Ay", "6-9 Ay", "9-12 Ay", "12-18 Ay"];
    private static readonly string[] Shoes = ["39", "40", "41", "42", "43", "44"];
    private static readonly string[] One = ["Standart"];

    private record Item(string Cat, string Name, string Color, string Hex, decimal Price, decimal? Old, string[] Sizes,
        string Material, string Description, string[] Photos, bool Featured = false);

    // Fotoğraflar Unsplash'tan; her biri ürün adıyla tek tek karşılaştırıldı.
    private static readonly Item[] Items =
    [
        new("kadin-dis-giyim", "Uzun Yün Kaban", "Siyah", "#1b1b1d", 4290, null, Women, "%70 yün, %30 polyester", "Diz altında biten düz kesim kaban. Geniş yakası kapandığında boynu örter, içine kalın triko sığacak payı vardır.", ["1797726290842-a3b00740fee2", "1797726290854-20abbe4ae16a"], true),
        new("kadin-dis-giyim", "Kruvaze Trençkot", "Bej", "#d3bd9a", 3490, null, Women, "%100 pamuk gabardin", "Omuz apoletli, çift sıra düğmeli klasik trençkot. Sık dokulu gabardin hafif yağmuru geçirmez.", ["1651491646869-3f18f4d30be0"], true),
        new("kadin-dis-giyim", "Oversize Yün Palto", "Kahverengi", "#6d4a35", 4590, 5490, Women, "%60 yün, %40 viskon", "Düşük omuzlu, erkek kalıbından uyarlanmış palto. Astarı kaygan olduğu için kalın kazakların üstüne kolay giyilir.", ["1692180142575-c31fcd106b5b"]),
        new("kadin-ceket", "Kruvaze Kısa Ceket", "Buz Mavisi", "#c9d8ea", 2190, null, Women, "%98 pamuk, %2 elastan", "Baharlık kısa ceket. Çift sıra düğmeli, yan dikişe gizlenmiş iki cepli.", ["1773955130654-88b0f92118d2"]),
        new("kadin-ceket", "Tek Düğmeli Blazer", "Beyaz", "#f4f4f2", 2690, null, Women, "%65 polyester, %33 viskon, %2 elastan", "Beli hafif oturan uzun blazer. Kapaklı cepleri dikili gelir, dilerseniz açabilirsiniz.", ["1772987292949-4b1bdc01a612"], true),
        new("kadin-ceket", "Klasik Blazer", "Siyah", "#1b1b1d", 2490, 2990, Women, "%65 polyester, %33 viskon, %2 elastan", "Düz omuzlu, tam astarlı blazer. Ofiste takım parçası, hafta sonu jean üstü.", ["1762505464553-1f4eb1578f23"]),
        new("kadin-elbise", "Kuşaklı Saten Elbise", "Lacivert", "#1c2350", 2390, null, Women, "%100 viskon saten", "Uzun kollu, dik yakalı midi elbise. Boynundaki uzun kuşak fiyonk yapılır ya da serbest bırakılır.", ["1596703343516-57c8fe6282d7", "1596703343725-7ca01bda9a45"], true),
        new("kadin-elbise", "Pileli Kalem Elbise", "Lacivert", "#1c2350", 1990, null, ["36", "38", "40", "42", "44", "46"], "%62 polyester, %33 viskon, %5 elastan", "Bel hizasında toplanan pileleriyle vücuda oturan, dirsek boyu kollu elbise. Esnek kumaşı gün boyu rahattır.", ["1790502041531-5ee783ba1344", "1793980688339-5c675501883d", "1790502041495-196612ac150c"]),
        new("kadin-ust", "Oversize Poplin Gömlek", "Beyaz", "#f4f4f2", 1190, null, Women, "%100 pamuk poplin", "Kalçayı örten bol kesim gömlek. Kalın poplini içini göstermez, ütüsü kolaydır.", ["1604182440345-4a82e1c3876b"]),
        new("kadin-ust", "Balıkçı Yaka Örgü Kazak", "Krem", "#e8e1d3", 1490, null, Women, "%50 yün, %50 akrilik", "İri fitilli, bol kesim kazak. Yakası katlanarak giyilir.", ["1574201635302-388dd92a4c3f"], true),
        new("kadin-ust", "Balon Kol Triko", "Kahverengi", "#7a4326", 1290, 1590, Women, "%45 viskon, %30 polyamid, %25 yün", "Yumuşak tuşeli, balon kollu triko. Etek ucundaki bant beli toparlar.", ["1773747310662-e7cc9e681226"]),
        new("kadin-ust", "Ajurlu El Örgüsü Hırka", "Çam Yeşili", "#3f7466", 1690, null, Women, "%100 pamuk", "Yaprak ajurlu, kalın ilmekli hırka. Pamuk ipliği sayesinde yazın akşamları da giyilir.", ["1536992266094-82847e1fd431"]),
        new("kadin-alt", "Yüksek Bel Geniş Paça Pantolon", "Siyah", "#1b1b1d", 1590, null, WomenBottom, "%68 polyester, %28 viskon, %4 elastan", "Pileli, dökümlü pantolon. Topuklu ayakkabıya göre uzun bırakılmıştır, paçası kısaltılabilir.", ["1767631338127-8cd80ee2f9df"], true),
        new("kadin-alt", "Düz Paça Kumaş Pantolon", "Kiremit", "#b1432b", 1390, 1790, WomenBottom, "%97 pamuk, %3 elastan", "Bilekte biten düz paça pantolon. Kemeri üründe birlikte gelir.", ["1590159983013-d4ff5fc71c1d"]),
        new("kadin-alt", "Fitilli Kadife Pantolon", "Hardal", "#c1701f", 1490, null, WomenBottom, "%98 pamuk, %2 elastan", "Yüksek belli, düz kesim kadife pantolon. Kalın fitili kışlık ağırlıktadır.", ["1551854838-212c50b4c184"]),
        new("kadin-alt", "Kloş Mini Etek", "Siyah", "#1b1b1d", 890, null, WomenBottom, "%95 polyester, %5 elastan", "Beli oturan, eteği açılan mini etek. İçinde ince astarı vardır.", ["1583496661160-fb5886a0aaaa"]),

        new("erkek-dis-giyim", "Deri Biker Ceket", "Siyah", "#1b1b1d", 6490, null, Men, "%100 kuzu derisi, astar %100 viskon", "Çapraz fermuarlı, omuz apoletli deri ceket. Deri zamanla yumuşar ve bedeninize oturur.", ["1521223890158-f9f7c3d5d504"], true),
        new("erkek-dis-giyim", "Kruvaze Yün Palto", "Krem", "#ddd2c0", 5290, null, Men, "%80 yün, %20 polyamid", "Geniş yakalı, çift sıra düğmeli uzun palto. Takım elbisenin üstünde de trikonun üstünde de düzgün durur.", ["1737508945707-ebdccee97cc5"]),
        new("erkek-dis-giyim", "Uzun Yün Palto", "Camel", "#c08a62", 4990, null, Men, "%80 yün, %20 polyamid", "Tek sıra düğmeli, diz hizasında palto. Aynı tonda bir balıkçı yaka ile giyilmek üzere tasarlandı.", ["1619603364937-8d7af41ef206"], true),
        new("erkek-dis-giyim", "Dik Yaka Kaban", "Antrasit", "#4c5558", 3990, 4790, Men, "%60 yün, %40 polyester", "Dik yakası düğmeyle kapanan bol kesim kaban. İç cebi fermuarlıdır.", ["1610871276695-5e79e9cd497c", "1610871277087-9b65b6fe623c"]),
        new("erkek-dis-giyim", "Vintage Deri Ceket", "Kahverengi", "#6d4a35", 5990, null, Men, "%100 keçi derisi", "Gömlek yakalı deri ceket. Eskitme işlemi elde yapıldığı için her parçanın tonu biraz farklıdır.", ["1614252368727-99517bc90d7b"]),
        new("erkek-takim", "Slim Fit Takım Elbise", "Lacivert", "#1c2350", 7490, null, ["46", "48", "50", "52", "54", "56"], "%100 yün, astar %100 viskon", "İki düğmeli ceket ve pilesiz pantolon. Pantolon paçası açık gelir, boyunuza göre kapatılır.", ["1507679799987-c73779587ccf"], true),
        new("erkek-takim", "Kareli Blazer", "Saks Mavisi", "#2f55a8", 3490, 4290, ["46", "48", "50", "52", "54", "56"], "%55 yün, %45 polyester", "Pencere kareli, yarım astarlı blazer. Düz renk pantolonla dengelenir.", ["1602010996617-3f855b73d70e"]),
        new("erkek-gomlek", "Oxford Gömlek", "Açık Mavi", "#8fb3e0", 1190, null, Men, "%100 pamuk oxford", "Düğmeli yaka, düz kesim. Oxford dokusu ütüsüz de düzgün görünür.", ["1623658580851-3b25bf83b4ea"], true),
        new("erkek-gomlek", "Kısa Kollu Keten Gömlek", "Ekru", "#e5dcc8", 1090, null, Men, "%55 keten, %45 pamuk", "Hava geçiren keten karışımı, bol kesim yazlık gömlek.", ["1709004915865-38bc70f4cb78"]),
        new("erkek-gomlek", "Ekose Fanila Gömlek", "Bordo", "#6b1f2a", 990, 1290, Men, "%100 pamuk fanila", "İki yüzü şardonlu, sıcak tutan gömlek. Tişört üstüne ceket gibi de giyilir.", ["1630355734650-55fe91e1e5c7"]),
        new("erkek-ust", "Ağır Gramaj Basic Tişört", "Beyaz", "#f4f4f2", 490, null, Men, "%100 pamuk, 220 g/m²", "Kalın pamuktan, yakası esnemeyen sade tişört. Yıkamada çekmesin diye önceden yıkanmıştır.", ["1521572163474-6864f9cf17ab"], true),
        new("erkek-ust", "Kapüşonlu Sweatshirt", "Beyaz", "#f4f4f2", 1290, null, Men, "%80 pamuk, %20 polyester", "İçi şardonlu, kanguru cepli sweatshirt. Bol kesimdir, normal bedeninizi seçin.", ["1620799140188-3b2a02fd9a77"]),
        new("erkek-ust", "Oversize Kapüşonlu", "Kahverengi", "#8a5a48", 1390, 1690, Men, "%80 pamuk, %20 polyester", "Düşük omuzlu, çift kat kapüşonlu. Kalın gramajı sayesinde formunu korur.", ["1578768079052-aa76e52ff62e"]),
        new("erkek-alt", "Jogger Chino", "Haki", "#a08e68", 1290, null, MenBottom, "%98 pamuk, %2 elastan", "Beli lastikli, paçası ribanalı chino. Spor ayakkabıyla giyilir.", ["1473966968600-fa801b869a1a"]),
        new("erkek-alt", "Düz Kesim Jean", "Koyu İndigo", "#2a3240", 1490, null, MenBottom, "%99 pamuk, %1 elastan", "Yıkamasız koyu denim. İlk birkaç yıkamada ters çevirip ayrı yıkayın.", ["1624378439575-d8705ad7ae80"]),

        new("bebek-body", "Organik Pamuk Zıbın", "Beyaz", "#f4f4f2", 290, null, Baby, "%100 organik pamuk", "Zarf yakası baştan kolay geçer, alttan üç çıtçıtlıdır. Etiketi baskıdır, cildi rahatsız etmez.", ["1622290319146-7b63df48a635", "1622290291165-d341f1938b8a"], true),
        new("bebek-body", "Basic Bebek Tişörtü", "Beyaz", "#f4f4f2", 220, null, Baby, "%100 pamuk", "Omuzdan çıtçıtlı, yumuşak ribana yakalı tişört.", ["1622290291468-a28f7a7dc6a8"]),
        new("bebek-takim", "Baskılı İkili Takım", "Karamel", "#a9744a", 590, 750, Baby, "%95 pamuk, %5 elastan", "Uzun kollu üst ve desenli pantolondan oluşan takım. Pantolon beli geniş lastiklidir.", ["1635278527692-2e8d33b74c99"]),
        new("bebek-takim", "Polar Kulaklı Tulum", "Turkuaz", "#2fb1b8", 790, null, Baby, "%100 polyester polar", "Ayakları kapalı, kapüşonlu tulum. Boydan fermuarı bez değişimini kolaylaştırır.", ["1626297863469-7f671c228f26"], true),
        new("bebek-takim", "Pamuklu Eşofman Takımı", "Lacivert", "#1c2350", 690, null, Baby, "%100 pamuk", "Emekleme dönemi için dizleri rahat, sade eşofman takımı.", ["1605644235751-709c7254e3e3"]),
        new("bebek-elbise", "Fırfırlı Pamuk Elbise", "Kırık Beyaz", "#ece4d8", 850, null, Baby, "%100 pamuk vual", "Fırfır kollu, astarlı özel gün elbisesi. Arkadan düğmelidir.", ["1684244160171-97f5dac39204"]),

        new("canta", "Deri Tote Çanta", "Taba", "#a5602f", 3290, null, One, "%100 dana derisi", "15 inç dizüstü bilgisayar sığan, tek bölmeli tote. Eskitilmiş deri kullandıkça parlar.", ["1624687943971-e86af76d57de"], true),
        new("canta", "Kemer Detaylı El Çantası", "Taba", "#a5602f", 2890, 3490, One, "%100 dana derisi", "Tokalı kemer detaylı, fermuarlı el çantası. Çıkarılabilir omuz askısı vardır.", ["1691480250099-a63081ecfcb8"]),
        new("canta", "Kapaklı Sırt Çantası", "Siyah", "#1b1b1d", 2490, null, One, "%100 dana derisi", "Mıknatıslı kapaklı, küçük boy sırt çantası. Arkasında gizli cebi bulunur.", ["1680039211156-66c721b87625"]),
        new("canta", "Silindir El Çantası", "Siyah", "#1b1b1d", 2790, null, One, "%100 dana derisi", "Çift kemerli, geniş tabanlı el çantası. Metal ayakları deriyi korur.", ["1705909237050-7a7625b47fac"]),
        new("canta", "Yapılandırılmış Mini Çanta", "Petrol", "#1f6b77", 2190, 2690, One, "%100 dana derisi", "Kilit tokalı, elde ya da çapraz taşınan mini çanta.", ["1594223274512-ad4803739b7c"]),
        new("canta", "Deri Satchel", "Gri", "#7d7480", 2690, null, One, "%100 dana derisi", "İki tokalı klasik satchel. A4 dosya ve tablet sığar.", ["1605733513597-a8f8341084e6"]),
        new("ayakkabi", "Süet Detaylı Sneaker", "Beyaz", "#f4f4f2", 2290, null, Shoes, "Dış %70 deri, %30 süet; taban kauçuk", "Dikişli tabanlı, sade deri sneaker. Dar kalıptır, geniş ayaklar için bir numara büyük alın.", ["1603808033192-082d6919d3e1"], true),
        new("taki", "Altın Kaplama Bilezik Seti", "Altın", "#c99a35", 890, null, One, "Pirinç üzeri 18 ayar altın kaplama", "Tek tek ya da birlikte takılan bilezikler. Parfüm ve suyla temastan koruyun.", ["1611107683227-e9060eccd846"], true),
        new("taki", "Taşlı Bileklik Seti", "Rose", "#d9a07c", 690, 850, One, "Pirinç üzeri rose kaplama, zirkon taş", "İki parçalı, esnek ipli bileklik seti. Her bileğe uyar.", ["1611591437281-460bfbe1220a"]),
        new("diger-aksesuar", "Dikişli Deri Kemer", "Taba", "#a5602f", 790, null, ["85", "95", "105"], "%100 dana derisi", "Kenarı kontrast dikişli, 3,5 cm genişliğinde kemer. Beden, orta deliğe kadar olan uzunluktur.", ["1624222247344-550fb60583dc"]),
        new("diger-aksesuar", "Kemik Çerçeve Güneş Gözlüğü", "Siyah", "#1b1b1d", 1190, null, One, "Asetat çerçeve, UV400 cam", "Köşeli klasik çerçeve. Kılıfı ve temizleme beziyle gelir.", ["1572635196237-14b3f281503f"]),
        new("diger-aksesuar", "Yıkanmış Pamuk Şapka", "Füme", "#55565c", 490, null, One, "%100 pamuk", "Taş yıkama görünümlü, arkadan ayarlanabilir şapka.", ["1521369909029-2afed882baee"]),
        new("diger-aksesuar", "Ekose Yün Şal", "Turuncu", "#b0662f", 990, 1290, One, "%100 yün", "Püsküllü, geniş ekose şal. Omuza atkı, dizde battaniye olur.", ["1789845137280-8fd8eee7e691"]),
    ];

    private static readonly string[] SizeOrder =
        [.. One, .. Women, "XXL", .. WomenBottom, "44", "46", "48", "50", "52", "54", "56", .. MenBottom, .. Shoes, .. Baby, "85", "95", "105"];

    /// <summary>XS &lt; S &lt; M... sırası; listede olmayan beden sona gider.</summary>
    public static int SizeRank(string size) => Array.IndexOf(SizeOrder, size) is var i and >= 0 ? i : SizeOrder.Length;

    public async Task RunAsync(CancellationToken ct = default)
    {
        await SeedAdminAsync(ct);
        if (await db.Categories.AnyAsync(ct)) return;

        var categories = new Dictionary<string, Category>();
        foreach (var (dep, i) in Tree.Select((x, i) => (x, i)))
        {
            var parent = new Category { Slug = dep.Slug, Name = dep.Name, SortOrder = i };
            foreach (var (child, j) in dep.Children.Select((x, j) => (x, j)))
                categories[child.Slug] = new Category { Slug = child.Slug, Name = child.Name, SortOrder = j, Parent = parent };
        }
        db.Categories.AddRange(categories.Values);

        var now = DateTime.UtcNow;
        foreach (var (item, i) in Items.Select((x, i) => (x, i)))
        {
            var category = categories[item.Cat];
            var product = new Product
            {
                Slug = TurkishText.Slug($"{item.Name} {item.Color}"), Name = item.Name, Description = item.Description,
                Material = item.Material, Color = item.Color, ColorHex = item.Hex, Price = item.Price, CompareAtPrice = item.Old,
                IsFeatured = item.Featured, Category = category, CreatedAt = now.AddDays(-(i * 7 % 60)).AddMinutes(-i),
                Images = item.Photos.Select(p => $"https://images.unsplash.com/photo-{p}").ToList(),
                Variants = item.Sizes.Select((size, s) => new ProductVariant
                {
                    Size = size, SortOrder = SizeRank(size),
                    // Sabit ama düzensiz dağılım: bazı bedenler tükenmiş, bazıları azalmış görünür.
                    Stock = item.Sizes.Length == 1 ? 4 + i % 9 : (i * 5 + s * 7) % 13,
                }).ToList(),
            };
            product.SearchText = AdminController.SearchTextFor(product, category);
            db.Products.Add(product);
        }

        db.Coupons.AddRange(
            new Coupon { Code = "HOSGELDIN", Type = CouponType.Percent, Value = 10, MinSubtotal = 500 },
            new Coupon { Code = "RICH250", Type = CouponType.Amount, Value = 250, MinSubtotal = 2500 });
        await db.SaveChangesAsync(ct);
    }

    private async Task SeedAdminAsync(CancellationToken ct)
    {
        var (email, password) = (config["Seed:AdminEmail"], config["Seed:AdminPassword"]);
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;
        if (await db.Users.AnyAsync(x => x.Role == UserRole.Admin, ct)) return;
        var admin = new User { FullName = "Mağaza Yöneticisi", Email = AuthService.NormalizeEmail(email), Role = UserRole.Admin };
        admin.PasswordHash = hasher.HashPassword(admin, password);
        db.Users.Add(admin);
        await db.SaveChangesAsync(ct);
    }
}
