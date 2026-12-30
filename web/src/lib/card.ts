/** Gerçek ödeme kuruluşlarının istemci kitaplıkları gibi: kart numarası tarayıcıdan çıkmaz, sunucuya belirteç gider. */
const TEST_CARDS: Record<string, string> = {
  '4242424242424242': 'tok_test_success',
  '4000000000009995': 'tok_test_insufficient',
  '4000000000000002': 'tok_test_declined',
}

export type CardInput = { number: string; expiry: string; cvc: string }

export const formatCardNumber = (v: string) => v.replace(/\D/g, '').slice(0, 16).replace(/(\d{4})(?=\d)/g, '$1 ')
export const formatExpiry = (v: string) => v.replace(/\D/g, '').slice(0, 4).replace(/^(\d{2})(\d)/, '$1/$2')

export function tokenize(card: CardInput, now = new Date()): { token: string } | { error: string } {
  const token = TEST_CARDS[card.number.replace(/\D/g, '')]
  if (!token) return { error: 'Bu mağaza demo amaçlıdır; gerçek kart kabul etmez. Test kartını kullanın: 4242 4242 4242 4242' }
  const [month = 0, year = 0] = card.expiry.split('/').map(Number)
  if (month < 1 || month > 12 || new Date(2000 + year, month, 1) <= now) return { error: 'Son kullanma tarihi geçersiz.' }
  if (!/^\d{3}$/.test(card.cvc)) return { error: 'CVC 3 haneli olmalı.' }
  return { token }
}
