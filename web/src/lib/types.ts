export type User = { id: number; fullName: string; email: string; phone: string | null; role: 'Customer' | 'Admin' }

export type Category = { slug: string; name: string; children: Category[] }

export type ProductCard = {
  id: number; slug: string; name: string; color: string; colorHex: string
  price: number; compareAtPrice: number | null; images: string[]; inStock: boolean; createdAt: string
}

export type Variant = { id: number; size: string; stock: number }
export type Review = { id: number; author: string; rating: number; comment: string; createdAt: string }
type Crumb = { slug: string; name: string }

export type ProductDetail = Omit<ProductCard, 'inStock' | 'createdAt'> & {
  description: string; material: string; department: Crumb; category: Crumb
  variants: Variant[]; rating: number | null; reviews: Review[]; related: ProductCard[]
}

export type ProductPage = {
  items: ProductCard[]; total: number; page: number; pageSize: number
  facets: { colors: { name: string; hex: string }[]; sizes: string[] }
}

export type QuoteLine = {
  variantId: number; productId: number; slug: string; name: string; color: string; size: string; image: string
  unitPrice: number; compareAtPrice: number | null; quantity: number; available: number; lineTotal: number
}

export type Quote = {
  lines: QuoteLine[]; missingVariantIds: number[]; subtotal: number; discount: number; shipping: number; total: number
  couponCode: string | null; couponError: string | null; freeShippingThreshold: number; hasStockProblem: boolean
}

export type AddressFields = { fullName: string; phone: string; city: string; district: string; line: string }
export type SavedAddress = AddressFields & { id: number; title: string }

export type OrderStatus = 'Received' | 'Preparing' | 'Shipped' | 'Delivered' | 'Cancelled'

export type Order = {
  number: string; status: OrderStatus; createdAt: string; email: string; fullName: string; phone: string
  city: string; district: string; addressLine: string; paymentMethod: 'Card' | 'CashOnDelivery'
  subtotal: number; discount: number; shipping: number; total: number; couponCode: string | null
  items: { productId: number; slug: string; name: string; color: string; size: string; image: string; unitPrice: number; quantity: number }[]
  events: { status: OrderStatus; at: string }[]; nextStatuses: OrderStatus[]
}
