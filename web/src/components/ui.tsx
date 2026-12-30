import { useEffect, useId, useRef, useState, type InputHTMLAttributes, type ReactNode, type SelectHTMLAttributes } from 'react'
import { Link } from 'react-router'
import { imageUrl, money, discountRate } from '../lib/format'

const paths = {
  search: 'M10.5 17a6.5 6.5 0 1 0 0-13 6.5 6.5 0 0 0 0 13zM15.5 15.5 21 21',
  user: 'M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8zM4 21c0-4 3.5-6.5 8-6.5s8 2.5 8 6.5',
  heart: 'M12 20.5S3.5 15.5 3.5 9.300C3.5 6.5 5.600 4.5 8 4.5c1.700 0 3.200.9 4 2.400.8-1.5 2.300-2.400 4-2.400 2.400 0 4.5 2 4.5 4.800 0 6.200-8.5 11.200-8.5 11.200z',
  bag: 'M5 8h14l1 13H4zM8.5 8V6.5a3.5 3.5 0 0 1 7 0V8',
  menu: 'M3 7h18M3 12h18M3 17h18',
  close: 'M5 5l14 14M19 5 5 19',
}

export const Icon = ({ name }: { name: keyof typeof paths }) => (
  <svg className="icon" viewBox="0 0 24 24" aria-hidden="true"><path d={paths[name]} /></svg>
)

export const Logo = () => <Link to="/" className="logo" aria-label="RICH ana sayfa">RICH</Link>

export function Photo({ src, alt, sizes, eager, ratio }: { src: string | undefined; alt: string; sizes: string; eager?: boolean; ratio?: number }) {
  const [failed, setFailed] = useState(false)
  useEffect(() => setFailed(false), [src])
  if (!src || failed) return <span className="photo-missing" role="img" aria-label={alt}>RICH</span>
  return (
    <img src={imageUrl(src, 600, ratio)} srcSet={[300, 600, 900, 1400].map((w) => `${imageUrl(src, w, ratio)} ${w}w`).join(', ')}
      sizes={sizes} alt={alt} loading={eager ? 'eager' : 'lazy'} fetchPriority={eager ? 'high' : 'auto'} onError={() => setFailed(true)} />
  )
}

export const Price = ({ price, old }: { price: number; old: number | null }) => (
  <span className="price">
    {old && <><s><span className="sr">Eski fiyat </span>{money(old)}</s><em>%{discountRate(price, old)}</em></>}
    <strong className={old ? 'is-sale' : ''}>{money(price)}</strong>
  </span>
)

export function Field({ label, hint, ...props }: { label: string; hint?: string } & InputHTMLAttributes<HTMLInputElement>) {
  const id = useId()
  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      <input id={id} aria-describedby={hint ? `${id}-h` : undefined} {...props} />
      {hint && <small id={`${id}-h`}>{hint}</small>}
    </div>
  )
}

export function Select({ label, children, ...props }: { label: string } & SelectHTMLAttributes<HTMLSelectElement>) {
  const id = useId()
  return <div className="field"><label htmlFor={id}>{label}</label><select id={id} {...props}>{children}</select></div>
}

export const Notice = ({ error, children }: { error?: Error | null; children?: ReactNode }) => {
  const content = error?.message ?? children
  return content ? <p className={error ? 'notice is-error' : 'notice'} role={error ? 'alert' : 'status'}>{content}</p> : null
}

export const Empty = ({ title, children, to, action }: { title: string; children?: ReactNode; to?: string; action?: string }) => (
  <div className="empty"><h2>{title}</h2>{children && <p>{children}</p>}{to && <Link className="btn" to={to}>{action}</Link>}</div>
)

export const Loading = () => <div className="loading" role="status"><span className="sr">Yükleniyor</span></div>

export function Drawer({ open, onClose, title, side = 'right', children }: { open: boolean; onClose: () => void; title: string; side?: 'left' | 'right'; children: ReactNode }) {
  const ref = useRef<HTMLDialogElement>(null)
  useEffect(() => {
    if (open) ref.current?.showModal()
    else ref.current?.close()
  }, [open])
  return (
    <dialog ref={ref} className={`drawer is-${side}`} aria-label={title} onClose={onClose}
      onClick={(e) => { if (e.target === e.currentTarget) onClose() }}>
      {open && <div className="drawer-body">
        <header><h2>{title}</h2><button className="icon-btn" onClick={onClose} aria-label="Kapat"><Icon name="close" /></button></header>
        {children}
      </div>}
    </dialog>
  )
}

export const formValues = (form: HTMLFormElement) => Object.fromEntries(new FormData(form)) as Record<string, string>
