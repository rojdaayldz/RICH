export class ApiError extends Error {
  constructor(readonly status: number, message: string, readonly code?: string) { super(message) }
}

let refreshing: Promise<unknown> | null = null

/** Aynı anda 401 alan istekler tek bir yenilemeyi paylaşır. */
function refreshSession() {
  refreshing ??= fetch('/api/auth/refresh', { method: 'POST' }).finally(() => { refreshing = null })
  return refreshing
}

async function toError(res: Response) {
  const body = await res.json().catch(() => null)
  const fieldError = body?.errors && (Object.values(body.errors) as string[][])[0]?.[0]
  return new ApiError(res.status, fieldError || body?.detail || 'Bir şeyler ters gitti. Lütfen tekrar deneyin.', body?.code)
}

export async function api<T = void>(path: string, method = 'GET', body?: unknown): Promise<T> {
  const send = () => fetch(`/api${path}`, {
    method,
    headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  }).catch(() => { throw new ApiError(0, 'Sunucuya ulaşılamadı. Bağlantınızı kontrol edin.') })

  let res = await send()
  // Erişim belirteci 15 dakikalıktır; süresi dolduysa sessizce yenilenip istek tekrarlanır.
  if (res.status === 401 && !path.startsWith('/auth/login')) {
    await refreshSession()
    res = await send()
  }
  if (!res.ok) throw await toError(res)
  return res.status === 204 ? (null as T) : res.json()
}
