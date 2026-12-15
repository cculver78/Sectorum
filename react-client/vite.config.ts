import { defineConfig, loadEnv, type Plugin } from 'vite';
import react from '@vitejs/plugin-react';

function desktopHtmlPlugin(): Plugin {
  return {
    name: 'sectorum-desktop-html',
    transformIndexHtml(html) {
      return html.replace(/<!-- sectorum-analytics:start -->[\s\S]*?<!-- sectorum-analytics:end -->\s*/, '');
    },
  };
}

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), '');
  const target = process.env.VITE_API_TARGET || env.VITE_API_TARGET || 'https://localhost:44379';
  const desktopBuild = mode.startsWith('desktop');
  const steamBuild = mode === 'desktop-steam' || process.env.VITE_STEAM_BUILD === 'true' || env.VITE_STEAM_BUILD === 'true';
  const apiBaseUrl = process.env.VITE_API_BASE_URL || env.VITE_API_BASE_URL
    || (mode === 'desktop-production' || mode === 'desktop-steam' ? 'https://game.sectorum.net/api/' : '');
  console.log('VITE PROXY TARGET IS:', target);
  return {
    base: '/',
    define: {
      'import.meta.env.VITE_SECTORUM_DESKTOP': JSON.stringify(String(desktopBuild)),
      'import.meta.env.VITE_STEAM_BUILD': JSON.stringify(String(steamBuild)),
      'import.meta.env.VITE_API_BASE_URL': JSON.stringify(apiBaseUrl),
    },
    plugins: [react(), ...(mode.startsWith('desktop') ? [desktopHtmlPlugin()] : [])],
    build: {
      outDir: mode.startsWith('desktop') ? 'dist-desktop' : 'dist',
    },
    server: {
      port: 5173,
      watch: {
        ignored: ['**/node_modules/**', '**/.git/**', '**/src-tauri/target/**'],
      },
      proxy: {
        '/api': {
          target: target,
          secure: false,
          changeOrigin: true,
          rewrite: (path) => {
            // Local backend is hosted at root, live backend is hosted at /api.
            // If target contains localhost, strip /api from the path.
            if (target.includes('localhost')) {
              return path.replace(/^\/api/, '');
            }
            return path; // Keep /api prefix for live servers
          },
          configure: (proxy, _options) => {
            proxy.on('error', (err, _req, _res) => {
              console.log('proxy error', err);
            });
          }
        },
        '/server': {
          target: target,
          secure: false,
          changeOrigin: true,
        },
      },
    },
    test: {
      environment: 'jsdom',
      setupFiles: './src/test/setup.ts',
      globals: true,
      css: true,
    },
  };
});
