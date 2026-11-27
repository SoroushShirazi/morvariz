import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { App } from './App';
import { prefetchDeliveryCapabilities } from './delivery/capabilities';
import './index.css';

const root = document.getElementById('root');
if (!root) throw new Error('Missing #root element');
// Ask once, at boot, whether this installation can deliver email. Pages gate
// invite/resend actions on the cached answer instead of offering a 503.
void prefetchDeliveryCapabilities();
createRoot(root).render(
  <StrictMode>
    <App />
  </StrictMode>,
);

// PWA: register the service worker in production builds only, and only in a
// secure context (https or loopback — a requirement, not a preference: workers
// are privileged). Dev stays worker-free so HMR is never masked by the cache.
if (import.meta.env.PROD && 'serviceWorker' in navigator && window.isSecureContext) {
  window.addEventListener('load', () => {
    void navigator.serviceWorker.register('/sw.js', { updateViaCache: 'none' }).catch(() => {
      // Registration failure must never break the app: the product works fully
      // online without the worker (asset resilience only, no offline data).
    });
  });
}
