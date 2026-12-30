import { useMutation, useQueryClient } from '@tanstack/react-query'
import type { FormEvent } from 'react'
import { Link, Navigate, useSearchParams } from 'react-router'
import { Field, Notice, formValues } from '../components/ui'
import { api } from '../lib/api'
import { useMe } from '../lib/queries'
import type { User } from '../lib/types'

export function AuthPage({ mode }: { mode: 'login' | 'register' }) {
  const [params] = useSearchParams()
  const next = params.get('next') ?? ''
  // Yalnızca site içi adres: "//baska-site.com" gibi yönlendirmeler kabul edilmez.
  const target = /^\/(?![/\\])/.test(next) ? next : '/hesabim'
  const { data: me } = useMe()
  const client = useQueryClient()
  const send = useMutation({
    mutationFn: (v: Record<string, string>) => api<User>(`/auth/${mode}`, 'POST', v),
    onSuccess: (user) => client.setQueryData(['me'], user),
  })
  if (me) return <Navigate to={target} replace />

  const register = mode === 'register'
  const submit = (e: FormEvent<HTMLFormElement>) => { e.preventDefault(); send.mutate(formValues(e.currentTarget)) }
  return (
    <div className="wrap section auth">
      <title>{`${register ? 'Hesap aç' : 'Giriş yap'} | RICH`}</title>
      <form className="form" onSubmit={submit}>
        <h1>{register ? 'Hesap aç' : 'Giriş yap'}</h1>
        {register && <Field label="Ad soyad" name="fullName" autoComplete="name" required minLength={3} maxLength={100} />}
        <Field label="E-posta" name="email" type="email" autoComplete="email" required />
        <Field label="Şifre" name="password" type="password" autoComplete={register ? 'new-password' : 'current-password'} required minLength={register ? 8 : undefined} hint={register ? 'En az 8 karakter.' : undefined} />
        <Notice error={send.error} />
        <button className="btn is-wide" disabled={send.isPending}>{register ? 'Hesap aç' : 'Giriş yap'}</button>
        <p>{register ? 'Hesabınız var mı?' : 'Hesabınız yok mu?'} <Link to={`/${register ? 'giris' : 'kayit'}${next ? `?next=${encodeURIComponent(next)}` : ''}`}>{register ? 'Giriş yapın' : 'Hesap açın'}</Link></p>
      </form>
    </div>
  )
}
