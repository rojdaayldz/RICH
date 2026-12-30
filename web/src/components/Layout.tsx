import { useEffect, useState, type FormEvent } from 'react'
import { Link, NavLink, Outlet, useLocation, useNavigate } from 'react-router'
import { countItems, useCart } from '../lib/cart'
import { useCategories, useMe } from '../lib/queries'
import { Drawer, Icon, Logo, formValues } from './ui'

function Search() {
  const navigate = useNavigate()
  const submit = (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault()
    const q = formValues(e.currentTarget).q?.trim()
    if (q) navigate(`/urunler?q=${encodeURIComponent(q)}`)
  }
  return (
    <form className="search" role="search" onSubmit={submit}>
      <input name="q" type="search" placeholder="Ürün, renk ya da kategori ara" aria-label="Mağazada ara" />
      <button className="icon-btn" aria-label="Ara"><Icon name="search" /></button>
    </form>
  )
}

function Header() {
  const { data: categories = [] } = useCategories()
  const { data: me } = useMe()
  const count = countItems(useCart())
  const [menu, setMenu] = useState(false)
  const { pathname, search } = useLocation()
  useEffect(() => setMenu(false), [pathname, search])
  return (
    <header className="site-header">
      <p className="strip">1.500 TL ve üzeri siparişlerde kargo ücretsiz <span>500 TL üzerine %10 indirim: <b>HOSGELDIN</b></span></p>
      <div className="wrap bar">
        <button className="icon-btn only-small" onClick={() => setMenu(true)} aria-label="Menüyü aç"><Icon name="menu" /></button>
        <Logo />
        <Search />
        <nav className="tools" aria-label="Hesap ve sepet">
          <Link className="icon-btn" to={me ? '/hesabim' : '/giris'} aria-label={me ? 'Hesabım' : 'Giriş yap'}><Icon name="user" /><span>{me ? 'Hesabım' : 'Giriş yap'}</span></Link>
          <Link className="icon-btn" to="/hesabim/favoriler" aria-label="Favoriler"><Icon name="heart" /><span>Favoriler</span></Link>
          <Link className="icon-btn" to="/sepet" aria-label={`Sepet, ${count} ürün`}><Icon name="bag" /><span>Sepet</span>{count > 0 && <b className="count">{count}</b>}</Link>
        </nav>
      </div>
      <nav className="wrap departments" aria-label="Reyonlar">
        {categories.map((d) => (
          <div key={d.slug} className="dep">
            <NavLink to={`/kategori/${d.slug}`}>{d.name}</NavLink>
            <ul>{d.children.map((c) => <li key={c.slug}><Link to={`/kategori/${d.slug}/${c.slug}`}>{c.name}</Link></li>)}</ul>
          </div>
        ))}
        <Link className="sale-link" to="/urunler?sale=true">İndirim</Link>
      </nav>
      <Drawer open={menu} onClose={() => setMenu(false)} title="Menü" side="left">
        <nav className="mobile-menu" aria-label="Mobil menü">
          {categories.map((d) => (
            <details key={d.slug}><summary>{d.name}</summary>
              <Link to={`/kategori/${d.slug}`}>Tüm {d.name} ürünleri</Link>
              {d.children.map((c) => <Link key={c.slug} to={`/kategori/${d.slug}/${c.slug}`}>{c.name}</Link>)}
            </details>
          ))}
          <Link className="sale-link" to="/urunler?sale=true">İndirim</Link>
          <Link to="/siparis-takip">Sipariş takibi</Link>
        </nav>
      </Drawer>
    </header>
  )
}

const Footer = () => (
  <footer className="site-footer">
    <div className="wrap">
      <div><Logo /><p>Kadın, erkek, bebek giyim ve aksesuar.</p></div>
      <nav aria-label="Yardım"><h2>Yardım</h2>
        <Link to="/siparis-takip">Sipariş takibi</Link><Link to="/bilgi/teslimat-iade">Teslimat ve iade</Link><Link to="/bilgi/beden-rehberi">Beden rehberi</Link>
      </nav>
      <nav aria-label="Kurumsal"><h2>Kurumsal</h2>
        <Link to="/bilgi/hakkinda">Proje hakkında</Link><Link to="/bilgi/gizlilik">Gizlilik ve çerezler</Link><Link to="/bilgi/satis-sozlesmesi">Mesafeli satış koşulları</Link>
      </nav>
      <p className="demo-note">Bu site bir portfolyo projesidir. Ödeme test modundadır; ürün gönderilmez, para çekilmez. Fotoğraflar: Unsplash.</p>
    </div>
  </footer>
)

export function Layout() {
  const { pathname } = useLocation()
  useEffect(() => { window.scrollTo(0, 0) }, [pathname])
  return <><a className="skip" href="#icerik">İçeriğe geç</a><Header /><main id="icerik"><Outlet /></main><Footer /></>
}
