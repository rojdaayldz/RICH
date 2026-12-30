import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { Link, useParams, useSearchParams } from 'react-router'
import { ProductGrid } from '../components/ProductCard'
import { Drawer, Empty, Loading, Notice, formValues } from '../components/ui'
import { api } from '../lib/api'
import { useCategories } from '../lib/queries'
import type { ProductPage } from '../lib/types'

const sorts = { '': 'Önerilen', newest: 'En yeniler', 'price-asc': 'Fiyat: düşükten yükseğe', 'price-desc': 'Fiyat: yüksekten düşüğe' }
const filterKeys = ['color', 'size', 'minPrice', 'maxPrice', 'inStock']

export function Catalog() {
  const { department, category } = useParams()
  // Bütün filtreler adres çubuğundadır: bağlantı paylaşılabilir, geri tuşu beklendiği gibi çalışır.
  const [params, setParams] = useSearchParams()
  const [filtersOpen, setFiltersOpen] = useState(false)
  const { data: categories = [] } = useCategories()
  const dep = categories.find((d) => d.slug === department)
  const cat = dep?.children.find((c) => c.slug === category)

  const query = new URLSearchParams(params)
  if (department) query.set('department', department)
  if (category) query.set('category', category)
  const { data, error, isPlaceholderData } = useQuery({
    queryKey: ['products', query.toString()],
    queryFn: () => api<ProductPage>(`/products?${query}`),
    placeholderData: keepPreviousData,
  })

  const change = (edit: (p: URLSearchParams) => void) => {
    const next = new URLSearchParams(params)
    edit(next)
    if (next.get('page') === params.get('page')) next.delete('page')
    setParams(next)
  }
  const toggle = (key: string, value: string) => change((p) => {
    const values = p.getAll(key)
    p.delete(key)
    for (const v of values.includes(value) ? values.filter((x) => x !== value) : [...values, value]) p.append(key, v)
  })
  const clear = () => change((p) => filterKeys.forEach((k) => p.delete(k)))
  const setPrice = (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault()
    const v = formValues(e.currentTarget)
    change((p) => (['minPrice', 'maxPrice'] as const).forEach((k) => v[k] ? p.set(k, v[k]) : p.delete(k)))
  }

  const q = params.get('q')
  const title = cat?.name ?? dep?.name ?? (q ? `“${q}” için sonuçlar` : params.get('sale') ? 'İndirim' : 'Tüm ürünler')
  const activeCount = filterKeys.reduce((n, k) => n + params.getAll(k).length, 0)
  const pages = data ? Math.ceil(data.total / data.pageSize) : 0

  const filters = data && (
    <div className="filters">
      {dep && <section><h3>Kategori</h3><ul className="filter-links">
        <li><Link to={`/kategori/${dep.slug}`} aria-current={!cat}>Tümü</Link></li>
        {dep.children.map((c) => <li key={c.slug}><Link to={`/kategori/${dep.slug}/${c.slug}`} aria-current={c === cat}>{c.name}</Link></li>)}
      </ul></section>}
      <section><h3>Beden</h3><div className="chips">
        {data.facets.sizes.map((s) => <button key={s} aria-pressed={params.getAll('size').includes(s)} onClick={() => toggle('size', s)}>{s}</button>)}
      </div></section>
      <section><h3>Renk</h3><div className="color-list">
        {data.facets.colors.map((c) => <button key={c.name} aria-pressed={params.getAll('color').includes(c.name)} onClick={() => toggle('color', c.name)}><i style={{ background: c.hex }} />{c.name}</button>)}
      </div></section>
      <section><h3>Fiyat (TL)</h3>
        <form className="price-filter" onSubmit={setPrice} key={`${params.get('minPrice')}-${params.get('maxPrice')}`}>
          <input name="minPrice" type="number" min="0" placeholder="En az" aria-label="En az fiyat" defaultValue={params.get('minPrice') ?? ''} />
          <input name="maxPrice" type="number" min="0" placeholder="En çok" aria-label="En çok fiyat" defaultValue={params.get('maxPrice') ?? ''} />
          <button className="btn is-quiet">Uygula</button>
        </form>
      </section>
      <label className="check"><input type="checkbox" checked={params.get('inStock') === 'true'} onChange={(e) => change((p) => e.target.checked ? p.set('inStock', 'true') : p.delete('inStock'))} />Tükenenleri gizle</label>
      {activeCount > 0 && <button className="link" onClick={clear}>Filtreleri temizle</button>}
    </div>
  )

  return (
    <div className="wrap catalog">
      <title>{`${title} | RICH`}</title>
      <nav className="crumbs" aria-label="Konum"><Link to="/">Ana sayfa</Link>{dep && (cat ? <Link to={`/kategori/${dep.slug}`}>{dep.name}</Link> : null)}<span>{title}</span></nav>
      <div className="catalog-head">
        <h1>{title}</h1>
        <p role="status">{data ? `${data.total} ürün` : ' '}</p>
        <button className="btn is-quiet only-small" onClick={() => setFiltersOpen(true)}>Filtrele{activeCount ? ` (${activeCount})` : ''}</button>
        <select aria-label="Sıralama" value={params.get('sort') ?? ''} onChange={(e) => change((p) => e.target.value ? p.set('sort', e.target.value) : p.delete('sort'))}>
          {Object.entries(sorts).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
        </select>
      </div>
      <div className="catalog-body">
        <aside className="not-small" aria-label="Filtreler">{filters}</aside>
        <Drawer open={filtersOpen} onClose={() => setFiltersOpen(false)} title="Filtrele">
          {filters}<button className="btn is-wide" onClick={() => setFiltersOpen(false)}>{data?.total} ürünü göster</button>
        </Drawer>
        <div aria-busy={isPlaceholderData} className="results">
          <Notice error={error} />
          {!data && !error && <Loading />}
          {data && (data.items.length ? <ProductGrid products={data.items} eager={4} /> : (
            <Empty title="Eşleşen ürün yok">{q ? 'Daha genel bir kelime deneyin; örneğin “kazak” ya da “siyah”.' : 'Filtrelerden birini kaldırmayı deneyin.'}</Empty>
          ))}
          {pages > 1 && <nav className="pages" aria-label="Sayfalar">
            {Array.from({ length: pages }, (_, i) => i + 1).map((n) => (
              <button key={n} aria-current={n === data!.page ? 'page' : undefined} onClick={() => { change((p) => n > 1 ? p.set('page', String(n)) : p.delete('page')); window.scrollTo(0, 0) }}>{n}</button>
            ))}
          </nav>}
        </div>
      </div>
    </div>
  )
}
