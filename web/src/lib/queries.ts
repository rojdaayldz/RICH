import { useMutation, useQuery, useQueryClient, keepPreviousData } from '@tanstack/react-query'
import { api } from './api'
import { useCart } from './cart'
import type { Category, ProductCard, Quote, User } from './types'

export const useMe = () => useQuery({ queryKey: ['me'], queryFn: () => api<User | null>('/auth/me'), staleTime: 5 * 60_000 })

export const useCategories = () =>
  useQuery({ queryKey: ['categories'], queryFn: () => api<Category[]>('/categories'), staleTime: Infinity })

export function useQuote() {
  const { lines, coupon } = useCart()
  return useQuery({
    queryKey: ['quote', lines, coupon],
    queryFn: () => api<Quote>('/cart/quote', 'POST', { lines, couponCode: coupon || null }),
    placeholderData: keepPreviousData,
    staleTime: 0,
  })
}

export function useFavorites() {
  const { data: me } = useMe()
  return useQuery({ queryKey: ['favorites'], queryFn: () => api<ProductCard[]>('/account/favorites'), enabled: !!me })
}

export function useToggleFavorite() {
  const client = useQueryClient()
  return useMutation({
    mutationFn: ({ id, on }: { id: number; on: boolean }) => api(`/account/favorites/${id}`, on ? 'PUT' : 'DELETE'),
    onSettled: () => client.invalidateQueries({ queryKey: ['favorites'] }),
  })
}
