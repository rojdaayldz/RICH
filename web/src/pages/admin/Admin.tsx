import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { Link, NavLink, Route, Routes, useNavigate, useParams } from 'react-router'
import { Empty, Field, Loading, Logo, Notice, Photo, Select, formValues } from '../../components/ui'
import { api } from '../../lib/api'
import { date, dateTime, money, statusLabel } from '../../lib/format'
import { useCategories, useMe } from '../../lib/queries'
import type { Order, OrderStatus } from '../../lib/types'
import { useLogout } from '../Account'

type Dashboard = {
  revenue30: number; orders30: number; pendingOrders: number; customers: number
  daily: { day: string; total: number; orders: number }[]
  lowStock: { productName: string; color: string; size: string; stock: number; productId: number }[]
}
type ProductRow = { id: number; slug: string; name: string; color: string; category: string; price: number; compareAtPrice: number | null; stock: number; isActive: boolean; image: string }
type ProductInput = {
  name: string; description: string; material: string; color: string; colorHex: string; price: number; compareAtPrice: number | null
  categorySlug: string; images: string[]; isFeatured: boolean; isActive: boolean; variants: { size: string; stock: number }[]
}
type Coupon = { id: number; code: string; type: 'Percent' | 'Amount'; value: number; minSubtotal: number; expiresAt: string | null; usageLimit: number | null; usedCount: number; isActive: boolean }

export default function Admin() {
  const { data: me, isPending } = useMe()
  const logout = useLogout()
  if (isPending) return <Loading />
  if (me?.role !== 'Admin') return <Empty title="Bu alan yöneticilere özel" to={me ? '/' : '/giris?next=/yonetim'} action={me ? 'Mağazaya dön' : 'Yönetici girişi'} />
  return (
    <div className="admin">
      <title>Yönetim | RICH</title>
      <nav aria-label="Yönetim"><Logo /><NavLink to="/yonetim" end>Genel bakış</NavLink><NavLink to="/yonetim/siparisler">Siparişler</NavLink><NavLink to="/yonetim/urunler">Ürünler</NavLink><NavLink to="/yonetim/kuponlar">Kuponlar</NavLink><Link to="/">Mağazayı gör</Link><button className="link" onClick={logout}>Çıkış yap</button></nav>
      <main>
        <Routes>
          <Route index element={<Overview />} /><Route path="siparisler" element={<Orders />} /><Route path="urunler" element={<Products />} />
          <Route path="urunler/:id" element={<ProductEditor />} /><Route path="kuponlar" element={<Coupons />} />
        </Routes>
      </main>
    </div>
  )
}

function Overview() {
  const { data, error } = useQuery({ queryKey: ['admin', 'dashboard'], queryFn: () => api<Dashboard>('/admin/dashboard') })
  if (error) return <Notice error={error} />
  if (!data) return <Loading />
  const max = Math.max(...data.daily.map((d) => d.total), 1)
  return <>
    <h1>Genel bakış</h1>
    <dl className="stats">
      <div><dt>Ciro, son 30 gün</dt><dd>{money(data.revenue30)}</dd></div><div><dt>Sipariş, son 30 gün</dt><dd>{data.orders30}</dd></div>
      <div><dt>Bekleyen sipariş</dt><dd>{data.pendingOrders}</dd></div><div><dt>Kayıtlı müşteri</dt><dd>{data.customers}</dd></div>
    </dl>
    <section className="panel"><h2>Günlük ciro</h2>
      {data.orders30 ? <>
        <div className="bars">{data.daily.map((d) => <div key={d.day} tabIndex={0} aria-label={`${date(d.day)}: ${money(d.total)}, ${d.orders} sipariş`}><i style={{ height: `${(d.total / max) * 100}%` }} /><span>{date(d.day)}<b>{money(d.total)}</b>{d.orders} sipariş</span></div>)}</div>
        <p className="bars-axis"><span>{date(data.daily[0]!.day)}</span><span>En yüksek gün: {money(max)}</span><span>{date(data.daily.at(-1)!.day)}</span></p>
      </> : <p>Son 30 günde sipariş yok. İlk siparişle birlikte grafik burada görünecek.</p>}
    </section>
    <section className="panel"><h2>Azalan stok</h2><div className="table-scroll"><table><thead><tr><th>Ürün</th><th>Renk</th><th>Beden</th><th className="num">Stok</th></tr></thead>
      <tbody>{data.lowStock.map((l) => <tr key={`${l.productId}-${l.size}`}><td><Link to={`/yonetim/urunler/${l.productId}`}>{l.productName}</Link></td><td>{l.color}</td><td>{l.size}</td><td className="num">{l.stock || <b className="is-sale">Tükendi</b>}</td></tr>)}</tbody></table></div></section>
  </>
}

const statusAction: Record<OrderStatus, string> = { Received: '', Preparing: 'Hazırlamaya başla', Shipped: 'Kargoya verildi', Delivered: 'Teslim edildi', Cancelled: 'İptal et' }

function Orders() {
  const client = useQueryClient()
  const [status, setStatus] = useState('')
  const { data } = useQuery({ queryKey: ['admin', 'orders', status], queryFn: () => api<Order[]>(`/admin/orders${status && `?status=${status}`}`) })
  const move = useMutation({
    mutationFn: (v: { number: string; status: OrderStatus }) => api(`/admin/orders/${v.number}/status`, 'PUT', { status: v.status }),
    onSettled: () => client.invalidateQueries({ queryKey: ['admin'] }),
  })
  return <>
    <div className="admin-head"><h1>Siparişler</h1><select aria-label="Duruma göre süz" value={status} onChange={(e) => setStatus(e.target.value)}><option value="">Tüm durumlar</option>{Object.entries(statusLabel).map(([k, v]) => <option key={k} value={k}>{v}</option>)}</select></div>
    <Notice error={move.error} />
    {!data ? <Loading /> : !data.length ? <Empty title="Sipariş yok">Bu duruma uyan sipariş bulunmuyor.</Empty> : (
      <div className="table-scroll"><table><thead><tr><th>Sipariş</th><th>Müşteri</th><th>İçerik</th><th className="num">Tutar</th><th>Durum</th><th /></tr></thead>
        <tbody>{data.map((o) => <tr key={o.number}>
          <td><strong>{o.number}</strong><small>{dateTime(o.createdAt)}</small></td>
          <td>{o.fullName}<small>{o.district}/{o.city}, {o.phone}</small></td>
          <td>{o.items.map((i) => <div key={i.slug + i.size}>{i.quantity} × {i.name}, {i.size}</div>)}</td>
          <td className="num">{money(o.total)}<small>{o.paymentMethod === 'Card' ? 'Kart' : 'Kapıda ödeme'}</small></td>
          <td><span className={`status is-${o.status.toLowerCase()}`}>{statusLabel[o.status]}</span></td>
          <td className="actions">{o.nextStatuses.map((s) => <button key={s} className={s === 'Cancelled' ? 'link' : 'btn is-small'} disabled={move.isPending} onClick={() => (s !== 'Cancelled' || confirm(`${o.number} iptal edilsin mi? Stok geri eklenir.`)) && move.mutate({ number: o.number, status: s })}>{statusAction[s]}</button>)}</td>
        </tr>)}</tbody></table></div>
    )}
  </>
}

function Products() {
  const [q, setQ] = useState('')
  const { data } = useQuery({ queryKey: ['admin', 'products', q], queryFn: () => api<ProductRow[]>(`/admin/products?q=${encodeURIComponent(q)}`), placeholderData: (p) => p })
  return <>
    <div className="admin-head"><h1>Ürünler</h1><input type="search" placeholder="Ürün ara" aria-label="Ürün ara" value={q} onChange={(e) => setQ(e.target.value)} /><Link className="btn" to="/yonetim/urunler/yeni">Ürün ekle</Link></div>
    {!data ? <Loading /> : <div className="table-scroll"><table><thead><tr><th /><th>Ürün</th><th>Kategori</th><th className="num">Fiyat</th><th className="num">Stok</th><th>Durum</th></tr></thead>
      <tbody>{data.map((p) => <tr key={p.id}><td><div className="plate thumb"><Photo src={p.image} alt="" sizes="48px" /></div></td><td><Link to={`/yonetim/urunler/${p.id}`}>{p.name}</Link><small>{p.color}</small></td><td>{p.category}</td><td className="num">{money(p.price)}{p.compareAtPrice && <small><s>{money(p.compareAtPrice)}</s></small>}</td><td className="num">{p.stock}</td><td>{p.isActive ? 'Satışta' : 'Gizli'}</td></tr>)}</tbody></table></div>}
  </>
}

function ProductEditor() {
  const { id = '' } = useParams()
  const isNew = id === 'yeni'
  const { data, error } = useQuery({ queryKey: ['admin', 'product', id], queryFn: () => api<ProductInput>(`/admin/products/${id}`), enabled: !isNew, gcTime: 0 })
  const { data: categories } = useCategories()
  if (error) return <Notice error={error} />
  if (!categories || (!isNew && !data)) return <Loading />
  return <ProductForm key={id} id={isNew ? null : id} initial={data} />
}

function ProductForm({ id, initial }: { id: string | null; initial?: ProductInput }) {
  const { data: categories = [] } = useCategories()
  const client = useQueryClient()
  const navigate = useNavigate()
  const [variants, setVariants] = useState(initial?.variants ?? [{ size: 'S', stock: 0 }, { size: 'M', stock: 0 }, { size: 'L', stock: 0 }])
  const save = useMutation({
    mutationFn: (v: Record<string, string>) => {
      const body: ProductInput = {
        name: v.name!, description: v.description!, material: v.material!, color: v.color!, colorHex: v.colorHex!,
        price: Number(v.price), compareAtPrice: v.compareAtPrice ? Number(v.compareAtPrice) : null, categorySlug: v.categorySlug!,
        images: v.images!.split('\n').map((s) => s.trim()).filter(Boolean), isFeatured: !!v.isFeatured, isActive: !!v.isActive, variants,
      }
      return id ? api(`/admin/products/${id}`, 'PUT', body) : api('/admin/products', 'POST', body)
    },
    onSuccess: () => {
      for (const key of ['admin', 'products', 'product']) client.invalidateQueries({ queryKey: [key] })
      navigate('/yonetim/urunler')
    },
  })
  const edit = (i: number, patch: Partial<ProductInput['variants'][number]>) => setVariants(variants.map((v, j) => (i === j ? { ...v, ...patch } : v)))
  const submit = (e: FormEvent<HTMLFormElement>) => { e.preventDefault(); save.mutate(formValues(e.currentTarget)) }
  return (
    <form className="form product-form" onSubmit={submit}>
      <h1>{id ? 'Ürünü düzenle' : 'Ürün ekle'}</h1>
      <Field label="Ürün adı" name="name" required minLength={3} maxLength={120} defaultValue={initial?.name} />
      <div className="row">
        <Select label="Kategori" name="categorySlug" required defaultValue={initial?.categorySlug}>{categories.map((d) => <optgroup key={d.slug} label={d.name}>{d.children.map((c) => <option key={c.slug} value={c.slug}>{c.name}</option>)}</optgroup>)}</Select>
        <Field label="Malzeme" name="material" required maxLength={200} defaultValue={initial?.material} />
      </div>
      <div className="row">
        <Field label="Satış fiyatı (TL)" name="price" type="number" min="1" step="0.01" required defaultValue={initial?.price} />
        <Field label="İndirimsiz fiyat (TL)" name="compareAtPrice" type="number" min="1" step="0.01" hint="Boş bırakırsanız ürün indirimde görünmez." defaultValue={initial?.compareAtPrice ?? ''} />
      </div>
      <div className="row">
        <Field label="Renk adı" name="color" required maxLength={40} defaultValue={initial?.color} />
        <Field label="Renk" name="colorHex" type="color" defaultValue={initial?.colorHex ?? '#1c2350'} />
      </div>
      <div className="field"><label htmlFor="description">Açıklama</label><textarea id="description" name="description" rows={4} required maxLength={2000} defaultValue={initial?.description} /></div>
      <div className="field"><label htmlFor="images">Görsel adresleri</label><textarea id="images" name="images" rows={3} required placeholder="https://..." defaultValue={initial?.images.join('\n')} /><small>Her satıra bir adres. İlki kapak görseli olur.</small></div>
      <fieldset><legend>Bedenler ve stok</legend>
        {variants.map((v, i) => <div className="variant-row" key={i}><input aria-label="Beden" required maxLength={20} value={v.size} onChange={(e) => edit(i, { size: e.target.value })} /><input aria-label={`${v.size} stoğu`} type="number" min="0" required value={v.stock} onChange={(e) => edit(i, { stock: Number(e.target.value) })} /><button type="button" className="link" onClick={() => setVariants(variants.filter((_, j) => j !== i))}>Kaldır</button></div>)}
        <button type="button" className="btn is-quiet" onClick={() => setVariants([...variants, { size: '', stock: 0 }])}>Beden ekle</button>
      </fieldset>
      <label className="check"><input type="checkbox" name="isActive" defaultChecked={initial?.isActive ?? true} />Satışta</label>
      <label className="check"><input type="checkbox" name="isFeatured" defaultChecked={initial?.isFeatured} />Ana sayfada öne çıkar</label>
      <Notice error={save.error} />
      <div className="row"><button className="btn" disabled={save.isPending}>Kaydet</button><Link className="btn is-quiet" to="/yonetim/urunler">Vazgeç</Link></div>
    </form>
  )
}

function Coupons() {
  const client = useQueryClient()
  const refresh = () => client.invalidateQueries({ queryKey: ['admin', 'coupons'] })
  const { data } = useQuery({ queryKey: ['admin', 'coupons'], queryFn: () => api<Coupon[]>('/admin/coupons') })
  const add = useMutation({
    mutationFn: (v: Record<string, string>) => api('/admin/coupons', 'POST', {
      code: v.code, type: v.type, value: Number(v.value), minSubtotal: Number(v.minSubtotal || 0),
      usageLimit: v.usageLimit ? Number(v.usageLimit) : null, expiresAt: v.expiresAt ? new Date(`${v.expiresAt}T23:59:59`).toISOString() : null,
    }),
    onSuccess: refresh,
  })
  const toggle = useMutation({ mutationFn: (c: Coupon) => api(`/admin/coupons/${c.id}/active`, 'PUT', !c.isActive), onSettled: refresh })
  const submit = (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault()
    const form = e.currentTarget
    add.mutate(formValues(form), { onSuccess: () => form.reset() })
  }
  if (!data) return <Loading />
  return <>
    <h1>Kuponlar</h1>
    <div className="table-scroll"><table><thead><tr><th>Kod</th><th>İndirim</th><th className="num">En az sepet</th><th className="num">Kullanım</th><th>Son gün</th><th /></tr></thead>
      <tbody>{data.map((c) => <tr key={c.id}><td><strong>{c.code}</strong></td><td>{c.type === 'Percent' ? `%${c.value}` : money(c.value)}</td><td className="num">{money(c.minSubtotal)}</td><td className="num">{c.usedCount}{c.usageLimit && ` / ${c.usageLimit}`}</td><td>{c.expiresAt ? date(c.expiresAt) : 'Süresiz'}</td><td className="actions"><button className="link" onClick={() => toggle.mutate(c)}>{c.isActive ? 'Durdur' : 'Etkinleştir'}</button></td></tr>)}</tbody></table></div>
    <form className="form is-narrow" onSubmit={submit}><h2>Kupon ekle</h2>
      <Field label="Kod" name="code" required pattern="[A-Za-z0-9]{3,20}" title="3-20 harf ya da rakam" />
      <div className="row"><Select label="Tür" name="type"><option value="Percent">Yüzde</option><option value="Amount">Tutar (TL)</option></Select><Field label="Değer" name="value" type="number" min="1" required /></div>
      <div className="row"><Field label="En az sepet (TL)" name="minSubtotal" type="number" min="0" /><Field label="Kullanım sınırı" name="usageLimit" type="number" min="1" /></div>
      <Field label="Son gün" name="expiresAt" type="date" /><Notice error={add.error} /><button className="btn" disabled={add.isPending}>Kuponu oluştur</button>
    </form>
  </>
}
