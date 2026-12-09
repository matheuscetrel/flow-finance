import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import './index.css'
import App from './App.tsx'

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <App />
  </StrictMode>,
)

if (import.meta.env.PROD && 'serviceWorker' in navigator) {
  window.addEventListener('load', () => {
    void navigator.serviceWorker.register('/sw.js')
      .then(() => navigator.serviceWorker.ready)
      .then((registration) => {
        const urls = Array.from(document.querySelectorAll<HTMLScriptElement | HTMLLinkElement>(
          'script[src], link[rel="stylesheet"][href]',
        )).map((element) => element instanceof HTMLScriptElement ? element.src : element.href)
        registration.active?.postMessage({ type: 'PRECACHE_SHELL_ASSETS', urls })
      })
      .catch((error: unknown) => console.error('Não foi possível preparar o PWA para uso offline.', error))
  })
}
