# Sectorum React Client

This is the primary Sectorum browser client. The classic Flutter client remains available under `/old/`; both clients use the existing ASP.NET API and SQL Server database.

## Local development

Install Node.js 24 LTS with npm 10 or newer, then run:

```text
npm install
npm run dev
```

Open `http://localhost:5173/`. `npm run dev` proxies `/api/*` to the local ASP.NET server at `https://localhost:44379` and removes the `/api` prefix for local development. `RunLocal.sh` uses `https://game.sectorum.net` by default so the Linux frontend connects to the deployed server; set `VITE_API_TARGET=https://localhost:44379` when intentionally testing against a local IIS Express backend.

From the repository root, `./RunLocal.sh` starts the same Vite server without requiring the `npm` command once `react-client/node_modules` already exists. The launcher resolves the project relative to the script, so it also works when the repository is checked out under a different path or on a case-sensitive filesystem.

The project declares Node `>=24 <25`. The deployment script checks for Node 24 before replacing root client files. npm 12 is supported when paired with Node 24.

`package-lock.json` is authoritative for deployment installs. Use `npm ci` for a clean locked install; it should finish with zero audit vulnerabilities. npm's install-script policy explicitly allows only the pinned `esbuild@0.25.12` postinstall required by the Vite toolchain. Review any newly pending install scripts before approving them.

## Checks

```text
npm run lint
npm run typecheck
npm test -- --run
npm run build
```

The production build is configured for `/` and writes to `dist/`.

## Windows desktop client

The Tauri shell in `src-tauri/` packages this same React app; it does not load the remote game website. The standalone desktop build is Steam-free. It supports the existing username/password flow and Google sign-in through the system browser; ordinary browser Google sign-in remains unchanged. Desktop mode omits web-only GA4 loading. External links use the system browser only for the explicitly scoped HTTPS destinations in `src-tauri/capabilities/main.json`.

Install Node.js 24, Rust stable with the MSVC target, Microsoft C++ Build Tools (Desktop development with C++), and the WebView2 Runtime on Windows. Then install the locked dependencies and run:

```text
npm ci
npm run desktop:dev
npm run desktop:build
```

`npm run desktop:dev` starts the desktop-specific Vite mode and its normal local API proxy. Vite ignores `src-tauri/target/` while watching files so concurrent Rust builds do not trigger filesystem watcher errors. `npm run desktop:build` creates a Windows NSIS installer containing `Sectorum.exe`; packaged modes use `https://game.sectorum.net/api/` by default. Desktop output goes to `dist-desktop/`, never the browser/IIS `dist/`; the existing `npm run build` and deployment flow remain unchanged.

From the repository root, `RunDesktopDev.cmd` starts the desktop dev app with its API proxy pointed at `https://game.sectorum.net`. Running `npm run desktop:dev` directly uses the local backend at `https://localhost:44379`, which must be running for API requests to work.

The desktop package version is maintained in `src-tauri/tauri.conf.json` and `src-tauri/Cargo.toml`, independently from the game protocol version in `src/api/protocol.ts`. Both are currently 2.1.7, but a shell-only hotfix must not change the protocol version.

The Windows package uses the stable application identifier `net.sectorum.desktop` and HTTPS origin `https://tauri.localhost` so WebView storage can resume sessions across launches. Do not change either identity after release. The API's production CORS allowlist includes this desktop origin. Phase 1 acceptance confirmed session resume after fully closing and reopening `Sectorum.exe`. Google sign-in opens the authorization page in the system browser and returns through a temporary loopback listener bound only to `127.0.0.1`; the callback uses state, nonce, and S256 PKCE and expires after three minutes. Set `VITE_GOOGLE_DESKTOP_CLIENT_ID` and `VITE_GOOGLE_DESKTOP_CLIENT_SECRET` in the build process environment, and configure the same client ID as `GoogleDesktopClientId` in the server's `sectorum.config`. Google treats installed-app client secrets as public credentials, so the value is embedded in the app and must never be a Web application client secret. Do not commit local credentials or `.env` files. Stripe checkout/portal testing is for the standalone desktop build only; this does not authorize exposing Stripe purchase flows in a Steam build.

## Deployment

From the repository root on the IIS host:

```powershell
./Rebuild-Flutter-Frontend.ps1
./Rebuild-React-Frontend.ps1
```

For the initial URL swap, deploy and verify Flutter at `/old/` first. The React script refuses to replace root files unless `/old/index.html` exists. It pulls the latest source with `git pull --ff-only` before installing or building and stops before deployment if the branch cannot fast-forward.

The script replaces React-owned files under:

```text
C:\inetpub\wwwroot\SectorumGame
```

It preserves the Flutter classic client in `/old/` and the backend in `/api/`. `Rebuild-Flutter-Frontend.ps1` separately builds and deploys Flutter to `/old/`.

`Rebuild-React-Beta.ps1` remains as a backward-compatible alias.

## API and protocol

The client preserves the existing Sectorum command protocol. Requests send `Content-Type: text/json` and `App-Source: TW v2.1.7 P(REACT)`. Command arguments use the existing `|` separator, `___TWALT___` is used for `PostCommand`, and `___TW___` is preserved inside login/join payloads.

Password login follows the current Flutter flow: fetch the encrypted seed, decrypt it with the compatible FunEncryption implementation, SHA-1 hash `password + seed`, and send the existing login payload.

## Storage isolation

React uses these browser-storage keys:

```text
localStorage: sectorum.react.session
localStorage: sectorum.react.settings (reserved)
sessionStorage: sectorum.react.galaxy
```

It never reads or removes Flutter's `session.json` key.

## Current status

Implemented:

- password login and React-only session resume/logout
- galaxy list, existing-galaxy entry, public/private join flow, and recent public activity
- player, ship-class, and current-sector loading
- responsive sector cockpit, notices, inventory, ship telemetry, and gravity scanner
- warp movement, sector-entry resolution, docked/landed departure prompts, ports, and standard trading
- planet landing/launching and landed-planet telemetry
- cargo jettison and the interactive visited-sector starmap with route plotting and map notes
- private galaxy hosting, Stripe Checkout/Billing Portal access, hosted-galaxy generation, and owner dashboard controls
- protocol, model, storage, API, feature, and component tests

Deferred:

- full ship operations, shipyard, combat screens, corporations, communications, quests, and casinos
