import { describe, expect, it } from 'vitest'
import { formatCardNumber, formatExpiry, tokenize } from './card'
import { addLine, parseCart, setQuantity } from './cart'
import { discountRate, imageUrl, money } from './format'

describe('sepet', () => {
  it('aynı bedeni ikinci satır açmadan artırır ve stoğu aşmaz', () => {
    const once = addLine([], 7, 2)
    expect(once).toEqual([{ variantId: 7, quantity: 1 }])
    expect(addLine(addLine(once, 7, 2), 7, 2)).toEqual([{ variantId: 7, quantity: 2 }])
  })
  it('adet sıfıra inince satırı siler, 10 ile sınırlar', () => {
    expect(setQuantity([{ variantId: 1, quantity: 1 }], 1, 0)).toEqual([])
    expect(setQuantity([{ variantId: 1, quantity: 1 }], 1, 99)).toEqual([{ variantId: 1, quantity: 10 }])
  })
  it('bozuk kayıtta boş sepetle açılır', () => {
    expect(parseCart('{bozuk')).toEqual({ lines: [], coupon: '' })
    expect(parseCart('{"lines":[{"variantId":1,"quantity":-3},{"variantId":2,"quantity":1}]}').lines).toEqual([{ variantId: 2, quantity: 1 }])
  })
})

describe('kart', () => {
  const now = new Date(2026, 11, 30)
  it('girişi biçimlendirir', () => {
    expect(formatCardNumber('4242424242424242999')).toBe('4242 4242 4242 4242')
    expect(formatExpiry('1228')).toBe('12/28')
  })
  it('yalnızca test kartını belirtece çevirir', () => {
    expect(tokenize({ number: '4242 4242 4242 4242', expiry: '12/26', cvc: '123' }, now)).toEqual({ token: 'tok_test_success' })
    expect(tokenize({ number: '5555 5555 5555 4444', expiry: '12/28', cvc: '123' }, now)).toHaveProperty('error')
  })
  it('geçmiş tarihi reddeder', () => {
    expect(tokenize({ number: '4242 4242 4242 4242', expiry: '11/26', cvc: '123' }, now)).toHaveProperty('error')
    expect(tokenize({ number: '4242 4242 4242 4242', expiry: '13/28', cvc: '123' }, now)).toHaveProperty('error')
  })
})

it('biçimler', () => {
  expect(money(1290)).toBe('1.290 TL')
  expect(money(1079.9)).toBe('1.079,90 TL')
  expect(discountRate(750, 1000)).toBe(25)
  expect(imageUrl('https://example.com/a.jpg', 400)).toBe('https://example.com/a.jpg')
  expect(imageUrl('https://images.unsplash.com/photo-1', 300)).toContain('w=300&h=400')
})
