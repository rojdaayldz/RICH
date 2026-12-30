import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import type { FormEvent } from 'react'
import { Link, NavLink, Navigate, useLocation, useNavigate, useParams } from 'react-router'
import { ProductGrid } from '../components/ProductCard'
import { Empty, Field, Loading, Notice, formValues } from '../components/ui'
import { api } from '../lib/api'
import { date, money, statusLabel } from '../lib/format'
import { useFavorites, useMe } from '../lib/queries'
import type { Order, SavedAddress, User } from '../lib/types'
import { AddressInputs } from './Checkout'
import { OrderView } from './Orders'

export function useLogout() {
  const client = useQueryClient()
  const navigate = useNavigate()
  return async () => {
    await api('/auth/logout', 'POST')
    navigate('/')
    client.setQueryData(['me'], null)
    for (const key of ['orders', 'favorites', 'addresses', 'admin']) client.removeQueries({ queryKey: [key] })
  }
}

export function Account() {
  const { tab = 'siparisler' } = useParams()
  const { data: me, isPending } = useMe()
  const { pathname } = useLocation()
  const logout = useLogout()
  if (isPending) return <Loading />
  if (!me) return <Navigate to={`/giris?next=${pathname}`} replace />
  return (
    <div className="wrap section account">
      <title>Hesabım | RICH</title>
      <nav aria-label="Hesap">
        <p>{me.fullName}<small>{me.email}</small></p>
        <NavLink to="/hesabim" end>Siparişlerim</NavLink><NavLink to="/hesabim/favoriler">Favoriler</NavLink>
        <NavLink to="/hesabim/adresler">Adreslerim</NavLink><NavLink to="/hesabim/bilgiler">Bilgilerim</NavLink>
        {me.role === 'Admin' && <Link to="/yonetim">Yönetim paneli</Link>}
        <button className="link" onClick={logout}>Çıkış yap</button>
      </nav>
      <div>{tab === 'favoriler' ? <Favorites /> : tab === 'adresler' ? <Addresses /> : tab === 'bilgiler' ? <Profile me={me} /> : <MyOrders />}</div>
    </div>
  )
}

function MyOrders() {
  const client = useQueryClient()
  const { data } = useQuery({ queryKey: ['orders'], queryFn: () => api<Order[]>('/orders') })
  const cancel = useMutation({
    mutationFn: (n: string) => api(`/orders/${n}/cancel`, 'POST'),
    onSettled: () => client.invalidateQueries({ queryKey: ['orders'] }),
  })
  if (!data) return <Loading />
  if (!data.length) return <Empty title="Henüz siparişiniz yok" to="/urunler" action="Alışverişe başla" />
  return <>
    <h1>Siparişlerim</h1><Notice error={cancel.error} />
    {data.map((o, i) => (
      <details key={o.number} className="order-row" open={i === 0}>
        <summary><strong>{o.number}</strong><span>{date(o.createdAt)}</span><span>{statusLabel[o.status]}</span><strong>{money(o.total)}</strong></summary>
        <OrderView order={o} actions={o.nextStatuses.includes('Cancelled') && <button className="btn is-quiet" disabled={cancel.isPending} onClick={() => confirm('Sipariş iptal edilsin mi?') && cancel.mutate(o.number)}>Siparişi iptal et</button>} />
      </details>
    ))}
  </>
}

function Favorites() {
  const { data } = useFavorites()
  if (!data) return <Loading />
  return data.length ? <><h1>Favoriler</h1><ProductGrid products={data} /></> : <Empty title="Favoriniz yok" to="/urunler" action="Ürünlere göz at">Ürünlerdeki kalp simgesine basarak burada toplayabilirsiniz.</Empty>
}

function Addresses() {
  const client = useQueryClient()
  const refresh = () => client.invalidateQueries({ queryKey: ['addresses'] })
  const { data } = useQuery({ queryKey: ['addresses'], queryFn: () => api<SavedAddress[]>('/account/addresses') })
  const add = useMutation({ mutationFn: ({ title, ...address }: Record<string, string>) => api('/account/addresses', 'POST', { title, address }), onSuccess: refresh })
  const remove = useMutation({ mutationFn: (id: number) => api(`/account/addresses/${id}`, 'DELETE'), onSuccess: refresh })
  const submit = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault()
    const form = e.currentTarget
    add.mutate(formValues(form), { onSuccess: () => form.reset() })
  }
  if (!data) return <Loading />
  return <>
    <h1>Adreslerim</h1>
    <ul className="address-list">{data.map((a) => <li key={a.id}><strong>{a.title}</strong><p>{a.fullName}, {a.phone}<br />{a.line}, {a.district}/{a.city}</p><button className="link" onClick={() => remove.mutate(a.id)}>Sil</button></li>)}</ul>
    <form className="form is-narrow" onSubmit={submit}><h2>Adres ekle</h2><Field label="Başlık" name="title" placeholder="Ev, iş..." required maxLength={40} /><AddressInputs /><Notice error={add.error} /><button className="btn" disabled={add.isPending}>Adresi kaydet</button></form>
  </>
}

function Profile({ me }: { me: User }) {
  const client = useQueryClient()
  const profile = useMutation({
    mutationFn: (v: Record<string, string>) => api<User>('/account/profile', 'PUT', { fullName: v.fullName, phone: v.phone || null }),
    onSuccess: (u) => client.setQueryData(['me'], u),
  })
  const password = useMutation({ mutationFn: (v: Record<string, string>) => api('/account/password', 'PUT', v) })
  const logout = useLogout()
  const remove = useMutation({ mutationFn: (v: Record<string, string>) => api('/account/delete', 'POST', v), onSuccess: logout })
  const on = (m: { mutate: (v: Record<string, string>) => void }) => (e: FormEvent<HTMLFormElement>) => { e.preventDefault(); m.mutate(formValues(e.currentTarget)) }
  return <>
    <h1>Bilgilerim</h1>
    <form className="form is-narrow" onSubmit={on(profile)}><Field label="Ad soyad" name="fullName" required minLength={3} defaultValue={me.fullName} /><Field label="Telefon" name="phone" type="tel" pattern="0?5[0-9]{9}" title="05XXXXXXXXX" defaultValue={me.phone ?? ''} /><Notice error={profile.error}>{profile.isSuccess && 'Bilgileriniz kaydedildi.'}</Notice><button className="btn">Kaydet</button></form>
    <form className="form is-narrow" onSubmit={on(password)}><h2>Şifre değiştir</h2><Field label="Mevcut şifre" name="current" type="password" autoComplete="current-password" required /><Field label="Yeni şifre" name="next" type="password" autoComplete="new-password" required minLength={8} /><Notice error={password.error}>{password.isSuccess && 'Şifreniz değişti. Diğer cihazlardaki oturumlar kapatıldı.'}</Notice><button className="btn">Şifreyi değiştir</button></form>
    {me.role !== 'Admin' && <details className="danger"><summary>Hesabı sil</summary><form className="form is-narrow" onSubmit={on(remove)}><p>Hesabınız, adresleriniz, favorileriniz ve yorumlarınız kalıcı olarak silinir.</p><Field label="Şifreniz" name="password" type="password" autoComplete="current-password" required /><Notice error={remove.error} /><button className="btn is-danger">Hesabı kalıcı olarak sil</button></form></details>}
  </>
}
