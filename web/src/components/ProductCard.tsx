import { Link, useLocation, useNavigate } from 'react-router'
import { useFavorites, useMe, useToggleFavorite } from '../lib/queries'
import type { ProductCard as Product } from '../lib/types'
import { Icon, Photo, Price } from './ui'

export function FavoriteButton({ id, name }: { id: number; name: string }) {
  const { data: me } = useMe()
  const { data: favorites } = useFavorites()
  const toggle = useToggleFavorite()
  const navigate = useNavigate()
  const { pathname, search } = useLocation()
  const saved = !!me && !!favorites?.some((p) => p.id === id)
  const on = toggle.isPending ? toggle.variables.on : saved
  return (
    <button type="button" className={`fav ${on ? 'is-on' : ''}`} aria-pressed={on} aria-label={`${name}: favorilere ekle`}
      onClick={() => me ? toggle.mutate({ id, on: !on }) : navigate(`/giris?next=${encodeURIComponent(pathname + search)}`)}>
      <Icon name="heart" />
    </button>
  )
}

export function ProductCard({ product: p, eager }: { product: Product; eager?: boolean }) {
  return (
    <article className={`card ${p.inStock ? '' : 'is-out'}`}>
      <Link to={`/urun/${p.slug}`} className="card-link">
        <div className="plate">
          <Photo src={p.images[0]} alt={`${p.name}, ${p.color}`} sizes="(max-width: 700px) 50vw, 25vw" eager={eager} />
          {p.images[1] && <span className="plate-alt"><Photo src={p.images[1]} alt="" sizes="(max-width: 700px) 50vw, 25vw" /></span>}
          {!p.inStock && <span className="tag">Tükendi</span>}
        </div>
        <h3>{p.name}</h3>
        <p className="card-color"><i style={{ background: p.colorHex }} />{p.color}</p>
        <Price price={p.price} old={p.compareAtPrice} />
      </Link>
      <FavoriteButton id={p.id} name={p.name} />
    </article>
  )
}

export const ProductGrid = ({ products, eager = 0 }: { products: Product[]; eager?: number }) => (
  <div className="grid">{products.map((p, i) => <ProductCard key={p.id} product={p} eager={i < eager} />)}</div>
)
