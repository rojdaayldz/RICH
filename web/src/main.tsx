import '@fontsource-variable/archivo/wdth.css'
import '@fontsource-variable/bodoni-moda/wght.css'
import './styles.css'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { StrictMode, Suspense, lazy } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter, Route, Routes } from 'react-router'
import { Layout } from './components/Layout'
import { Empty, Loading } from './components/ui'
import { ApiError } from './lib/api'
import { Account } from './pages/Account'
import { AuthPage } from './pages/Auth'
import { CartPage } from './pages/Cart'
import { Catalog } from './pages/Catalog'
import { Checkout } from './pages/Checkout'
import { Home } from './pages/Home'
import { Info } from './pages/Info'
import { OrderPlaced, TrackOrder } from './pages/Orders'
import { ProductPage } from './pages/Product'

const Admin = lazy(() => import('./pages/admin/Admin'))

const client = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 30_000,
      // 4xx tekrar denemekle düzelmez; yalnızca ağ ve sunucu hataları yeniden denenir.
      retry: (count, e) => count < 2 && !(e instanceof ApiError && e.status >= 400 && e.status < 500),
    },
  },
})

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <QueryClientProvider client={client}>
      <BrowserRouter>
        <Suspense fallback={<Loading />}>
          <Routes>
            <Route path="/yonetim/*" element={<Admin />} />
            <Route element={<Layout />}>
              <Route index element={<Home />} />
              <Route path="/urunler" element={<Catalog />} />
              <Route path="/kategori/:department/:category?" element={<Catalog />} />
              <Route path="/urun/:slug" element={<ProductPage />} />
              <Route path="/sepet" element={<CartPage />} />
              <Route path="/odeme" element={<Checkout />} />
              <Route path="/siparis-alindi" element={<OrderPlaced />} />
              <Route path="/siparis-takip" element={<TrackOrder />} />
              <Route path="/giris" element={<AuthPage key="giris" mode="login" />} />
              <Route path="/kayit" element={<AuthPage key="kayit" mode="register" />} />
              <Route path="/hesabim/:tab?" element={<Account />} />
              <Route path="/bilgi/:slug" element={<Info />} />
              <Route path="*" element={<Empty title="Sayfa bulunamadı" to="/" action="Ana sayfaya dön">Aradığınız sayfa taşınmış ya da kaldırılmış olabilir.</Empty>} />
            </Route>
          </Routes>
        </Suspense>
      </BrowserRouter>
    </QueryClientProvider>
  </StrictMode>,
)
