import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import App from './App';
import { GoogleOAuthProvider } from '@react-oauth/google';
import { IS_DESKTOP_BUILD, installDesktopExternalLinkHandler } from './platform/desktopLinks';
import { useNoticeStore } from './state/noticeStore';
import { useThemeStore } from './state/useThemeStore';
import './styles.css';

useThemeStore.getState().initTheme();

const googleClientId = import.meta.env.VITE_GOOGLE_CLIENT_ID || '';

async function retireLegacyRootFlutterWorker() {
  if (!('serviceWorker' in navigator)) return;

  const rootScope = new URL('/', window.location.origin).href;
  const registrations = await navigator.serviceWorker.getRegistrations();
  await Promise.all(registrations
    .filter(registration => registration.scope === rootScope
      && registration.active
      && new URL(registration.active.scriptURL).pathname === '/flutter_service_worker.js')
    .map(registration => registration.unregister()));

  if ('caches' in window) {
    const cacheNames = await caches.keys();
    await Promise.all(cacheNames
      .filter(cacheName => cacheName.toLowerCase().includes('flutter'))
      .map(cacheName => caches.delete(cacheName)));
  }
}

void retireLegacyRootFlutterWorker();

if (IS_DESKTOP_BUILD) {
  installDesktopExternalLinkHandler(() => {
    useNoticeStore.getState().addNotice({
      type: 'warning',
      title: 'LINK UNAVAILABLE',
      message: 'This approved external link could not be opened in your browser.',
    });
  });
}

const appContent = IS_DESKTOP_BUILD
  ? <App />
  : <GoogleOAuthProvider clientId={googleClientId}><App /></GoogleOAuthProvider>;

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    {appContent}
  </StrictMode>,
);
