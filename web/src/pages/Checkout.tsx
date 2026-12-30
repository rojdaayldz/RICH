import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useMemo, useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import { Empty, Field, Loading, Notice, Photo, Select, formValues } from '../components/ui'
import { ApiError, api } from '../lib/api'
import { formatCardNumber, formatExpiry, tokenize } from '../lib/card'
import { cart, useCart } from '../lib/cart'
import { cities } from '../lib/cities'
import { money } from '../lib/format'
import { useMe, useQuote } from '../lib/queries'
import type { AddressFields, Order, SavedAddress } from '../lib/types'
import { Totals } from './Cart'

export const AddressInputs = ({ value }: { value?: Partial<AddressFields> }) => (
  <>
    <Field label="Ad soyad" name="fullName" autoComplete="name" required maxLength={100} defaultValue={value?.fullName} />
    <Field label="Telefon" name="phone" type="tel" autoComplete="tel-national" required pattern="0?5[0-9]{9}" title="05XXXXXXXXX" placeholder="05XXXXXXXXX" defaultValue={value?.phone ?? ''} />
    <div className="row">
      <Select label="İl" name="city" required autoComplete="address-level1" defaultValue={value?.city ?? ''}><option value="" disabled>Seçin</option>{cities.map((c) => <option key={c}>{c}</option>)}</Select>
      <Field label="İlçe" name="district" autoComplete="address-level2" required maxLength={50} defaultValue={value?.district} />
    </div>
    <Field label="Açık adres" name="line" autoComplete="street-address" required minLength={10} maxLength={300} placeholder="Mahalle, sokak, bina ve daire no" defaultValue={value?.line} />
  </>
)

export function Checkout() {
  const current = useCart()
  const { data: quote } = useQuote()
  const { data: me, isPending } = useMe()
  const addresses = useQuery({ queryKey: ['addresses'], queryFn: () => api<SavedAddress[]>('/account/addresses'), enabled: !!me })
  const client = useQueryClient()
  const navigate = useNavigate()
  const [method, setMethod] = useState<Order['paymentMethod']>('Card')
  const [picked, setPicked] = useState<number>()
  const [card, setCard] = useState({ number: '', expiry: '', cvc: '' })
  // Aynı sepet için hep aynı anahtar gider: yanıt kaybolup tekrar basılırsa ikinci sipariş oluşmaz.
  const idempotencyKey = useMemo(() => crypto.randomUUID(), [current, quote?.total])

  const place = useMutation({
    mutationFn: async (v: Record<string, string>) => {
      const saved = addresses.data?.find((a) => a.id === picked)
      const address: AddressFields = saved ?? { fullName: v.fullName!, phone: v.phone!, city: v.city!, district: v.district!, line: v.line! }
      let paymentToken: string | null = null
      if (method === 'Card') {
        const result = tokenize(card)
        if ('error' in result) throw new Error(result.error)
        paymentToken = result.token
      }
      const order = await api<Order>('/orders', 'POST', {
        lines: current.lines, couponCode: current.coupon || null, email: me?.email ?? v.email, address,
        paymentMethod: method, paymentToken, expectedTotal: quote!.total, idempotencyKey,
      })
      // Adres kaydı ikincildir; başarısız olursa sipariş etkilenmez.
      if (v.save) await api('/account/addresses', 'POST', { title: v.title || 'Adresim', address }).catch(() => {})
      return order
    },
    onSuccess: (order) => {
      for (const key of ['orders', 'addresses', 'product', 'products']) client.invalidateQueries({ queryKey: [key] })
      navigate('/siparis-alindi', { state: order, replace: true })
      cart.clear()
    },
    onError: (e) => { if (e instanceof ApiError && e.status === 409) client.invalidateQueries({ queryKey: ['quote'] }) },
  })

  if (!current.lines.length && !place.isSuccess) return <Empty title="Sepetiniz boş" to="/urunler" action="Ürünlere göz at" />
  if (!quote || isPending || (me && addresses.isPending)) return <Loading />

  const submit = (e: FormEvent<HTMLFormElement>) => { e.preventDefault(); place.mutate(formValues(e.currentTarget)) }

  return (
    <form className="wrap section" onSubmit={submit}>
      <title>Ödeme | RICH</title>
      <h1>Ödeme</h1>
      <div className="split">
        <div className="form checkout-form">
          <fieldset>
            <legend>Teslimat</legend>
            {!me && <>
              <p>Üye olmadan devam edebilirsiniz. Hesabınız varsa <Link to="/giris?next=/odeme">giriş yapın</Link>.</p>
              <Field label="E-posta" name="email" type="email" autoComplete="email" required hint="Siparişinizi bu adresle takip edersiniz." />
            </>}
            {!!addresses.data?.length && <div className="choices">
              {addresses.data.map((a) => <label key={a.id}><input type="radio" name="addressId" checked={picked === a.id} onChange={() => setPicked(a.id)} /><span><strong>{a.title}</strong>{a.fullName}, {a.line}, {a.district}/{a.city}</span></label>)}
              <label><input type="radio" name="addressId" checked={!picked} onChange={() => setPicked(undefined)} /><span><strong>Yeni adres</strong></span></label>
            </div>}
            {!picked && <>
              <AddressInputs value={{ fullName: me?.fullName, phone: me?.phone ?? undefined }} />
              {me && <div className="row"><label className="check"><input type="checkbox" name="save" />Bu adresi kaydet</label><Field label="Adres başlığı" name="title" placeholder="Ev, iş..." maxLength={40} /></div>}
            </>}
          </fieldset>
          <fieldset>
            <legend>Ödeme yöntemi</legend>
            <div className="choices">
              <label><input type="radio" name="method" checked={method === 'Card'} onChange={() => setMethod('Card')} /><span><strong>Banka ya da kredi kartı</strong></span></label>
              <label><input type="radio" name="method" checked={method === 'CashOnDelivery'} onChange={() => setMethod('CashOnDelivery')} /><span><strong>Kapıda ödeme</strong></span></label>
            </div>
            {method === 'Card' && <>
              <p className="notice">Demo mağaza: gerçek kart bilgisi girmeyin. Test kartı <button type="button" className="link" onClick={() => setCard({ number: '4242 4242 4242 4242', expiry: '12/30', cvc: '123' })}>4242 4242 4242 4242</button></p>
              <Field label="Kart numarası" inputMode="numeric" autoComplete="off" required value={card.number} onChange={(e) => setCard({ ...card, number: formatCardNumber(e.target.value) })} />
              <div className="row">
                <Field label="Son kullanma" inputMode="numeric" autoComplete="off" placeholder="AA/YY" required value={card.expiry} onChange={(e) => setCard({ ...card, expiry: formatExpiry(e.target.value) })} />
                <Field label="CVC" inputMode="numeric" autoComplete="off" required maxLength={3} value={card.cvc} onChange={(e) => setCard({ ...card, cvc: e.target.value.replace(/\D/g, '') })} />
              </div>
            </>}
          </fieldset>
        </div>
        <aside className="summary">
          <h2>Siparişiniz</h2>
          <ul className="mini-lines">{quote.lines.map((l) => (
            <li key={l.variantId}><div className="plate"><Photo src={l.image} alt="" sizes="60px" /></div><span>{l.name}<small>{l.size !== 'Standart' && `${l.size}, `}{l.quantity} adet</small></span><span>{money(l.lineTotal)}</span></li>
          ))}</ul>
          <Totals quote={quote} />
          <label className="check"><input type="checkbox" required /><span><Link to="/bilgi/satis-sozlesmesi" target="_blank">Mesafeli satış koşullarını</Link> okudum, kabul ediyorum.</span></label>
          <Notice error={place.error} />
          {quote.hasStockProblem && <Notice error={new Error('Stok değişti. Sepetinizi güncelleyin.')} />}
          <button className="btn is-wide" disabled={place.isPending || quote.hasStockProblem}>{place.isPending ? 'Sipariş oluşturuluyor' : method === 'Card' ? `${money(quote.total)} öde` : 'Siparişi onayla'}</button>
          <Link to="/sepet">Sepete dön</Link>
        </aside>
      </div>
    </form>
  )
}
