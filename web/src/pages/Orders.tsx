import { useMutation } from '@tanstack/react-query'
import type { FormEvent, ReactNode } from 'react'
import { Link, Navigate, useLocation } from 'react-router'
import { Field, Notice, Photo, formValues } from '../components/ui'
import { api } from '../lib/api'
import { dateTime, money, statusLabel } from '../lib/format'
import type { Order, OrderStatus } from '../lib/types'
import { Totals } from './Cart'

const flow: OrderStatus[] = ['Received', 'Preparing', 'Shipped', 'Delivered']

export function OrderView({ order, actions }: { order: Order; actions?: ReactNode }) {
  const steps = order.status === 'Cancelled' ? order.events.map((e) => e.status) : flow
  return (
    <div className="order">
      <ol className="timeline">
        {steps.map((s) => {
          const event = order.events.find((e) => e.status === s)
          return <li key={s} className={event ? 'is-done' : ''}><strong>{statusLabel[s]}</strong>{event && <small>{dateTime(event.at)}</small>}</li>
        })}
      </ol>
      <div className="split">
        <ul className="mini-lines">{order.items.map((i) => (
          <li key={i.slug + i.size}><Link to={`/urun/${i.slug}`} className="plate"><Photo src={i.image} alt="" sizes="60px" /></Link><span><Link to={`/urun/${i.slug}`}>{i.name}</Link><small>{i.color}, {i.size !== 'Standart' && `${i.size}, `}{i.quantity} adet</small></span><span>{money(i.unitPrice * i.quantity)}</span></li>
        ))}</ul>
        <div>
          <Totals quote={order} />
          <p><strong>Teslimat adresi</strong><br />{order.fullName}, {order.phone}<br />{order.addressLine}, {order.district}/{order.city}</p>
          <p><strong>Ödeme</strong><br />{order.paymentMethod === 'Card' ? 'Kart (test)' : 'Kapıda ödeme'}</p>
          {actions}
        </div>
      </div>
    </div>
  )
}

export function OrderPlaced() {
  const order = useLocation().state as Order | null
  if (!order) return <Navigate to="/siparis-takip" replace />
  return (
    <div className="wrap section">
      <title>Siparişiniz alındı | RICH</title>
      <h1>Siparişiniz alındı</h1>
      <p className="lead">Sipariş numaranız <strong>{order.number}</strong>. Bu numara ve {order.email} adresiyle <Link to="/siparis-takip">siparişinizi takip edebilirsiniz</Link>.</p>
      <OrderView order={order} />
    </div>
  )
}

export function TrackOrder() {
  const track = useMutation({ mutationFn: (v: Record<string, string>) => api<Order>('/orders/track', 'POST', v) })
  const submit = (e: FormEvent<HTMLFormElement>) => { e.preventDefault(); track.mutate(formValues(e.currentTarget)) }
  return (
    <div className="wrap section">
      <title>Sipariş takibi | RICH</title>
      <h1>Sipariş takibi</h1>
      <form className="form is-narrow" onSubmit={submit}>
        <Field label="Sipariş numarası" name="number" placeholder="RC261230-ABC234" required />
        <Field label="Siparişteki e-posta" name="email" type="email" autoComplete="email" required />
        <Notice error={track.error} />
        <button className="btn" disabled={track.isPending}>Siparişi bul</button>
      </form>
      {track.data && <OrderView order={track.data} />}
    </div>
  )
}
