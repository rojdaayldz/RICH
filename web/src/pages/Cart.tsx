import type { FormEvent } from 'react'
import { Link } from 'react-router'
import { Empty, Loading, Notice, Photo, formValues } from '../components/ui'
import { MAX_QUANTITY, cart, useCart } from '../lib/cart'
import { money } from '../lib/format'
import { useQuote } from '../lib/queries'
import type { Quote } from '../lib/types'

export const Totals = ({ quote }: { quote: Pick<Quote, 'subtotal' | 'discount' | 'shipping' | 'total' | 'couponCode'> }) => (
  <dl className="totals">
    <div><dt>Ara toplam</dt><dd>{money(quote.subtotal)}</dd></div>
    {quote.discount > 0 && <div className="is-sale"><dt>İndirim ({quote.couponCode})</dt><dd>-{money(quote.discount)}</dd></div>}
    <div><dt>Kargo</dt><dd>{quote.shipping ? money(quote.shipping) : 'Ücretsiz'}</dd></div>
    <div className="grand"><dt>Toplam <small>KDV dahil</small></dt><dd>{money(quote.total)}</dd></div>
  </dl>
)

export function CartPage() {
  const { lines, coupon } = useCart()
  const { data: quote, error } = useQuote()
  if (!lines.length) return <Empty title="Sepetiniz boş" to="/urunler" action="Ürünlere göz at">Beğendiğiniz ürünleri ekleyin, burada sizi beklesinler.</Empty>
  if (error) return <div className="wrap section"><Notice error={error} /></div>
  if (!quote) return <Loading />

  const remaining = quote.freeShippingThreshold - (quote.subtotal - quote.discount)
  const applyCoupon = (e: FormEvent<HTMLFormElement>) => { e.preventDefault(); cart.setCoupon((formValues(e.currentTarget).coupon ?? '').trim()) }

  return (
    <div className="wrap section">
      <title>Sepet | RICH</title>
      <h1>Sepet</h1>
      <div className="split">
        <div>
          {quote.missingVariantIds.length > 0 && (
            <div className="notice is-error" role="alert">Sepetinizdeki bir ürün artık satışta değil. <button className="link" onClick={() => quote.missingVariantIds.forEach((id) => cart.setQuantity(id, 0))}>Sepetten çıkar</button></div>
          )}
          <ul className="cart-lines">
            {quote.lines.map((l) => (
              <li key={l.variantId}>
                <Link to={`/urun/${l.slug}`} className="plate"><Photo src={l.image} alt="" sizes="120px" /></Link>
                <div>
                  <Link to={`/urun/${l.slug}`}><strong>{l.name}</strong></Link>
                  <p>{l.color}{l.size !== 'Standart' && `, ${l.size}`}</p>
                  {l.quantity > l.available && <p className="low" role="alert">{l.available ? `Stokta yalnızca ${l.available} adet var.` : 'Bu beden tükendi.'}</p>}
                  <div className="qty">
                    <button aria-label={`${l.name} adedini azalt`} onClick={() => cart.setQuantity(l.variantId, l.quantity - 1)}>−</button>
                    <span aria-live="polite">{l.quantity}</span>
                    <button aria-label={`${l.name} adedini artır`} disabled={l.quantity >= Math.min(l.available, MAX_QUANTITY)} onClick={() => cart.setQuantity(l.variantId, l.quantity + 1)}>+</button>
                    <button className="link" onClick={() => cart.setQuantity(l.variantId, 0)}>Kaldır</button>
                  </div>
                </div>
                <strong>{money(l.lineTotal)}</strong>
              </li>
            ))}
          </ul>
        </div>
        <aside className="summary">
          <h2>Özet</h2>
          {remaining > 0 && <p className="ship-meter">Ücretsiz kargo için {money(remaining)} daha ekleyin.<progress max={quote.freeShippingThreshold} value={quote.subtotal - quote.discount} aria-label="Ücretsiz kargo ilerlemesi" /></p>}
          <Totals quote={quote} />
          {quote.couponCode
            ? <p className="coupon-on"><b>{quote.couponCode}</b> uygulandı <button className="link" onClick={() => cart.setCoupon('')}>Kaldır</button></p>
            : <form className="coupon" onSubmit={applyCoupon}><input name="coupon" aria-label="İndirim kodu" placeholder="İndirim kodu" defaultValue={coupon} maxLength={40} /><button className="btn is-quiet">Uygula</button></form>}
          <Notice error={quote.couponError ? new Error(quote.couponError) : null} />
          {quote.hasStockProblem
            ? <button className="btn is-wide" disabled>Önce stok uyarısını giderin</button>
            : <Link className="btn is-wide" to="/odeme">Ödemeye geç</Link>}
        </aside>
      </div>
    </div>
  )
}
