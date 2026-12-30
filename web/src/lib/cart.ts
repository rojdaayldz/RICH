import { useSyncExternalStore } from 'react'

export type CartLine = { variantId: number; quantity: number }
export type Cart = { lines: CartLine[]; coupon: string }

export const MAX_QUANTITY = 10
const KEY = 'rich-cart-v2'
const EMPTY: Cart = { lines: [], coupon: '' }

export function addLine(lines: CartLine[], variantId: number, limit: number): CartLine[] {
  const max = Math.min(limit, MAX_QUANTITY)
  return lines.some((l) => l.variantId === variantId)
    ? lines.map((l) => (l.variantId === variantId ? { ...l, quantity: Math.min(l.quantity + 1, max) } : l))
    : [...lines, { variantId, quantity: 1 }]
}

export function setQuantity(lines: CartLine[], variantId: number, quantity: number): CartLine[] {
  return quantity < 1
    ? lines.filter((l) => l.variantId !== variantId)
    : lines.map((l) => (l.variantId === variantId ? { ...l, quantity: Math.min(quantity, MAX_QUANTITY) } : l))
}

export function parseCart(raw: string | null): Cart {
  try {
    const data = JSON.parse(raw ?? '')
    const lines = data.lines.filter((l: CartLine) =>
      Number.isInteger(l.variantId) && Number.isInteger(l.quantity) && l.quantity > 0 && l.quantity <= MAX_QUANTITY)
    return { lines, coupon: typeof data.coupon === 'string' ? data.coupon : '' }
  } catch {
    return EMPTY
  }
}

// Sepet yalnızca beden kimliği ve adet tutar. Ad, fiyat ve stok her zaman sunucudan gelir.
const listeners = new Set<() => void>()
let current: Cart = typeof localStorage === 'undefined' ? EMPTY : parseCart(localStorage.getItem(KEY))

function update(next: Cart) {
  current = next
  localStorage.setItem(KEY, JSON.stringify(next))
  listeners.forEach((l) => l())
}

function subscribe(listener: () => void) {
  const onStorage = (e: StorageEvent) => {
    if (e.key !== KEY) return
    current = parseCart(e.newValue)
    listener()
  }
  listeners.add(listener)
  window.addEventListener('storage', onStorage)
  return () => { listeners.delete(listener); window.removeEventListener('storage', onStorage) }
}

export const cart = {
  add: (variantId: number, stock: number) => update({ ...current, lines: addLine(current.lines, variantId, stock) }),
  setQuantity: (variantId: number, quantity: number) => update({ ...current, lines: setQuantity(current.lines, variantId, quantity) }),
  setCoupon: (coupon: string) => update({ ...current, coupon }),
  clear: () => update(EMPTY),
}

export const useCart = () => useSyncExternalStore(subscribe, () => current)
export const countItems = (c: Cart) => c.lines.reduce((sum, l) => sum + l.quantity, 0)
