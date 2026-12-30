import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { Link, useParams } from 'react-router'
import { FavoriteButton, ProductGrid } from '../components/ProductCard'
import { Drawer, Empty, Loading, Notice, Photo, Price, formValues } from '../components/ui'
import { api } from '../lib/api'
import { cart } from '../lib/cart'
import { date, money } from '../lib/format'
import { useMe } from '../lib/queries'
import type { ProductDetail } from '../lib/types'

const Stars = ({ value }: { value: number }) => (
  <span className="stars" role="img" aria-label={`5 üzerinden ${value.toLocaleString('tr-TR', { maximumFractionDigits: 1 })}`} style={{ '--fill': `${value * 20}%` } as React.CSSProperties}>★★★★★</span>
)

export function ProductPage() {
  const { slug } = useParams()
  const { data, error } = useQuery({ queryKey: ['product', slug], queryFn: () => api<ProductDetail>(`/products/${slug}`) })
  if (error) return <Empty title="Ürün bulunamadı" to="/urunler" action="Ürünlere dön">{error.message}</Empty>
  return data ? <Detail key={data.id} product={data} /> : <Loading />
}

function Detail({ product: p }: { product: ProductDetail }) {
  const single = p.variants.length === 1 ? p.variants[0] : undefined
  const [variantId, setVariantId] = useState(single?.id)
  const [needSize, setNeedSize] = useState(false)
  const [added, setAdded] = useState(false)
  const selected = p.variants.find((v) => v.id === variantId)
  const soldOut = p.variants.every((v) => v.stock === 0)

  const add = () => {
    if (!selected) return setNeedSize(true)
    cart.add(selected.id, selected.stock)
    setAdded(true)
  }

  return (
    <div className="wrap">
      <title>{`${p.name} | RICH`}</title>
      <nav className="crumbs" aria-label="Konum">
        <Link to="/">Ana sayfa</Link><Link to={`/kategori/${p.department.slug}`}>{p.department.name}</Link>
        <Link to={`/kategori/${p.department.slug}/${p.category.slug}`}>{p.category.name}</Link><span>{p.name}</span>
      </nav>
      <div className="product">
        <div className={`gallery has-${Math.min(p.images.length, 3)}`}>
          {p.images.map((src, i) => <div className="plate" key={src}><Photo src={src} alt={`${p.name}, ${p.color}${i ? `, görünüm ${i + 1}` : ''}`} sizes="(max-width: 900px) 100vw, 55vw" eager={i === 0} /></div>)}
        </div>
        <div className="buy">
          <h1>{p.name}</h1>
          {p.rating && <a href="#yorumlar" className="rating"><Stars value={p.rating} />{p.reviews.length} değerlendirme</a>}
          <Price price={p.price} old={p.compareAtPrice} />
          <p className="card-color"><i style={{ background: p.colorHex }} />{p.color}</p>
          {!single && (
            <fieldset className="sizes">
              <legend>Beden{selected && `: ${selected.size}`}</legend>
              <Link to="/bilgi/beden-rehberi">Beden rehberi</Link>
              <div className="chips">
                {p.variants.map((v) => (
                  <label key={v.id} className={v.stock ? '' : 'is-out'}>
                    <input type="radio" name="size" disabled={!v.stock} checked={v.id === variantId} onChange={() => { setVariantId(v.id); setNeedSize(false) }} />{v.size}{!v.stock && <span className="sr"> tükendi</span>}
                  </label>
                ))}
              </div>
            </fieldset>
          )}
          {needSize && <Notice error={new Error('Önce bedeninizi seçin.')} />}
          {selected && selected.stock > 0 && selected.stock <= 3 && <p className="low">Bu bedende son {selected.stock} ürün</p>}
          <div className="buy-actions">
            <button className="btn is-wide" disabled={soldOut} onClick={add}>{soldOut ? 'Tükendi' : 'Sepete ekle'}</button>
            <FavoriteButton id={p.id} name={p.name} />
          </div>
          <p>{p.description}</p>
          <dl className="specs">
            <div><dt>Malzeme</dt><dd>{p.material}</dd></div>
            <div><dt>Teslimat</dt><dd>2-4 iş günü. 1.500 TL ve üzeri ücretsiz.</dd></div>
            <div><dt>İade</dt><dd>Teslimden sonra 14 gün içinde. <Link to="/bilgi/teslimat-iade">Koşullar</Link></dd></div>
          </dl>
        </div>
      </div>
      <Reviews product={p} />
      <section className="section"><div className="section-head"><h2>Benzer ürünler</h2></div><ProductGrid products={p.related} /></section>
      <Drawer open={added} onClose={() => setAdded(false)} title="Sepete eklendi">
        <div className="added">
          <div className="plate"><Photo src={p.images[0]} alt="" sizes="120px" /></div>
          <div><strong>{p.name}</strong><p>{p.color}{!single && `, ${selected?.size}`}</p><p>{money(p.price)}</p></div>
        </div>
        <Link className="btn is-wide" to="/sepet">Sepete git</Link>
        <button className="btn is-wide is-quiet" onClick={() => setAdded(false)}>Alışverişe devam et</button>
      </Drawer>
    </div>
  )
}

function Reviews({ product }: { product: ProductDetail }) {
  const { data: me } = useMe()
  const client = useQueryClient()
  const send = useMutation({
    mutationFn: (v: Record<string, string>) => api(`/products/${product.id}/reviews`, 'POST', { rating: Number(v.rating), comment: v.comment }),
    onSuccess: () => client.invalidateQueries({ queryKey: ['product', product.slug] }),
  })
  const submit = (e: FormEvent<HTMLFormElement>) => { e.preventDefault(); send.mutate(formValues(e.currentTarget)) }
  return (
    <section className="section reviews" id="yorumlar">
      <h2>Değerlendirmeler</h2>
      {product.reviews.length === 0 && <p>Bu ürün henüz değerlendirilmedi. Yalnızca ürünü teslim alan müşteriler yorum yazabilir.</p>}
      {product.reviews.map((r) => <article key={r.id}><Stars value={r.rating} /><p>{r.comment}</p><small>{r.author}, {date(r.createdAt)}</small></article>)}
      {me && !send.isSuccess && (
        <details><summary>Değerlendirme yaz</summary>
          <form onSubmit={submit} className="form">
            <div className="field"><label htmlFor="rating">Puan</label><select id="rating" name="rating" defaultValue="5">{[5, 4, 3, 2, 1].map((n) => <option key={n} value={n}>{n} yıldız</option>)}</select></div>
            <div className="field"><label htmlFor="comment">Yorumunuz</label><textarea id="comment" name="comment" rows={3} required minLength={10} maxLength={1000} /></div>
            <Notice error={send.error} />
            <button className="btn" disabled={send.isPending}>Gönder</button>
          </form>
        </details>
      )}
      {send.isSuccess && <Notice>Teşekkürler, değerlendirmeniz yayınlandı.</Notice>}
    </section>
  )
}
