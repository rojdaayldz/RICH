import type { OrderStatus } from './types'

export const money = (n: number) =>
  `${n.toLocaleString('tr-TR', { minimumFractionDigits: Number.isInteger(n) ? 0 : 2, maximumFractionDigits: 2 })} TL`

export const date = (iso: string) =>
  new Date(iso).toLocaleDateString('tr-TR', { day: 'numeric', month: 'long', year: 'numeric' })

export const dateTime = (iso: string) =>
  new Date(iso).toLocaleString('tr-TR', { day: 'numeric', month: 'long', hour: '2-digit', minute: '2-digit' })

export const discountRate = (price: number, old: number) => Math.round((1 - price / old) * 100)

export const statusLabel: Record<OrderStatus, string> = {
  Received: 'Sipariş alındı', Preparing: 'Hazırlanıyor', Shipped: 'Kargoda', Delivered: 'Teslim edildi', Cancelled: 'İptal edildi',
}

/** Unsplash adreslerinde boyutlandırmayı sunucuya yaptırır; başka adreslere dokunmaz. */
export const imageUrl = (url: string, width: number, ratio = 4 / 3) =>
  url.startsWith('https://images.unsplash.com/')
    ? `${url}?auto=format&fit=crop&q=75&w=${width}&h=${Math.round(width * ratio)}`
    : url
