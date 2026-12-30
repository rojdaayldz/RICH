import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router'
import { ProductGrid } from '../components/ProductCard'
import { Loading, Photo } from '../components/ui'
import { api } from '../lib/api'
import { byHue } from '../lib/color'
import type { ProductPage } from '../lib/types'

const u = (id: string) => `https://images.unsplash.com/photo-${id}`

const departments = [
  { to: '/kategori/kadin', name: 'Kadın', image: u('1596703343725-7ca01bda9a45') },
  { to: '/kategori/erkek', name: 'Erkek', image: u('1619603364937-8d7af41ef206') },
  { to: '/kategori/bebek', name: 'Bebek', image: u('1768693602418-260d828b878d') },
  { to: '/kategori/aksesuar', name: 'Aksesuar', image: u('1624687943971-e86af76d57de') },
]

export function Home() {
  const featured = useQuery({ queryKey: ['products', 'home'], queryFn: () => api<ProductPage>('/products?pageSize=8') })
  const sale = useQuery({ queryKey: ['products', 'home-sale'], queryFn: () => api<ProductPage>('/products?sale=true&pageSize=4') })
  return (
    <>
      <title>RICH | Kadın, erkek, bebek giyim ve aksesuar</title>
      <section className="hero">
        <Link to="/kategori/kadin/kadin-dis-giyim" className="hero-photo"><Photo src={u('1762605135318-f34a993cbcf0')} alt="Lacivert uzun paltolu, bej elbiseli kadın" sizes="(max-width: 900px) 50vw, 33vw" eager /><span>Kadın dış giyim</span></Link>
        <div className="hero-text">
          <h1>Palto mevsimi</h1>
          <p>Yün kabanlar, kruvaze paltolar ve altına giyilecek kalın trikolar.</p>
          <Link className="btn is-light" to="/urunler?q=yün">Yünlüleri gör</Link>
        </div>
        <Link to="/kategori/erkek/erkek-dis-giyim" className="hero-photo"><Photo src={u('1669575903350-9a349b411810')} alt="Kahverengi yün paltolu erkek" sizes="(max-width: 900px) 50vw, 33vw" eager /><span>Erkek dış giyim</span></Link>
      </section>

      <section className="wrap section">
        <div className="section-head"><h2>Öne çıkanlar</h2><Link to="/urunler">Tüm ürünler</Link></div>
        {featured.data ? <ProductGrid products={featured.data.items} /> : <Loading />}
      </section>

      {featured.data && (
        <section className="section palette">
          <div className="wrap section-head"><h2>Renge göre seç</h2></div>
          <div className="swatches">
            {byHue(featured.data.facets.colors).map((c) => (
              <Link key={c.name} to={`/urunler?color=${encodeURIComponent(c.name)}`} style={{ background: c.hex }}><span>{c.name}</span></Link>
            ))}
          </div>
        </section>
      )}

      <section className="wrap section departments-tiles">
        {departments.map((d) => (
          <Link key={d.to} to={d.to}><Photo src={d.image} alt="" sizes="(max-width: 700px) 50vw, 25vw" /><h2>{d.name}</h2></Link>
        ))}
      </section>

      {!!sale.data?.items.length && (
        <section className="wrap section">
          <div className="section-head"><h2>İndirimdekiler</h2><Link to="/urunler?sale=true">Tüm indirimler</Link></div>
          <ProductGrid products={sale.data.items} />
        </section>
      )}

      <section className="wrap assurances">
        <p><strong>1.500 TL üzeri ücretsiz kargo</strong>Altındaki siparişlerde 79,90 TL.</p>
        <p><strong>14 gün içinde iade</strong>Etiketi üzerinde olan ürünlerde.</p>
        <p><strong>Kapıda ödeme</strong>Kart girmeden de sipariş verebilirsiniz.</p>
      </section>
    </>
  )
}
