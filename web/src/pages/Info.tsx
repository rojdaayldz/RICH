import type { ReactNode } from 'react'
import { useParams } from 'react-router'
import { Empty } from '../components/ui'

const table = (head: string[], rows: string[][]) => (
  <div className="table-scroll"><table><thead><tr>{head.map((h) => <th key={h}>{h}</th>)}</tr></thead><tbody>{rows.map((r) => <tr key={r[0]}>{r.map((c, i) => <td key={i}>{c}</td>)}</tr>)}</tbody></table></div>
)

const pages: Record<string, { title: string; body: ReactNode }> = {
  'teslimat-iade': { title: 'Teslimat ve iade', body: <>
    <h2>Teslimat</h2><p>Siparişler 2-4 iş günü içinde teslim edilir. 1.500 TL ve üzeri siparişlerde kargo ücretsizdir, altında 79,90 TL alınır.</p>
    <h2>İptal</h2><p>Kargoya verilmemiş siparişi Hesabım sayfasından iptal edebilirsiniz. Tutar aynı karta iade edilir.</p>
    <h2>İade</h2><p>Ürünü teslim aldıktan sonra 14 gün içinde, etiketi üzerinde ve kullanılmamış olarak iade edebilirsiniz.</p></> },
  'beden-rehberi': { title: 'Beden rehberi', body: <>
    <p>Ölçüler vücut ölçüsüdür, santimetre cinsindendir. İki beden arasında kaldıysanız bol kesimlerde küçüğü seçin.</p>
    <h2>Kadın</h2>{table(['Beden', 'Numara', 'Göğüs', 'Bel', 'Kalça'], [['XS', '34', '80-84', '62-66', '88-92'], ['S', '36', '84-88', '66-70', '92-96'], ['M', '38', '88-92', '70-74', '96-100'], ['L', '40', '92-97', '74-79', '100-105'], ['XL', '42', '97-102', '79-84', '105-110']])}
    <h2>Erkek</h2>{table(['Beden', 'Takım', 'Göğüs', 'Bel'], [['S', '46', '90-94', '78-82'], ['M', '48', '94-98', '82-86'], ['L', '50', '98-102', '86-90'], ['XL', '52', '102-106', '90-94'], ['XXL', '54', '106-110', '94-98']])}
    <h2>Bebek</h2>{table(['Yaş', 'Boy', 'Kilo (kg)'], [['0-3 Ay', '50-62', '3-6'], ['3-6 Ay', '62-68', '6-8'], ['6-9 Ay', '68-74', '8-9'], ['9-12 Ay', '74-80', '9-10'], ['12-18 Ay', '80-86', '10-12']])}</> },
  hakkinda: { title: 'Proje hakkında', body: <>
    <p>RICH, Süleyman Demirel Üniversitesi Bilgisayar Mühendisliği’nde Arzu Küçük, Rojda Yıldız ve Buket Karaçalı’nın grup projesi olarak başladı. Bu sürüm, projenin baştan yazılmış hâlidir.</p>
    <p>Arka uçta ASP.NET Core ve PostgreSQL, ön yüzde React ve TypeScript kullanılır. Stok, kupon, sipariş ve iptal akışları gerçektir; yalnızca ödeme test modundadır ve ürün gönderilmez.</p></> },
  gizlilik: { title: 'Gizlilik ve çerezler', body: <>
    <p>Bu bir demo sitedir. Lütfen gerçek adres, telefon ya da kart bilgisi girmeyin.</p>
    <h2>Ne saklanır?</h2><p>Hesap açarsanız adınız, e-postanız ve geri döndürülemez biçimde özetlenmiş şifreniz; sipariş verirseniz teslimat bilgileriniz saklanır. Kart numarası tarayıcınızdan çıkmaz ve hiçbir yerde saklanmaz.</p>
    <h2>Çerezler</h2><p>Yalnızca oturumunuzu açık tutan iki zorunlu çerez kullanılır. Reklam ya da izleme çerezi yoktur. Sepetiniz tarayıcınızda tutulur.</p>
    <h2>Silme</h2><p>Hesabınızı Bilgilerim sayfasından silebilirsiniz. Sipariş kayıtları hesabınızla bağı koparılarak kalır.</p></> },
  'satis-sozlesmesi': { title: 'Mesafeli satış koşulları', body: <>
    <p>Bu metin demo amaçlı bir özettir; hukuki sözleşme değildir. Sitede gerçek satış yapılmaz.</p>
    <h2>Fiyat ve ödeme</h2><p>Fiyatlara KDV dahildir. Ödenecek tutar, kargo ve indirimlerle birlikte onaydan önce gösterilir.</p>
    <h2>Teslimat</h2><p>Ürün, sipariş sırasında belirtilen adrese teslim edilir.</p>
    <h2>Cayma hakkı</h2><p>Teslimden sonra 14 gün içinde gerekçe göstermeden cayılabilir.</p></> },
}

export function Info() {
  const page = pages[useParams().slug ?? '']
  if (!page) return <Empty title="Sayfa bulunamadı" to="/" action="Ana sayfaya dön" />
  return <article className="wrap section prose"><title>{`${page.title} | RICH`}</title><h1>{page.title}</h1>{page.body}</article>
}
