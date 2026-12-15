# React Modern Client — Developer Documentation

**Version:** Browser package `0.2.0`; game protocol `TW v2.4.0 P(REACT)`; desktop package `2.4.0` (independently versioned)
**Last Audited:** 2026-10-04
**Location:** `react-client/` (deployed at `/`; Flutter classic is hosted at `/old/`)
**Status:** Canonical Living Reference Document — update in place whenever React stores, APIs, components, models, or UX workflows change.

---

## Table of Contents

1. [Purpose & Architectural Principles](#1-purpose--architectural-principles)
2. [Technology Stack & Configuration](#2-technology-stack--configuration)
3. [Top-Level Architecture & Application Startup](#3-top-level-architecture--application-startup)
4. [Storage, Session Lifecycle & Authentication](#4-storage-session-lifecycle--authentication)
5. [API Transport, Protocol Framing & Error Handling](#5-api-transport-protocol-framing--error-handling)
6. [Application State & Zustand Store Architecture](#6-application-state--zustand-store-architecture)
7. [Navigation, GameShell & Responsive Cockpit](#7-navigation-gameshell--responsive-cockpit)
8. [Gameplay Features & Implemented Systems](#8-gameplay-features--implemented-systems)
   - 8.1 [Sector Cockpit & Telemetry](#81-sector-cockpit--telemetry)
   - 8.2 [Navigation, Movement & Live Synchronization](#82-navigation-movement--live-synchronization)
   - 8.3 [NPC Live Synchronization & Ambush Flow](#83-npc-live-synchronization--ambush-flow)
   - 8.4 [Interactive Starmap (PixiJS Renderer)](#84-interactive-starmap-pixijs-renderer)
   - 8.5 [Standard Ports & Dynamic Trading Desk](#85-standard-ports--dynamic-trading-desk)
   - 8.6 [Stardock, Class 0 Starports & Shipyard](#86-stardock-class-0-starports--shipyard)
   - 8.7 [Special Ports: Void Market, Repo Depot & Artifact Exchange](#87-special-ports-void-market-repo-depot--artifact-exchange)
   - 8.8 [Planetary Exploration, Telemetry & Landings](#88-planetary-exploration-telemetry--landings)
   - 8.9 [Fleet Management, Ship Operations & Tactical Deployments](#89-fleet-management-ship-operations--tactical-deployments)
   - 8.10 [Combat, Raids & Hostile Encounters](#810-combat-raids--hostile-encounters)
   - 8.11 [Quest Hub & First Flight Tutorial Campaign](#811-quest-hub--first-flight-tutorial-campaign)
   - 8.12 [Communications Console: Mail, Hails, Radio & News Feed](#812-communications-console-mail-hails-radio--news-feed)
   - 8.13 [AI NPC Chat Architecture](#813-ai-npc-chat-architecture)
   - 8.14 [Corporations, Rosters & Leadership](#814-corporations-rosters--leadership)
   - 8.15 [Recent Activity & News Log Presentation](#815-recent-activity--news-log-presentation)
   - 8.16 [Admin Debug Menu & Privileged Operations](#816-admin-debug-menu--privileged-operations)
   - 8.17 [Outer Rim Telemetry HUD & Regional Starmap Navigation](#817-outer-rim-telemetry-hud--regional-starmap-navigation)
   - 8.18 [Research Console & Technology Progression](#818-research-console--technology-progression)
   - 8.19 [Galaxy Pulse Observatory & Returning Commander Telemetry](#819-galaxy-pulse-observatory--returning-commander-telemetry)
9. [Shared Ownership Model & Cross-Cutting Helpers](#9-shared-ownership-model--cross-cutting-helpers)
10. [Live Real-Time Message Monitor](#10-live-real-time-message-monitor)
11. [Design System & Shared UI Primitives](#11-design-system--shared-ui-primitives)
12. [Accessibility & Responsive Layout Behavior](#12-accessibility--responsive-layout-behavior)
13. [Testing Architecture & Verification](#13-testing-architecture--verification)
14. [Build, Tooling & Deployment Infrastructure](#14-build-tooling--deployment-infrastructure)
15. [Current Known Limitations](#15-current-known-limitations)
16. [Remaining Migration Work (React vs Flutter Parity)](#16-remaining-migration-work-react-vs-flutter-parity)
17. [Key File Map & Directory Index](#17-key-file-map--directory-index)

---

## 1. Purpose & Architectural Principles

The React client in `react-client/` is Sectorum's primary web client, designed to deliver a modern, high-performance, modular cockpit interface. The legacy Flutter client remains available at `game.sectorum.net/old/`.

```
┌────────────────────────────────────────────────────────────────────────────────────────┐
│                              REACT CLIENT ARCHITECTURE                                 │
│                                                                                        │
│   React 18 + TypeScript + Vanilla CSS Design Tokens                                    │
│   ┌─────────────────────────────────────────────────────────────────────────────────┐  │
│   │ GameShell & Responsive Cockpit Layout                                           │  │
│   │   - Monospace telemetry gauges, responsive grid, dynamic badges & notices       │  │
│   │   - Isolated PixiJS Canvas for fog-of-war Starmap rendering                     │  │
│   └────────────────────────────────────────┬────────────────────────────────────────┘  │
│                                            │                                           │
│   Modular Zustand State Stores             │ State subscriptions & actions             │
│   ┌────────────────────────────────────────▼────────────────────────────────────────┐  │
│   │ Session, Galaxy, Player, Sector, Movement, Port, Planet, Map, Combat,           │  │
│   │ ShipOps, Transfer, Deployment, Quest, Communications, Corporation, Message      │  │
│   └────────────────────────────────────────┬────────────────────────────────────────┘  │
│                                            │ Pure API invocation                       │
│   API Transport Layer (`src/api/client.ts`)│                                           │
│   ┌────────────────────────────────────────▼────────────────────────────────────────┐  │
│   │ HTTP POST command transport with App-Source and session-token headers           │  │
│   │ Protocol serialization & deserialization (___TWALT___, ___TW___, JSON)          │  │
│   └────────────────────────────────────────┬────────────────────────────────────────┘  │
└────────────────────────────────────────────┼───────────────────────────────────────────┘
                                             │ HTTPS
                                             ▼
┌────────────────────────────────────────────────────────────────────────────────────────┐
│                        ASP.NET Authoritative Backend API                               │
│                (Validation, Turns, Combat, Economy, Ledgers, SQL Server)               │
└────────────────────────────────────────────────────────────────────────────────────────┘
```

### Core Architectural Principles:
1. **Absolute Server Authority:** The client is strictly a presentation and command-dispatching layer. It never calculates commodity pricing, movement success, combat damage, turn deductions, or quest completions locally. All mutations originate from and are committed by the ASP.NET backend.
2. **Modular State Isolation:** Monolithic state patterns have been replaced with fine-grained, domain-specific Zustand stores (`usePlayerStore`, `useSectorStore`, `usePortStore`, `useCommunicationsStore`, etc.).
3. **PixiJS Canvas Isolation:** PixiJS is strictly restricted to hardware-accelerated Starmap rendering (`src/features/map/starmapRenderer.ts`). It receives a normalized layout projection from React and never directly executes API calls or mutates Zustand stores.
4. **Independent Storage Namespace:** React persistent data uses dedicated `sectorum.react.*` keys, completely isolated from Flutter's storage keys (`session.json`).
5. **Robust Live Synchronization:** Active message polling intercepts server-pushed sector changes, fleet movements, and combat ambushes, triggering authoritative state reloads without requiring full page refreshes.

---

## 2. Technology Stack & Configuration

The React client utilizes modern, verified dependencies defined in `react-client/package.json`:

| Layer | Library / Tool | Verified Version | Purpose / Role |
|---|---|---|---|
| **Core Framework** | React | `18.3.1` | Declarative UI framework with functional components and hooks. |
| **DOM Renderer** | React-DOM | `18.3.1` | React DOM integration. |
| **Language** | TypeScript | `5.7.2` | Strict static typing and project references (`tsconfig.app.json`). |
| **Bundler & Dev Server** | Vite | `^6.2.0` | Fast ESM development server and Rollup production bundler. |
| **State Management** | Zustand | `5.0.3` | Lightweight, unopinionated reactive stores with minimal boilerplate. |
| **Hardware Graphics** | Pixi.js | `^8.19.0` | WebGL/WebGPU accelerated 2D Starmap canvas rendering. |
| **Federated Auth** | `@react-oauth/google` | `^0.13.5` | Google Identity Services OAuth login integration. |
| **Desktop Shell** | `@tauri-apps/cli` / `@tauri-apps/plugin-opener` | `2.11.5` / `2.5.4` | Windows Tauri packaging and narrowly scoped system-browser links. |
| **Optional Steam Bridge** | Rust `steamworks` crate | `0.13.1` (SDK 1.64) | Steam-only Tauri feature; dynamically loads the Valve runtime DLL. |
| **Unit Testing** | Vitest | `^5.0.1` | Vite-native unit and integration test runner. |
| **DOM Environment** | jsdom | `^30.0.1` | Browser-like DOM environment for Vitest component tests. |
| **DOM Testing** | `@testing-library/react` | `16.1.0` | Component testing via user-centric DOM queries. |
| **DOM Matchers** | `@testing-library/jest-dom` | `6.6.3` | Custom DOM element matchers for assertions. |
| **Linter** | ESLint | `9.17.0` | Modern flat config (`eslint.config.js`) with React Hooks rules. |
| **Styling** | Vanilla CSS Tokens | Custom | CSS custom properties (`--sectorum-*`), dark sci-fi aesthetic. |
| **Runtime Target** | Node.js / npm | `Node >= 24 < 25`, `npm >= 10` | Engine requirements enforced via `.nvmrc` and `package.json`. |

`react-client/package-lock.json` is the source of truth for reproducible Node dependency installs. The web deployment path uses `npm ci`; Tauri CLI and opener dependencies are exact-pinned. The Rust `steamworks` dependency is exact-pinned and optional behind Cargo's `steam` feature, so browser and standalone desktop builds do not initialize Steam or require its runtime DLL. npm install scripts remain restricted through `package.json` to the reviewed `esbuild@0.25.12` postinstall required by the Vite toolchain. New pending scripts must be reviewed individually.

---

## 3. Top-Level Architecture & Application Startup

### 3.1 App Bootstrapping Flow (`App.tsx`)

```
Browser Loads /
  │
  ├─► App mounts -> triggers useSessionStore.boot()
  │     │
  │     ├──► Reads localStorage['sectorum.react.session']
  │     │     │
  │     │     ├──► Found GUID: POST resumesession(guid)
  │     │     │     ├──► Success: Sets status = 'authenticated' -> Mounts GalaxyScreen
  │     │     │     └──► Failure: Purges storage -> Sets status = 'anonymous' -> Mounts LoginScreen
  │     │     │
  │     │     └──► No GUID: Sets status = 'anonymous' -> Mounts LoginScreen
  │     │
  │     └──► Status == 'authenticated' & Active Galaxy Selected:
  │           ├──► usePlayerStore.load(activeGalaxyId)
  │           ├──► useSectorStore.load(activeGalaxyId, currentSectorNumber)
  │           ├──► useQuestStore.loadQuests(api, activeGalaxyId, playerID)
  │           ├──► GameShell retrieves personal `showAtLogin` events after any actionable entry report is resolved
  │           └──► Mounts GameShell (SectorScreen, Starmap, Comms, ShipOps, Port, Planet)
```

1. **Root Mounting:** Browser mode renders `<App />` inside `<GoogleOAuthProvider>` and retains the current Google Identity Services login. Desktop mode omits that provider and uses its own system-browser OAuth flow. Both modes use the same `App` and React stores.
   - Vite's `desktop` and `desktop-production` modes select desktop shell behavior. `desktop-production` and `desktop-steam` use the production API; Steam mode sets `VITE_STEAM_BUILD=true`. Both desktop production modes strip GA4 script markup and write only to `dist-desktop/`. Set OAuth client values through build-process environment variables; do not commit `.env` files. Browser and standalone desktop bundles retain `P(REACT)`; Steam mode emits `P(STEAM)` for diagnostic source attribution only.
2. **Session Booting:** `useSessionStore.boot()` runs once on startup. If a cached session GUID exists, it invokes `resumesession`.
3. **Screen Orchestration:** View state is derived reactively from store state rather than a heavy URL client-side router:
   - `status === 'anonymous'` $\rightarrow$ `LoginScreen` (Password, browser Google Identity Services or desktop system-browser Google OAuth, `EnlistScreen` registration tabs, and header links to the classic client, SWARM, website, Discord, and developer support).
   - `status === 'authenticated' && !activeGalaxyId` $\rightarrow$ `GalaxyScreen` (Galaxy list, private galaxy join, recent activity feed).
   - `status === 'authenticated' && activeGalaxyId` $\rightarrow$ `GameShell` wrapping `SectorScreen` and active gameplay views.

---

## 4. Storage, Session Lifecycle & Authentication

### 4.1 Browser Storage Architecture (`src/storage.ts`)

To ensure complete isolation from the classic Flutter client and avoid session pollution across browser tabs:

| Storage Medium | Key Name | Data Stored / Purpose |
|---|---|---|
| `localStorage` | `sectorum.react.session` | Active 36-character session GUID issued upon login. |
| `localStorage` | `sectorum.react.themeHint` | Cached active theme key ('dark_electric', 'theme_amber_terminal', etc.) for instant zero-flash initial paint. |
| `localStorage` | `sectorum.react.settings` | Reserved for persistent client UI preferences. |
| `sessionStorage` | `sectorum.react.galaxy` | Currently active `GalaxyID` for the specific browser tab. |

In a packaged Windows build these keys belong to the Tauri WebView origin, not the browser site. The stable Tauri identifier is `net.sectorum.desktop`, with `useHttpsScheme: true` for `https://tauri.localhost`; changing either can strand the saved session. The user must log in once in the desktop app, then verify session resume after fully closing and reopening `Sectorum.exe`.

> [!NOTE]
> React never reads, modifies, or clears Flutter's storage keys (`session.json`). Logging out of the React client safely purges only `sectorum.react.*` keys.

### 4.2 Authentication Modes (`LoginScreen.tsx` & `EnlistScreen.tsx`)

1. **Password Authentication:**
   - Posts the complete plaintext password over HTTPS to `/server/Login`; the server verifies and stores a PBKDF2 password hash. If a value longer than 25 characters receives a generic credential rejection, React retries its first 25 characters once for compatibility with the classic Flutter login field's historical input limit.
2. **Google OAuth Sign-In:**
   - Browser mode captures the Google ID token via `@react-oauth/google` and posts it to `/server/GoogleLogin/`, receiving the authenticated user record and persistent session GUID.
   - Desktop mode creates a random state, nonce, and S256 PKCE verifier in Rust; it opens Google's authorization endpoint in the system browser and listens on a short-lived random loopback port bound only to `127.0.0.1`.
   - Rust accepts only a GET to the loopback root with the exact Host and matching one-time state, exchanges the code with the PKCE verifier and Desktop client secret over TLS, and checks the returned ID-token issuer/audience/expiry/nonce before handing the token to the existing `/server/GoogleLogin/` flow. The browser callback page confirms receipt only; Sectorum continues validation after returning to the app, where OAuth and API failures are shown inline. Local token errors distinguish malformed responses from issuer, audience, expiry, and nonce failures. The server independently validates the token signature and audience.
   - The desktop build uses `VITE_GOOGLE_DESKTOP_CLIENT_ID`; the server must list that same public client ID as `GoogleDesktopClientId` alongside the browser `GoogleClientId`. Supply `VITE_GOOGLE_DESKTOP_CLIENT_ID` and `VITE_GOOGLE_DESKTOP_CLIENT_SECRET` through the build process environment. Google treats installed-app client secrets as public credentials; the value is embedded in the packaged desktop app and is not a Web application secret.
3. **New Commander Enlistment (`EnlistScreen.tsx`):**
   - Implements new account registration with exact backend cryptographic parity.
   - Sends the password, security question, and normalized security answer over HTTPS for server-side PBKDF2 storage; the browser does not derive authentication or recovery hashes. New and reset account-password controls enforce the server's 100-character maximum.
   - Handles email verification requirements by transitioning to a dedicated verification guidance view.
4. **Session Expiration Handling:**
   - When any API call returns `ProtocolCodes.SESSION_EXPIRED` (`"-12345"`), `SectorumApiError` triggers `useSessionStore.handleExpired()`, clearing storage and returning the commander to the login screen with an explanatory notice. Hosting polling registers the same expiry callback and cancels its timers during logout.
5. **Galaxy Presence & Arrival News:**
   - Entering a joined galaxy calls `playerlaunchedgalaxy`, matching Flutter's entry flow and creating the server-side public arrival activity entry. Leaving through the galaxy selector and logging out call `playerleftgalaxy` as best-effort presence cleanup; the backend does not publish a public departure entry.
   - Logout resets `usePublicActivityStore`, so the login screen reloads the public feed instead of retaining a stale pre-session snapshot. While the login screen is mounted, React polls the feed every 30 seconds. The feed is not filtered to hide the current commander; it requests non-personal activity from the shared server endpoint.

---

## 5. API Transport, Protocol Framing & Error Handling

### 5.1 Transport & Headers (`src/api/client.ts`)

- **Base Endpoint:** Defaults to `/api/` (proxied in Vite dev mode to ASP.NET backend at `https://localhost:44379`) or `VITE_API_BASE_URL`.
- **Headers:**
  - `Content-Type: text/json`
  - `App-Source: TW v2.1.7 P(REACT)`
  - `X-Sectorum-Session: {SessionGUID}` (supplied on every authenticated command and file/logo upload).
  - `X-Sectorum-Request-Id: {RequestID}` (generated once for each command action and required by registered economic mutations).
- **Request Timeout:** All HTTP requests are bounded by a 30-second `AbortController` timeout.
- **Cache Invalidation:** Command responses are retrieved through POST and UI state is refreshed from the server after mutations; public GET helpers, if added, use `cache: 'no-store'`.
- **Galaxy Selection Payload:** `getGalaxies()` calls `getgalaxynames`; its lightweight galaxy projection includes `numberOfSectors` so `GalaxyScreen` cards show the configured map size instead of relying on the model's legacy default.
- **Temporary Knockout:** A negative galaxy ID in `SectorumUser.galaxies` means the existing character is temporarily knocked out. `GalaxyScreen` presents that character and disables entry instead of showing first-join registration. While a knocked-out character is on the galaxy list, `useGalaxyStore.load()` refreshes the session's galaxy membership and the screen polls every five minutes; once Exturn clears the knockout, the same character can enter without rejoining.

### 5.2 Command Framing

All command dispatch uses `POST /server/Command`. The session GUID is carried exclusively in `X-Sectorum-Session`; it is never part of a URL or command body:

```
[CommandType]___TWALT___[PipeDelimitedArgs]
```

Responses are parsed based on structure:
- **Simple Protocol Codes:** Exact matches evaluated against `ProtocolCodes` (`"1"`, `"0"`, `"NOTENOUGHTURNS"`, etc.).
  - *Note: Success responses may append trailing payloads using the `|` delimiter (e.g., `SUCCESS|6|12` for Alignment and XP gains). Client handlers must evaluate `result.startsWith('SUCCESS')` rather than checking strict equality to avoid treating successful mutations as failures.*
- **Delimited Strings:** Unpacked using `TW_SEPARATOR` (`"___TW___"`).
- **JSON Payloads:** Unwrapped from JSON-encoded responses and mapped into strongly-typed domain models (`src/models/index.ts`).

Gameplay stores pass the active session GUID explicitly and use per-store busy guards so one React client cannot submit the same action twice while it is pending. The API client also coalesces simultaneous identical submissions. A request ID is created before dispatch, retained after a timeout or connection failure, reused by the next identical retry in that session, and discarded only after a definitive response. Request IDs never appear in URLs. The backend remains authoritative for authentication, authorization, pricing, idempotency, and transaction safety.

Casino commands add the request ID as the fifth body argument as well as the `X-Sectorum-Request-Id` header. Procyon returns a client-visible state DTO after each accepted command; `useCasinoStore` replaces its local state from that DTO, refreshes authoritative player data on `STALE`, and refreshes again after an uncertain settlement so a committed result cannot leave the casino modal locked open. Active wagered games restore from the authoritative player payload, while an untouched Zetrona session is abandoned automatically because it has no bets to resume; Zetrona QUIT also closes the server session before returning to the selector. Zetrona start failures clear the optimistic local game selection and leave the lobby visible. Restored Procyon state reads its wager from the server payload, completed games display the server payout and score outcome in a table-level result overlay above the house and board cards, occupied board stacks expose both card counts and summed points for move planning, and local practice moves stage capture cards on their own array before requesting a highlighted capture target. Player replacement cards use keyed face-specific deal animations; House moves animate from the hidden hand to the selected stack after any player capture sequence, captured stacks travel together, and third Supernova plays show an explosion while the holding pile travels to the active player's score. The Commander advantage is shown in telemetry and with a board marker. The Procyon action controls reserve a fixed-height PLAY CARD slot, and the memoized game view subscribes only to relevant casino fields, so card selection and unrelated casino refreshes do not resize or redraw the whole casino modal unnecessarily. The Procyon wager panel also offers a client-only practice mode with a sample board; practice moves never call casino endpoints, persist player state, or settle credits. Chromium-based browsers use click-to-select/click-to-place mode as a workaround for Chromium issue 547549661; Firefox retains drag-and-drop.

Production CORS is restricted by the backend's `AllowedCorsOrigins` configuration, which includes the Tauri desktop WebView origin `https://tauri.localhost`. Local React development normally uses Vite's same-origin `/api` proxy and therefore does not need a CORS exception.

### 5.3 Modular API Client Surface

The client divides API endpoints into focused, single-responsibility modules under `src/api/`:

| API Module | File Location | Key Methods Exposed |
|---|---|---|
| **Core Client** | `src/api/client.ts` | `login`, `resumeSession`, `getGalaxies`, `playerLaunchedGalaxy`, `playerLeftGalaxy`, `joinGalaxy`, `resetPlayerInGalaxy`, `getPublicGalaxyActivity`, `getPlayer`, `getNewsSinceLastLogin`, `getPersonalNews`, `getSector`, `jettisonCargo`, `runGravityScanner`, `getServerVersion` |
| **Movement API** | `src/api/movementApi.ts` | `moveShip`, `continueShipMove`, `clearSectorEntryReport`, `hasWormDriveBeacon` |
| **Port API** | `src/api/portApi.ts` | `dockShip`, `disembarkShip`, `grantCommission`, `getPortTradeQuote`, `makeBuyOffer`, `makeSellOffer`, `buyInventoryItem`, `sellInventoryItem`, `buyShip`, `sellShip`, `repairShip`, `transactWithBank`, `getActiveBounties`, `postBounty`, `claimBounty`, `withdrawBounty`, `pveContractGetData`, `pveContractAccept`, `pveContractClaim`, `pveContractCancel`, `getRepoItems`, `buyRepoItem`, `getArtifactInventory`, `sellArtifact`, `getItemRecoveries`, `purchaseItemRecovery`, `getVoidMarketData`, `createVoidMarketListing`, `purchaseVoidMarketListing`, `collectVoidMarketPayouts`, `postVoidMarketTip`, `takeLoan`, `repayLoan` |
| **Planet API** | `src/api/planetApi.ts` | `landShip`, `launchShip`, `getPlanetFromSector`, `setMedicalPopulationControlEnabled`, `setTradeAgreementDetails` |
| **Map API** | `src/api/mapApi.ts` | `getVisitedSectorData`, `getShortestPath`, `getMapNotes`, `saveMapNote`, `deleteMapNote`, `getKnownObjectives` |
| **Combat API** | `src/api/combatApi.ts` | `attackShip`, `alienAttacking` |
| **Ship Ops API** | `src/api/shipApi.ts` | `boardShip`, `validateShipBoardPassword`, `reRegisterShip`, `setShipPassword`, `transferInventoryBetweenShips` |
| **Deployment API**| `src/api/deploymentApi.ts` | `deployItem`, `recoverItem`, `removeTrackingMine` |
| **Quest API** | `src/api/questApi.ts` | `getQuestsForPlayer`, `claimQuestReward` |
| **Comms API** | `src/api/communicationsApi.ts`| `sendEmail`, `getEmailForPlayer`, `deleteEmail`, `setEmailOpenStatus`, `sendHail`, `sendChatMessage`, `getChatMessages`, `getTavernWallMessages`, `postTavernWallMessage`, `deleteTavernWallMessage` |
| **Corporation API**| `src/api/corporationApi.ts` | `getCorporationDirectory`, `getCorporationSummary`, `createCorporation`, `joinCorporation`, `leaveCorporation`, `inviteToCorporation`, `acceptInvite`, `declineInvite`, `kickMember`, `disbandCorporation`, `transferLeadership` |
| **Message API** | `src/api/messageApi.ts` | `getPlayerMessages` |
| **Billing API** | `src/api/billingApi.ts` | `startCheckout`, `openBillingPortal`, `getUserBillingStatus`, `getSubscriptions`, `getPrivateGalaxyStatus`, `createPrivateGalaxy`, `updatePrivateGalaxyPassword`, `deleteHostedGalaxy` |
| **Admin API** | `src/api/adminApi.ts` | Galaxy configuration and lifecycle commands, including `runBigBang` (`runbigbang`), plus debug, placement, identity, and Exturn operations |

Navigation protocol arguments are intentionally trailing and backward-compatible at the command-framing layer. `MapApi.getShortestPath(..., allowRedSectors = false)` appends the per-plot red-sector permission to `getshortestpath`. `MovementApi.moveShip(..., sessionGuid, allowRedSectors = false, requestedDestinationSector = 0)` appends the route permission and original requested destination to `moveship`. `ProtocolCodes` mirrors `AUTOPILOT_RED_SECTOR` and `AUTOPILOT_DESTINATION_MISMATCH` so the movement store can distinguish a server Danger halt from a generic failure.

---

## 6. Application State & Zustand Store Architecture

All client state is organized into decoupled, single-purpose Zustand stores:

```
┌────────────────────────────────────────────────────────────────────────────────────────┐
│                               ZUSTAND STORE TOPOLOGY                                   │
│                                                                                        │
│  Session & World Layer                                                                 │
│  ┌──────────────────────┐  ┌──────────────────────┐  ┌──────────────────────────────┐  │
│  │    useSessionStore   │  │    useGalaxyStore    │  │    usePublicActivityStore    │  │
│  │ (User, GUID, Status) │  │  (Galaxies, Join)    │  │  (Recent Activity Feed)      │  │
│  └──────────────────────┘  └──────────────────────┘  └──────────────────────────────┘  │
│                                                                                        │
│  Active Gameplay Layer                                                                 │
│  ┌──────────────────────┐  ┌──────────────────────┐  ┌──────────────────────────────┐  │
│  │    usePlayerStore    │  │    useSectorStore    │  │       useMovementStore       │  │
│  │ (Player, ShipClasses)│  │ (Sector Telemetry)   │  │ (Warp, Conduits, Challenges) │  │
│  └──────────────────────┘  └──────────────────────┘  └──────────────────────────────┘  │
│                                                                                        │
│  Specialized Domain Stores                                                             │
│  ┌──────────────────────┐  ┌──────────────────────┐  ┌──────────────────────────────┐  │
│  │     usePortStore     │  │    usePlanetStore    │  │         useMapStore          │  │
│  │ (Trade Desk, Special)│  │ (Surface Telemetry)  │  │  (Visited Sectors, Routing)  │  │
│  ├──────────────────────┤  ├──────────────────────┤  ├──────────────────────────────┤  │
│  │    useCombatStore    │  │    useShipOpsStore   │  │      useTransferStore        │  │
│  │ (Battle Reports)     │  │ (Boarding, Passwords)│  │  (Ship-to-Ship Transfers)    │  │
│  ├──────────────────────┤  ├──────────────────────┤  ├──────────────────────────────┤  │
│  │  useDeploymentStore  │  │    useQuestStore     │  │   useCommunicationsStore     │  │
│  │ (Fighters & Mines)   │  │ (Tutorial & Rewards) │  │ (Mail, Hails, Radio, News)   │  │
│  ├──────────────────────┤  ├──────────────────────┤  ├──────────────────────────────┤  │
│  │ useCorporationStore  │  │   useMessageStore    │  │        useNoticeStore        │  │
│  │ (Roster, Invites)    │  │ (Polling, Live Sync) │  │   (Alerts & Status Toasts)   │  │
│  └──────────────────────┘  └──────────────────────┘  └──────────────────────────────┘  │
└────────────────────────────────────────────────────────────────────────────────────────┘
```

- **Reactivity & Reset on Logout:** All stores export a `.reset()` method. `useSessionStore.logout()` orchestrates a synchronized reset across all domain stores, terminating background polling loops, purging cached data, and resetting the public activity feed after best-effort active-galaxy presence cleanup. Successful `useGalaxyStore.resetCharacter()` calls the additive `resetplayeringalaxy` command, removes that galaxy from the local session list, resets galaxy-scoped stores while preserving the authenticated account/session, then reloads the galaxy selection list. The server owns eligibility and cleanup; React requires the player to type `RESET` and reports the corporation restriction.

---

## 7. Navigation, GameShell & Responsive Cockpit

`GameShell.tsx` provides the persistent sci-fi cockpit shell across all gameplay views:

The primary navigation order is Sector, Starmap, Ship Ops, Port, Planet, Corp, Quests, Comms, and Profile. Profile remains the final rightmost tile.

1. **`GameHeader.tsx`:** Displays galaxy and sector breadcrumbs, commander name, active ship class, turns remaining, quick logout, and return-to-galaxy-select actions. In the header action slot reserved for privileged **DEBUG**, regular players see **FEEDBACK** instead; it opens `PlayerFeedbackModal`, which submits a report through the authenticated `postfeedback` command, and the server email includes current account and character context. The green **"SESSION ACTIVE"** badge confirms that the local authenticated cockpit is active; it is cosmetic and does not report commander presence to other players. A persistent red **"SHIP PASSWORD NOT SET"** warning appears between the sector context and commander details until the commanded hull is protected; the warning is keyboard-accessible and opens **Ship Ops → Security** directly. For privileged admin users (chuck/mike + `isAdmin`), an amber **"⚙ DEBUG"** button renders in the header actions area, opening the `AdminDebugModal`.
2. **`GameNav.tsx`:** Primary navigation tab bar with dynamic badge indicators:
   - **SECTOR:** Primary cockpit view (always active).
   - **STARMAP:** Interactive sector map and route plotter.
   - **SHIP OPS:** Fleet inventory, tactical deployments, boarding, towing, and transfers.
   - **PORT:** Enabled when a port exists in the current sector or ship is docked.
   - **PLANET:** Enabled when planets exist in the current sector or ship is landed.
   - **COMMS:** Communications console (Subspace Mail, Live Hails, Radio, News Feed, Personal News) with the current unread inbox count.
   - **QUESTS:** Quest hub with active objective badges.
   - **CORP:** Corporation registry, roster, and invitations with pending invite counters.
   - **PERSONAL:** Commander record and alien relationships plus personally owned planet, mine, and fighter registries.
3. **`ShipStatusPanel.tsx`:** Monospace telemetry sidebar detailing hull integrity, shields, deployed fighters, cargo hold capacity, carried credits, turns, experience, and alignment. Bank balance is intentionally kept out of fast-changing ship telemetry and is shown on the Personal view. When the commanded ship is docked or landed, the panel also exposes the matching departure action (`DISENGAGE PORT` or `LEAVE PLANET`) and returns the cockpit to Sector view after success. The telemetry sidebar also provides a Quick Move destination field whose route dialog offers an available direct warp, a visited-sector Celestial Compass jump, or server-plotted Starmap routing; upon successful arrival in a new sector, the destination input and any prior route error state are automatically cleared.
4. **`PlayerProfileView.tsx`:** Personal view shows commander relationships, asset tabs, and a dedicated **Customization** tab with `ThemeCustomization.tsx`, `CommanderPictureCustomization.tsx`, and `StarNamingCustomization.tsx`. Themes support non-destructive live previews across 7 palettes, default free Dark Electric, account-wide server-authoritative persistence, and one-time unlocks whose displayed price comes from the Stripe catalog (configured for $1.00 each). Admin accounts can select premium themes without purchase or entitlement. Previews are canceled when the customization view unmounts. Commander pictures support upload, preview, moderation status, and $1.00 checkout. Star naming shows galaxy-scoped credit balance, $1.00 / $4.00 Stripe packs, and named-star dates and moderation states with a **Locate on Map** action. **Enter Star Naming Mode** opens the starmap, where the player selects an eligible star and submits a 3–32 character name; clicking a public named star opens its cosmetic details. The starmap also has a persisted stars visibility toggle. The view shows personal finances and offers **Reset Character in This Galaxy** with a typed `RESET` confirmation; galaxy-scoped star naming purchases and claims survive that reset.
5. **`GameNotices.tsx`:** Bounded 30-entry toast notification stack with 10-second auto-dismissal, severity levels (`info`, `success`, `warning`, `danger`), and raw protocol disclosure toggles (restricted to admin users only). Clicking anywhere on a notice dismisses it immediately; the raw-data control remains independently operable.
6. **`LoginEventsModal.tsx`:** On the first GameShell mount for a galaxy, retrieves personal `showAtLogin` galaxy-log entries through `newssincelastlogin` and presents them in a blocking return log. The request waits behind an actionable sector-entry report; the backend marks returned rows viewed when it returns them, while React retains the fetched rows for the active cockpit session and exposes a persistent GameHeader control to reopen the log after dismissal. The Communications `PersonalNewsView` separately provides a read-only 7/15/30-day archive of the same GalaxyLog source without changing viewed state.
7. **Protocol result normalization:** `protocolCodes.ts` centralizes recognition of both numeric (`0`/`1`) and textual (`FAILURE`/`SUCCESS`) legacy responses. Count-returning actions additionally require a positive integer, preventing a zero failure/count from being presented as a successful deployment. Data-returning features reject either failure representation before parsing JSON.

---

## 8. Gameplay Features & Implemented Systems

### 8.1 Sector Cockpit & Telemetry (`SectorScreen.tsx`)

The main sector view renders complete real-time tactical awareness:
- **Sector Telemetry:** Territory ownership, ring tier, Safe Zone markers, and Imperial Space indicators appear in the sector header. NavHaz is represented once as a sector entity with its percentage instead of a duplicate full-width warning banner.
- **Fedspace Ship Capacity Indicator:** When present in Federation space (sectors 1–10, territory 1, or Safe Zone), the sector header displays a live ship capacity badge showing open-space ship density against the galaxy limit (e.g. `FEDSPACE SHIPS: 4/10` or `CAPACITY REACHED (10/10 SHIPS)`).
- **Mine Deployment Capacity and Damage Preview:** The mine dialog reads `maxMinesPerSector` from the active galaxy, applies the 10% Ring-1 limit, subtracts the quantities in all existing sentry/tracking stacks, and caps both controls to the lesser of ship inventory and remaining sector capacity. Successful feedback names the exact requested amount; the server rejects requests above current capacity instead of partially fulfilling them. Sentry deployment also previews detonations, raw damage, and survivors for the resulting same-ownership stack using `sentryMineDamageRatio` and `sentryMineDamage`; the one-mine case is shown as a percentage chance because the server resolves it with a random roll.
- **Fighter Mode Guidance:** The deployment dialog explains the currently selected defensive, offensive, or toll behavior. Toll mode previews the resulting demand using the server formula `total toll fighters × tollFighterTollAmount`, including a same-ownership stack that the deployment will merge into or convert to toll mode.
- **Entity Visual Grid:** Ports, Planets, open-space Ships, and Sector Items (Mines, Fighters, Beacons, PvE Boss Nests) render with semantic icons and status tooltips. Planet entries are ordered A–Z by visible planet name and show their resolved class/type; the planet selector keeps the class key with the readable type on its second line and the PLANET header keeps the key out of the active name. Planet sector cards put type and ownership on separate lines. Ship cards put the resolved ship class and ownership beneath the image, using the same `CORP: <name>` ownership convention as planets. Docked and landed ships are removed from the open-space contact grid and rendered as small clickable overlays on their port or planet; planetary overlays require the Planet Scanner, matching Flutter visibility. Corporate fighters, sentry mines, tracking mines, and planets are labeled with `CORP: <name>` so shared assets are not mistaken for personal deployments. Open-space ship cards now show visible `DISABLED` (wrench), `TOWING`/`TOWED` (tow-truck), and `PILOTED` (person/silhouette) indicators; the same state labels are included in accessible text and scanner telemetry.
- **Cloaked Contact Privacy:** General `getsector` responses remove other cloaked ships before serialization, and React sector parsing/rendering independently drops any cloaked contacts. Logout and the Sector Actions **Activate & Exit** workflow only proceed after an authenticated cloak activation returns the consumed inventory item's positive ID; Activate & Exit then performs a full session logout.
- **Corporation Registration:** Corporation names are checked within the active galaxy by `GetCorporation`. The creation command returns the new globally assigned positive corporation ID—not a Boolean success code—so React accepts any positive integer, refreshes player ownership, and reports specific name, membership, and registration-fee failures.
- **Warp Conduits:** Interactive destination buttons showing larger destination numbers, territory flags, and one-way indicators.
- **Gravity Scanner:** Modal scanner (`GravityScannerPanel.tsx`) parsing density formulas, identifying cloaked ships, tracking mines, hidden caches, and anomaly mass.
- **Spectrographic Scanner:** `SpectrographicScannerModal.tsx` parses the structured sector response into complete, readable rows for NavHaz, ports, planets, ships, and sector items, including ownership, locations, docked/ground counts, citadel capabilities, damaged counts, and vessel states. The model parser preserves the server's optional port ship count and planetary defensive fields.
- **Adventure and NavHaz Flow:** `adventureStore.ts` blocks repeat submissions while showing results, reports failed investigations, immediately reconciles the confirmed 50-turn/100-XP result in the player state, and reloads the authoritative player/sector payload. The server rejects repeat NavHaz investigations before charging turns; this shared guard preserves Flutter compatibility without changing Flutter source.

### 8.2 Navigation, Movement & Live Synchronization (`useMovementStore.ts`)

```
Commander Clicks Warp Conduit or Quick Move Jump
  │
  ├─► Check Docked / Landed State
  │     ├──► If Docked: Opens "DISEMBARK & WARP" / "DISEMBARK & JUMP" Confirmation Modal
  │     └──► If Landed: Opens "LEAVE PLANET & WARP" / "LEAVE PLANET & JUMP" Confirmation Modal
  │           └──► PendingDepartureModal gates movement on departure result:
  │                 disembark()/launch() must return true before moveShip fires
  │                 moveShip called with skipDepartureCheck=true to bypass
  │                 the port/planet guard (stale client state race condition)
  │                 usingCompass flag preserved across the departure workflow
  │
  ├─► Manual Danger Note Check (Warp / Compass / Worm Drive / Starmap)
  │     └──► Opens shared DangerSectorWarningModal before the first MapNote.badSector
  │           and resumes the exact movement arguments only after confirmation
  │
  ▼
Dispatches movementApi.moveShip(galaxyId, shipId, destinationSector, ..., usingCompass,
                                sessionGuid, allowRedSectors, requestedDestinationSector)
  │
  ├─► Return Code 1 (SUCCESS) ──► Re-loads Player & Sector State Authoritatively
  │                               Clears Quick Move target input & error state
  ├─► Return Code 20 (DEFENSIVE FIGHTERS) ──► Opens SectorEntryModal (Fight / Toll / Retreat)
  ├─► Return Code 30 (TOLL FIGHTERS) ──► Opens SectorEntryModal (Pay Toll / Fight / Retreat)
  ├─► Return Code 40 (NAV HAZARD / MINES) ──► Opens SectorEntryModal (Stay / Retreat)
  └─► Return Code 0 (FAILURE) ──► Emits Game Notice with diagnostic reason
        (Server returns 0|REASON|key=value; client parses and displays reason)
```

- **Interactive StarMap:** Uses hardware-accelerated Pixi.js (`src/features/map/`) to render visited space, ring configurations, and routing paths without blocking the UI thread. Sector cards retain high-contrast source-card warp labels, while the React inspector uses an opaque panel treatment and closes when the Pixi stage receives a map-background click. Zoom and LEGEND controls use solid, high-contrast panels, with zoom stacked directly above LEGEND along the lower-right edge so they remain separate from the inspector. The canvas waits for Pixi initialization before applying layouts and retains the latest React layout so asynchronously loaded map data cannot be replaced by the empty first-render layout.
- **View Transitions:** Successful Autopilot and Worm Drive engagements automatically revert the active cockpit view to the primary Sector display upon completion to preserve situational awareness.
- **Sector Entry Reports on Galaxy Load:** `parseShip()` retains and decodes `sectorEntryReport` plus `sectorEntryStatus`. When a player enters a galaxy, actionable defensive-fighter, toll-fighter, and stay-or-retreat reports reconstruct `movementStore.entryPrompt`, and `GameShell` mounts the blocking `SectorEntryModal`; these reports remain pending across browser refreshes until the commander chooses an action. The modal leads with a concise decision card and keeps the verbose entry transcript in a collapsed details section. Fighter attacks resolved from that modal are parsed into the persistent battle-report surface before any autopilot continuation choice appears. Non-interactive reports display as notices and are then cleared server-side. The server also rejects actionable-report clearing and ignores client attempts to substitute a different entry phase.
- **Worm Drive Navigation:** `StarmapMoveConfirmModal.tsx` evaluates whether a jump is safe (Navigator officer aboard or Marker Beacon deployed) or warns the commander before executing a hazardous "blind jump". The shared Danger-note confirmation runs before the Worm Drive movement and preserves its path and equipment arguments.
- **Celestial Compass & Quick Move (`QuickMoveModal.tsx`):** `CelestialCompassModal.tsx` is exposed from Ship Ops when the artifact is installed. The persistent `GameShell.tsx` preloads shared map data when entering a galaxy, so the Compass has visited-sector destinations without requiring the Starmap to be opened first. It restricts destinations to visited sectors and delegates the no-fuel, normal-turn jump to `moveShip(..., usingCompass=true)`. Quick Move (`QuickMoveModal.tsx`) reuses these rules with standardized button styling (`WARP`, `COMPASS`, `STARMAP` all using `variant="secondary"`). When landed on a planet surface or docked at a port, Compass jumps remain accessible and trigger `PendingDepartureModal` (`LEAVE PLANET & JUMP` or `DISEMBARK & JUMP`) rather than being hard-disabled. Warp, Compass, and starmap movement use `DangerSectorWarningModal` for the first personal `badSector`; the confirmation is one-request scoped. Quick Move inputs and route errors are cleared immediately upon travel. Fedspace sectors display a live traffic badge indicating open-space occupancy (`FEDSPACE SHIPS: X/10`), where excess unpiloted hulls are subject to traffic-control relocation on logout or ship switching.
- **Multi-Hop Autopilot (`StarmapAutopilotModal.tsx`):** After plotting a route on the starmap, the commander can engage autopilot to traverse the entire path automatically. The autopilot system supports two modes:
  - **Standard Mode:** Moves the ship one sector at a time and stops at ordinary points of interest (ports, planets, and ships) as well as unresolved hazards. `StarmapAutopilotHaltedModal.tsx` identifies the actual stop reason and allows the commander to continue or cancel.
  - **Express Mode:** Sends the full multi-hop path to the server in a single `moveship` call (sectors joined by `_` separator, e.g. `5_8_12_15`). Ordinary ships, ports, and planets do not stop Express; mines, fighters, nav hazards, and other damaging entry hazards still resolve through the backend. Roaming-hostile warnings are not queued for intermediate sectors that Express immediately leaves, but a hostile encounter at the final destination can still warn the commander. If an entry attack occurs, the battle report is shown before the remaining route is offered for continuation.
  - **Danger Routing:** The server plots around the player's `MapNote.badSector` entries as intermediate nodes by default. The Standard/Express modal exposes an unchecked per-route `USE RED SECTORS` option; enabling it replots the selected destination. A selected final Danger destination requires a separate confirmation. The server receives the original requested destination separately from the current next hop, validates that the path terminates there, and checks every Standard/Express hop before entry. A newly red intermediate sector returns `AUTOPILOT_RED_SECTOR` before entry; a stale or altered terminal path returns `AUTOPILOT_DESTINATION_MISMATCH` rather than inheriting final-destination approval.
  - **Route Orchestration:** `StarmapView.tsx` manages the autopilot workflow, coordinating between `StarmapAutopilotModal` (route preview, red permission, and final-Danger confirmation), `StarmapAutopilotHaltedModal` (hazard/red resolution and actual scan target), and `StarmapMoveConfirmModal` (Worm Drive validation). The plotted route is computed server-side via `getshortestpath`. Remaining route arrays, mode, red permission, and original destination survive departure dialogs, entry prompts, battle reports, stale-route halts, and explicit `CONTINUE THROUGH DANGER`.
- **Live State Synchronization:** Real-time movement events (`moveship`, `addship`, `removeship`) intercepted by `useMessageStore` trigger immediate, silent sector reloads to keep co-located player positions synchronized without screen flickers. `moveship` also announces arrivals and departures (delaying stealth-arrival disclosure to match the classic client); planet ownership changes and `planetexplodes` events announce the gameplay result and refresh the affected sector. Synchronous `moveship` reports containing ion-cannon or tractor-beam text receive dedicated planetary-defense notices.

### 8.3 NPC Live Synchronization & Ambush Flow

**Server-Authoritative Hostile Encounter System:**

NPC hostile encounters are fully server-controlled. The client does not decide who is hostile or when to attack.

```
Player Enters Sector / Undocks / Launches
  │
  ▼
Backend: ScheduleHostileEncounter (ShipCombatService.cs)
  │
  ├─► Validates: Not safe zone, not cloaked, no Diplomat, no Cosmic Resonator
  ├─► Validates: No Rookie Protection, not Imperial Space with good alignment
  ├─► Searches sector for hostile NPC (Pirates always; Aliens only if ClassDislikesPlayer)
  │     └── Friendly/neutral trading aliens are NEVER selected
  │
  ├─► Broadcasts `hostilewarning` message to player  ─────────► (Client displays countdown)
  │
  ├─► Task.Delay(13000ms)  ◄── Polling-safe: exceeds max poll interval (8s)
  │
  ├─► Re-validates: Player still in sector, not docked, not landed, not cloaked
  │
  └─► Executes AttackShipInternal → Broadcasts `hostileattack` with battle report
```

**Polling-Safe Timing Design:**
- Both clients poll the server for messages every **4 seconds** (other players in sector) or **8 seconds** (solo). Because the game uses HTTP polling rather than WebSockets, the server delay must exceed the maximum poll interval to guarantee the warning arrives before the attack.
- The server waits **13 seconds** total. The `hostilewarning` message is queued immediately, so the client receives it on its next poll (4–8s into the delay). The client then displays a **~5-second local countdown**, giving the player time to warp away, dock, or land.

**Alien Hostility & Diplomacy:**
- Pirates and pirate-faction NPCs are universally hostile.
- Alien NPCs are hostile **only** if `AlienClass.ClassDislikesPlayer(player)` returns `true`, which is determined by active debt in `PlayerAlienDebt` (surfaced to the client via the `player.enemyAliens` compatibility cache). See DEV_DOCUMENT.MD §13.7 for debt values and decay mechanics.
- Friendly or neutral aliens encountered via trading will never be selected for combat. This prevents the reported issue where Nyx (a trading partner) attacked the player in their own sector.

**Client-Side Components:**

1. **`messageStore.ts` — `hostilewarning` handler:** When the message monitor receives a `hostilewarning` event for the current sector (or the active movement destination while a warp is in flight), it dispatches a `danger`-level notice to `useNoticeStore` alerting the commander with the hostile ship name and a countdown to flee or dock. Stale warnings for sectors already left are discarded.
2. **`messageStore.ts` — `hostileattack` handler:** When the attack resolves, the server sends `hostileattack` with a strongly escaped combat result payload. The handler decodes it before `useCombatStore.processAutomaticEncounter()` splits the `___TW___` boundary, parses the `ShipActionResult`, and opens `BattleReportModal.tsx` with the resolved outcome and readable tactical transcript.
3. **Persistent report presentation:** `GameShell` mounts automatic NPC battle reports above every cockpit view, so changing tabs while the delayed server attack resolves cannot hide the result. The report remains open until the commander dismisses it. Only the server-issued `hostilewarning` and `hostileattack` messages drive this flow; no duplicate client-side attack timer is shown.
4. **Safe Abort:** If the player warps away, docks at a starport, lands on a planet, or activates a cloaking device during the countdown window, the server aborts the encounter with no damage.
5. **Silent Exturn Relocations (Known Limitation):** NPC movements executed during daily Exturns and 30-minute turn ticks (Police, Karen, Scraps, Tom, Blorp, and Pirate respawns) update the database directly without broadcasting live `moveship` messages. Commanders observe their new locations on their next scan or sector action.

### 8.4 Interactive Starmap (PixiJS Renderer) (`src/features/map/`)

- **PixiJS 2D Engine:** Hardware-accelerated canvas (`StarmapCanvas.tsx` & `starmapRenderer.ts`) rendering coordinate-aligned square sector cards, deterministic fan-out for overlapping cards, asset sprites, link conduits, danger badges, and route highlights.
- **Fog of War:** Displays visited sectors with full available telemetry while rendering unvisited outbound destinations as deterministic frontier cards with red styling and no fabricated details.
- **Interactive Controls:** Smooth pan, zoom (0.1x to 4.0x), center-on-ship, and inspector panel (`SectorInspector.tsx`). The map now uses the existing starfield assets, a galaxy title treatment, a glass control rail, and explicit zoom buttons while retaining the visible `SECTOR #` input, direct `GO` route action, legacy keypad entry, and map-note search. Selecting a destination exposes an explicit `TRAVEL TO SECTOR` action in the inspector while retaining the existing plotted-route and multi-hop confirmation flow.
- **Context Menu Placement:** Right-clicking a sector opens the warp action menu inside the starmap bounds. Placement prefers the lower-right of the pointer, flips upward or leftward independently when an edge would clip it, clamps oversized/edge cases, and reflows on window resize.
- **Map Legend:** The `STARMAP LEGEND` modal describes the current square-card visuals: visited and unexplored frontier cards, current/selected outlines, port class codes, planet sprites, source-card warp gutters, normal/wormhole/route links, map notes, and objective/danger badges. It does not describe the retired circular node or territory-overlay visuals.
- **Visited-Sector Rendering Contract:** The normalized `StarmapSectorNode` carries the server-provided port classification, encoded planet classes, and warp destination numbers. Port buy/sell codes render beside the port artwork, while high-contrast warp destination numbers render in an opaque, outlined gutter inside the source card so adjacent cards cannot claim them visually. Overlapping cards are fanned out deterministically; the retired territory ellipse overlay is not rendered. The visual refresh is presentation-only and does not add a map endpoint, database field, or movement protocol.
- **Server Shortest-Path Routing:** Calls `getshortestpath` (supporting Quantum Tunneler jumps and optional personal-Danger avoidance) to plot optimal warp conduits. The route store records the selected destination and whether the route was plotted with red sectors enabled. Automatically switches viewport to the cockpit upon executing warp from the starmap.
- **Danger Note Routing:** `MapNote.badSector` is a private player classification, distinct from the red unexplored-warp presentation. Default autopilot avoids it only in intermediate nodes; the requested final destination is admitted when the validated route ends there. A final path item alone never establishes approval. Server halts preserve the remaining path for an explicit continue/stop decision, while direct movement uses `DangerSectorWarningModal`.
- **Port Readout Parity:** Sector inspector presentation reads `VisitedSectorData.portClassification` for the player-facing standard-port class/buy-sell action codes such as `BSB`, `SBB`, `SSS`, and `BBS`, while retaining the numeric `portType` in the parsed model for legacy facility/type behavior and fallback display. The same server payload remains available to Flutter; this is a React presentation change only.
- **Map Notes:** Allows commanders to save personal classified notes on sectors with classification tags (`Safe`, `Warning`, `Danger`) via `savemapnote` / `deletemapnote`.
- **Map Note Removal:** The sector inspector exposes `REMOVE NOTE` beside `EDIT NOTE`; it uses `deletemapnote` and removes both the saved note text and its Safe/Warning/Danger classification from the local map immediately after success.

### 8.5 Standard Ports & Dynamic Trading Desk (`src/features/port/`)

- **Docking Lifecycle:** Explicit docking (`dockship`) and disembarkation (`disembarkship`) controls. Docked telemetry and the port screen use the clear `DISENGAGE PORT` label; landed telemetry and the port gate use `LEAVE PLANET` before docking can be requested. A landed port request opens a React `LEAVE PLANET & DOCK` confirmation, then submits the unchanged `dockship` command after a successful departure.
- **Dynamic Trade Desk:** Live commodity trading across Fuel Ore, Organics, and Equipment.
- **Remote Port Reports:** `PortReportModal.tsx` retrieves current server-authoritative port telemetry for a visited sector and renders Flutter-parity market direction, stock/capacity, unit price, active-ship cargo, Class-0 hardware prices, and standard-port liquidity/robbery/owner-profit metrics. The modal reuses the GameShell-preloaded `useMapStore` visited-sector list and does not add starmap behavior.
- **Debounced Server Quotes:** Quantity adjustments debounce `getporttradequote` calls by 250ms, rendering authoritative unit prices, maximum purchase caps, and reduction reasons without client-side price guessing.
- **Idempotent Offer Submission:** Purchases and sales submit `generateEconomicRequestId()` tokens to guarantee single-execution safety.
- **Port Ownership & Construction:** Commanders can purchase eligible unowned standard ports using the authoritative port value. Docked commanders can queue capacity upgrades, with a 20% owner discount; owners can also upgrade Security and Defense at configured costs. Before docking, the approach-telemetry panel reports operational, upgrade, or construction state, Security and Defense levels, docking readiness, and standard-port commodity inventory, capacity, direction, and price. Selling commodities report `EMPTY` at zero stock; buying commodities report `FULL` at capacity, matching the classic client. The docked telemetry banner and `UPGRADE STATUS` metric indicate `UNDER CONSTRUCTION` or `UPGRADING` states. Upgrade status and queue capacity sum the general, Fuel, Organics, and Equipment pending-day fields and round remaining fractional days up, matching the classic client. Owners can withdraw accumulated commissions via the telemetry stats bar.

### 8.6 Stardock, Class 0 Starports & Shipyard (`src/features/port/stardock/`)

```
┌────────────────────────────────────────────────────────────────────────────────────────┐
│                                STARDOCK STARPORT (CLASS 9)                             │
│                                                                                        │
│  ┌─────────────────────────┐  ┌─────────────────────────┐  ┌─────────────────────────┐ │
│  │     UPGRADES PANEL      │  │      SHIPYARD PANEL     │  │     SERVICES PANEL      │ │
│  ├─────────────────────────┤  ├─────────────────────────┤  ├─────────────────────────┤ │
│  │ - Cargo Hold expansions │  │ - Browse Ship Classes   │  │ - Drydock Repairs       │ │
│  │ - Shield Capacitors     │  │ - Purchase New Vessels  │  │ - Vessel Scrapping      │ │
│  │ - Combat Fighters       │  │ - Dynamic Trade-In 50%  │  │ - Bank: Credit transfer │ │
│  │ - Specialty Hardware    │  │ - Mass Ship Transfers   │  │ - Casino: Games & Loans │ │
│  └─────────────────────────┘  └─────────────────────────┘  └─────────────────────────┘ │
└────────────────────────────────────────────────────────────────────────────────────────┘
```

- **Class 0 Starports:** Supports hardware upgrades (holds, shields, fighters) in outer sectors.
- **Class 9 Stardocks:** Comprehensive naval facility supporting upgrades, specialty hardware purchases and sales (`buyinventoryitem` / `sellinventoryitem`; sell price is 50% of the listed item price), shipyard purchases (`buyship`), unpiloted repairs (`repairship`), unpiloted vessel sales (`sellship`), bank operations, casino loans (`takeLoan`, `repayLoan`), casino games (`CasinoView`/`CasinoApi`), bounties, Imperial commission applications through `grantcommission`, and a PvE Contracts shortcut in `PolicePanel.tsx`. The Police HQ application is disabled below 500 alignment, refreshes authoritative player state after success, and preserves server denial reasons. Captains in an escape pod with no other operational ships see an **ESCAPE POD RELIEF** banner and can claim a free Pulse Explorer with 10 holds, fighters, and shields; no trade-in is needed, and the server remains authoritative. Circuit Emporium quantities use Flutter-equivalent ship-class eligibility and inventory caps, aggregate duplicate inventory rows, and clamp the React control to remaining capacity; the server remains authoritative. Ship purchases run client-side price and qualification preflight checks so insufficient credits report the current balance and required price, while Imperial Sovereign attempts identify the commission requirement. Server-authoritative wager caps: Korva $250k, Zygon $250k, Drift $500k, BFS $100k, Procyon $50k, Zetrona $500k total. Client-side limits via `casinoConfig.ts`.
- **Beetleguse Savings Bank (`BankPanel.tsx`):** Full deposit and withdrawal operations via `transactWithBank` API command. Supports:
  - **Deposit / Withdraw:** Transfer a specified amount of credits between ship and bank.
  - **Deposit Max / Withdraw Max:** One-click convenience buttons that transfer the full available balance.
  - **Client-Side Validation:** Buttons are disabled when amounts exceed available balances. Inline error messages display for insufficient ship credits (deposit) or insufficient bank funds (withdraw).
  - **Server-Side Enforcement:** The backend validates Stardock-only access, docked state, and available balances, returning `NOT_ENOUGH_CREDITS` when validation fails. After a successful transaction, `usePlayerStore.load()` refreshes the player data to reflect updated credit balances.
- **First Flight Integration:** Upgrading holds, shields, fighters, or equipment at Stardock satisfies and advances Part 5 of the First Flight tutorial.

### 8.7 Special Ports: Void Market, Repo Depot & Artifact Exchange (`src/features/port/special/`)

1. **Void Market (`VoidMarketView.tsx` — Port Type 6):**
   - Accessible only to commanders with **$\text{Alignment} \le -100$**.
   - Browse player cargo listings, purchase black market items, list items into escrow (`voidmarketcreatelisting`), collect accumulated sales payouts (`voidmarketcollectpayouts` minus 15% broker fee), and post anonymous rumors to the Tip Board (`voidmarketleavetip`).
2. **Lenny's Repo Depot (`RepoDepotView.tsx` — Port Type 4):**
   - Browse repossessed equipment and commodities sold at a **25% discount**.
   - Validates vessel hold capacity and credits before executing authoritative purchase commands (`buyrepoitem`).
3. **Artifact Exchange (`ArtifactExchangeView.tsx` — Port Type 5):**
   - Liquidate discovered ancient artifacts for high credit payouts (`sellartifact`).
   - **Destruction Recovery Escrow:** Reclaim lost artifacts and crew officers preserved during ship destruction within a 7-day window (`purchaseitemrecovery`).

### 8.8 Planetary Exploration, Telemetry & Landings (`src/components/game/planet/`)

- **Multiple Planet Support:** When multiple planets inhabit a sector, an A–Z planet switcher header is rendered by visible planet name; each entry shows the clean name above the class-first readable type so commanders can identify a world without opening it. The selected type line uses the primary-text contrast needed on the active button.
- **Landing Protocol:** Centralized landing checks warn commanders about hostile planetary defenses, novice pilots ($< \text{Level } 5$), or lack of a Planet Scanner.
- **Scanner & Surface Telemetry:** Orbiting ships equipped with Planet Scanners reveal full telemetry (Citadel level, defensive fighters, planetary shields). The client properly calculates and aggregates detailed colonist population categories (Fuel, Organics, Equipment, Unassigned). Landed vessels gain access to detailed production forecasts.
- **Tabbed Interface Integration:** The planet screen is organized into discrete tabs to manage complex functionality:
  - **Overview:** General planet stats, colonization details, and direct Ship ↔ Planet commodity transfers (overhauled with a unified fast-transfer grid, explicit amount fields, and double-arrow all-available controls).
  - **Production:** Dedicated interfaces for moving unassigned colonists between the ship and planet, then assigning them to specific production lines (Fuel, Organics, Equipment) using fast-assignment controls. Fighter Assembly displays the class fig factors and server-compatible colonist estimate, requires Citadel Level 2, and makes clear that fighter assembly does not consume Fuel Ore, Organics, or Equipment.
  - **Administration:** Territory controls allowing players and corporations to claim or abandon planetary sovereignty (presented via clean, vertically-stacked action cards). Claim modes are serialized as the integer flags required by the server, reflected immediately after acceptance across the administration and planet banner, and then reconciled with refreshed authoritative planet data. Citadel construction is offered only to the personal owner or owning corporation and maps server rejection codes to actionable player-facing explanations. Citadel rushes require confirmation that states the target level's server-defined credit charge, one-day advancement, and projected active-ship balance.
  - **Citadel:** Citadel construction, upgrades, rushing, and password-protected vault access (now featuring an inline passcode input and a side-by-side level comparison with native build requirement checking). Personal owners and corporation CEOs receive direct access without an Enter button; other players only see the access form when a passcode protects the Citadel.
  - **Defenses:** Gated by Citadel level and restricted to the personal owner or corporation CEO (tooltips explain requirements when disabled). The Combat Computer is described and labeled as an aggression level: 0% remains fully defensive, while higher values commit more fighters to attacks on ships entering the sector. Ion Cannon modes (Level 3+) and remote Fighter Beacon Deployment (Level 4+) retain their existing level gates.
  - **Advanced:** High-risk operations including Worm Drive planetary relocation and Red Matter Device deployment (utilizing consistent vertically-stacked action layouts). Trade-agreement controls can activate/deactivate the agreement and edit export limits and purchase-proceeds allocations; percentages are capped at 100% combined, unsupported port commodities are disabled, and activation is unavailable without a co-located port. React sends percentage allocations through the optional `PCT:` marker on the legacy command, while Flutter's unmarked relative weights remain unchanged. The same panel can temporarily suspend or reactivate a permanent Medical Officer population-control effect. Planetary Worm Drive controls are not exposed until the authoritative planet state reports the required Level 4 Citadel, and the store independently rejects lower-level relocation attempts.
  - **Citadel Session State:** `inCitadelOnCurrentPlanet` is intentionally omitted from refreshed server player JSON. `usePlayerStore.load` preserves the local flag only when the same active ship remains landed on the same planet, preventing transfers and other refreshes from ejecting the UI while allowing launches, docking, and planet changes to clear access.
  - **Citadel Treasury Transfers:** The shared MAX control selects enough to exhaust either possible source; the server safely caps settlement to the selected direction's available balance. Because Citadel presence is temporary server state, the React store re-establishes access immediately before owner defense and treasury mutations when needed.
- **Orbital Launch:** `launchship` leaves the planetary surface and places the vessel back in sector space. React labels the action `LEAVE PLANET` because it returns the cockpit to Sector view rather than promising a separate orbit-overview navigation. A landed docking attempt uses the `LEAVE PLANET & DOCK` confirmation.
- **Planet Stored Inventory:** Overview ship↔planet inventory transfers use the same category order, friendly crew/artifact labels, and player-facing alphabetical sorting as ship transfers. Hull-bound systems remain excluded; only the existing `transferinventorybetweenshipandplanet` command is used.

### 8.9 Fleet Management, Ship Operations & Tactical Deployments (`src/features/ship/`)

- **Vessel Profile (`ShipStatsModal.tsx`):** Detailed telemetry combining live ship values with `ShipClass` caps and `YES`/`NO`/`EQUIPPED` capability badges.
- **Scanned Inventory & Voltaic Stone:** A successful ship scan—or carrying the Voltaic Stone relic (`artifactVoltaicStone`) aboard the player's active ship—automatically reveals the target vessel's fighters, shields, cargo holds, and stored inventory in Ship Contact; unscanned vessels without the artifact mask tactical telemetry with 'UNKNOWN'. Visible inventory is grouped into Hardware, Crew Roster, Alien Artifacts, Trade Goods, and Miscellaneous Cargo, with player-facing alphabetical ordering within each group.
- **Alien Commerce in Ship Contact:** Contacting an alien vessel renders a TRADE button in the action row. Opening Alien Commerce allows captains to purchase species trade goods for $10,000 via `buyshipinventoryitem` and `alienTradeGoodPurchased` (when in stock), and sell sought commodities carried in cargo for $25,000 each via `sellshipinventoryitem`. Transactions prompt confirmation and establish trade alliance standing with that species.
- **Ship Boarding (`BoardingModal.tsx`):** Transfer active command to co-located unpiloted vessels with Flutter-parity authorized owner workflows. When a commander boards a corporate hull belonging to their corporation or their own personal vessel, no access code prompt is shown. The primary `BOARD` action preserves the existing ownership and ship password without clearing it. An explicit secondary choice (`CLAIM PERSONAL` for corporate hulls or `CLAIM CORPORATE` for personal hulls) permits changing claim type and clears the ship password upon transfer. For unowned or outside vessels, the modal presents the `CLAIM AS` selector and prompts for the access code if the vessel is protected and not disabled. Corporate ship password mutations remain restricted to the corporation CEO, and non-CEO ownership changes on corporate hulls trigger the CEO approval pipeline (`SHIP_OWNERSHIP_APPROVAL_REQUIRED|[ApprovalID]`).
- **Towing Operations (`TowingModal.tsx`):** Engage tractor beams to tow co-located ships through warp conduits, including piloted targets as permitted by the current server command, with support for breaking or releasing tows. Members of the target vessel's owning corporation and personal hull owners bypass access code requirements on both client and server; password entry is only requested when towing an outside vessel that is protected and not disabled.
- **Inventory & Cargo Transfers (`TransferModal.tsx`):** Transfer credits, commodities, fighters, shields, and movable inventory items between co-located vessels. The picker groups rows as **Credits**, **Fighters & Shields**, **Crew**, **Artifacts**, **Commodities**, trade goods, and portable equipment; crew rows show the function first with the crew name in parentheses. The picker uses player-facing sorted names, explicit category markers, `SEND`/`RECEIVE` tabs, compact selectable rows, and a selected-item detail/amount panel; hull-bound systems such as escape pods and scanners are excluded. Includes the **"ALL CONTENTS" Mass Transfer** workflow (`transferWorkflow.ts`), which plans commodity capacity first and moves credits last.
- **Co-located Transfer Rules:** `shipAvailability.ts` and the server require matching sector, port, and planet IDs. The transfer modal supports both directions, including transfers to or from ships docked at the same port or landed on the same planet.
- **Tactical Deployments (`useDeploymentStore.ts`):** Deploy or recover personal and corporate defensive, toll, and offensive fighters, sentry and tracking mines, and marker beacons. The client prevents deploying a second marker beacon in a sector, while the server enforces the same rule with `BEACONALREADYDEPLOYED`. The "Remove Attached Tracker" button disables when `trackerAttached` is false. Deploy buttons disable in Federation/safe-zone space and when the player has zero of that item.
- **Cargo Jettison (`CargoJettisonModal.tsx`):** Discard cargo into deep space with alignment penalty warnings for releasing colonists.
- **Ship Ops (`ShipOpsView.tsx`):** Ship Ops is organized into **Inventory** and **Security** tabs. Inventory renders categorized inventory (Hardware, Crew, Artifacts, Misc Cargo) with client-side deduplication by `inventoryID`; the Celestial Compass action remains in Inventory. Security shows protected/unprotected status and lets a personal owner or the corporation CEO set, change, or clear the current ship password through `setshippassword`, hashing new codes with the legacy SHA-1(password + player ID) format. Alien trade goods display human-readable names (e.g. "Nyx Trade Goods"). Crew members show species as a styled uppercase tag below their description. Item names are formatted via `formatItemDetails()` which parses the pipe-delimited `itemDetails` field, presenting crew in `Role (Name)` format and stripping redundant "Artifact" prefixes from relic friendly names.

### 8.10 Combat, Raids & Hostile Encounters (`src/api/combatApi.ts`)

- **Initiation:** Attack commands process through the generic `/server/Command` pipeline, yielding result text payloads.
- **Legacy Combat Reports:** The React client correctly handles complex, multi-part combat resolution by parsing the legacy `___TW___` protocol delimiter. The parser extracts rich telemetry (including Attack Strengths, Sector, and Hull IDs) from the raw text payloads to render a dynamic, full-bleed `BattleReportModal` with clamped Power Bars and tactical readouts. The outcome banner is kept in its own non-shrinking region, the tactical transcript opens visibly in the scroll area, and Continue dismisses the report by default (or invokes a supplied continuation handler) while Close remains an explicit dismissal action. When the server's pilot result conflicts with an explicit `IS DISABLED` hull line, the transcript controls the hull card presentation so a successful capture is shown as `CAPTURED · DISABLED`; the SAR result remains authoritative for pilot outcome and Flutter protocol behavior is unchanged. Manual ship targets remain associated with the report until it closes so disabled targets can be boarded. If telemetry is malformed or uses an unknown report phrase, the modal remains open with a fallback summary and the original server result instead of degrading to a transient notice. Raw technical details are restricted to admin users. This powers all standard battle reporting and Bloom Missile detonation responses.
- **Ship Attack Quantity Entry:** The ship attack dialog offers a synchronized slider, exact numeric input, and calculator-style keypad. Values are clamped between a minimum of 1 fighter and the legal fighter maximum (the MIN button sets 1 fighter), and the ATTACK action remains disabled until at least one fighter is selected; RAID does not require a fighter quantity.
- **Live Ambush (NPC):** Described in 8.3; interrupts standard UI flow for defensive interaction.
- **Normalized Battle Reports:** All combat results are transformed into a standardized `BattleReportViewModel` (`battleReport.ts`), rendered via `BattleReportModal.tsx` detailing shield damage, fighter losses, hull structural damage, salvage ownership transfers, and escape pod ejections.
- **Automatic NPC Encounters:** Server-initiated hostile attacks (from the `ScheduleHostileEncounter` flow) are received as `hostileattack` messages and processed by `useCombatStore.processAutomaticEncounter()`, which parses the `ShipActionResult` payload and opens `BattleReportModal.tsx`. After combat, `usePlayerStore` and `useSectorStore` are refreshed to reflect updated ship state, destroyed hulls, and NavHaz increases.
- **Ship Raids:** Outlaw raid mechanics with 5-minute per-target cooldowns and 2-sector defender evasions on failed attempts. Raid outcomes (such as items stolen) are dynamically parsed from legacy strings and highlighted in the `BattleReportModal`. Non-combat system messages like raid cooldowns are intelligently filtered and rendered as corner notices to prevent modal disruption.
- **Location-Safe Combat:** `combatAvailability.ts` hides attack actions for docked ships, permits open-space combat only between two open-space ships, and permits planet combat only for same-planet surface ships outside citadels. The First Flight Training Drone is explicitly exempt from the safe-zone attack presentation so Part 4 remains actionable in Sector 12, matching Flutter. The backend enforces the same rules for attacks and raids; planet conquest evicts hostile landed ships to orbit.
- **Special Ship Presentation:** `shipPresentation.ts` centralizes special vessel imagery and identity. The `trainingdrone` class (and legacy malfunctioning-drone marker) uses the available Galactic Marauder artwork, is labeled `TUTORIAL TARGET` in the sector grid/contact view, and retains a parsed `originalOwnerName` for parity with Flutter's target detection.

### 8.11 Quest Hub & First Flight Tutorial Campaign (`src/features/quests/`)

- **Server Authority:** Quest definitions, assignment, completion, and rewards remain server-managed. React uses `assignnewquest`, `acceptquest`, `evaluatequests`, and `rewardquest` without duplicating server completion rules.
- **Startup Offer:** `FirstFlightQuestOffer.tsx` idempotently reconciles the player's First Flight chain and presents pending tutorial parts from the persistent `GameShell`, independent of the Quests route. It recovers players whose React session never received `tutorialpart1` and does not restart an existing or claimed chain.
- **State Interception:** Movement resolves authoritative player state and invokes quest evaluation so the Sector 1–10 objective completes without requiring the Quests screen to be opened. Other action hooks continue to refresh quest rows after server-side progress updates.
- **First Flight Campaign (Dockmaster Jax):**
  1. *Part 1 (Shakedown Run):* Intercepted upon visiting sectors 1–10.
  2. *Part 2 (Hauler):* Intercepted upon selling $\ge 10$ Organics at Jax's Outpost (Sector 14).
  3. *Part 3 (Scanner):* Intercepted upon scanning and retrieving Jax's Cargo Cache.
  4. *Part 4 (Defender):* Intercepted upon destroying the Sector 12 Training Drone.
  5. *Part 5 (Upgrades):* Intercepted upon purchasing any hold, shield, fighter, or equipment upgrade at Stardock.
- **Reward Claiming:** Claimable rewards are highlighted in the UI and redeemed via the server's structured reward response. After a successful First Flight claim, React assigns and presents the next tutorial part; Part 5 ends with the completed campaign. Claimed quests (`questData == 'claimed'`) are automatically filtered into completed archives. Reward items and commodities are parsed into friendly player-facing names (e.g., `1 Bloom Missile`, `1 Gravity Scanner`, `300 Credits`) via `getQuestRewardView`. Server responses such as `MAXITEMSREACHED`, `NOROOM`, and `INVALIDITEMFORCLASS` remain failed claims, show a visible capacity/compatibility notice, and leave the button available for retry.
- **Interactive UI Guided Tour:** A bubble-pointer UI overlay (`TutorialOverlay.tsx`) guides new players through the core UI elements (Sector Overview, Warp Conduits, Ports, Ship Telemetry, Commands, Starmap, and Communications). It triggers automatically when a player first joins a galaxy (`useTutorialStore`), tracking completion state locally so it only shows once. It can be manually re-launched at any time via the `? TOUR` button in the `GameHeader`.
  - **Auto-Synced Routing:** The tutorial overlay is fully aware of game routes. As users step through the tutorial, `SectorScreen.tsx` automatically intercepts `currentStep.route` changes and synchronizes the active view (e.g., flipping the player seamlessly into the `map` view to demonstrate Starmap navigation before returning to the `sector` view).

### 8.12 Communications Console: Mail, Hails, Radio & News Feed (`src/features/communications/`)

```
┌────────────────────────────────────────────────────────────────────────────────────────┐
│                                COMMUNICATIONS CONSOLE                                  │
│                                                                                        │
│  ┌──────────────────────┐  ┌──────────────────────┐  ┌──────────────────────────────┐  │
│  │    SUBSPACE MAIL     │  │     ACTIVE HAILS     │  │        SUBSPACE RADIO        │  │
│  ├──────────────────────┤  ├──────────────────────┤  ├──────────────────────────────┤  │
│  │ - Inbox & Sent mail  │  │ - Live ship hails    │  │ - Galaxy Global Broadcast    │  │
│  │ - Compose & Reply    │  │ - Bounded history    │  │ - Direct Private Frequency   │  │
│  │ - Read/Unread status │  │ - Alien Scrambler    │  │ - Bounded message log        │  │
│  │ - Delete message     │  │ - AI NPC dialogue    │  │ - Quick Reply shortcuts      │  │
│  └──────────────────────┘  └──────────────────────┘  └──────────────────────────────┘  │
│  ┌──────────────────────────────────────────────────────────────────────────────────┐  │
│  │ NEWS FEED: Galaxy logbook with MY LOGS / ALL LOGS and 1/3/7 day range filters    │  │
│  └──────────────────────────────────────────────────────────────────────────────────┘  │
└────────────────────────────────────────────────────────────────────────────────────────┘
```

The Communications console also exposes a **Personal News** tab beside the public News Feed. It is a read-only 7/15/30-day archive of the authenticated commander's private return-news records.

1. **Subspace Mail (`MailboxView.tsx` & `MailComposer.tsx`):** Full asynchronous messaging with **INBOX** and **SENT** tabs (defaulting to INBOX), message reading, compose modal, subject `RE:` normalization, message deletion, and unread badging. `GameShell` starts a 30-second mailbox monitor that loads the persisted inbox immediately on login and periodically afterward, announcing unread mail at login and count increases discovered during polling. The existing `getplayermessages` monitor handles immediate `newemail` notices; both paths update the shared unread count. Compose loads the galaxy commander directory and shows all other players in a case-insensitive type-to-filter recipient picker, while still allowing free-form entry if the directory is unavailable. Sent messages display the recipient name; message detail view shows both From and To fields.
2. **Active Ship Hails (`HailConversation.tsx`):** Real-time ship-to-ship and NPC communication. Transcripts are bounded to 50 messages per contact across 20 recent contacts. Incoming replies for inactive conversations show an incoming-hail notice and modal; name-only payloads that cannot be uniquely attributed are discarded. Includes alien language scrambling (with automatic translation when a Communications Officer, Mind Melder, or matching species crew is aboard).
3. **Subspace Radio (`RadioView.tsx`):** Galaxy-wide Global channel and encrypted Direct Private channels for instant communication with co-commanders.
4. **News Feed (`NewsFeedView.tsx`):** Galaxy-wide event logbook accessible from the Communications console. Calls the backend `searchgalaxylog` API via `postCommand`. Supports two display modes — **MY LOGS** (shows only events involving the current player) and **ALL LOGS** (all non-personal galaxy-wide events). Configurable time range filter of **1, 3, or 7 days**. Filter buttons use `SectorumButton` (variants `primary`/`ghost`) for consistent active/inactive styling. Messages are decoded via `strongUnescape()` to handle the backend's `S__XX__E` ASCII encoding. Log entries are displayed in a height-constrained scrollable container with alternating blue/red row colors, matching the Flutter client's logbook presentation. Excluded login/join spam messages are filtered client-side using the same fragment list as the Flutter and backend implementations.
5. **Personal News (`PersonalNewsView.tsx`):** Private archive of the current commander's `ShowAtLogin` GalaxyLog records. Calls `getPersonalNews`, which uses the authenticated server session and the `PersonalNews` search type; it never marks records viewed. The React tab offers **7, 15, or 30 day** ranges, sorts newest first, and is capped by the server's 30-day retention policy. This archive is additive to the return modal and does not change Flutter behavior.
6. **Starport Tavern Wall (`TavernWallView.tsx`):** Localized message board attached to starports. Accessible only from the Stardock/port facility tabs when docked at a port with a tavern. Not shown in the Communications console tabs (replaced by News Feed). Tavern posts appear in galaxy news as anonymous “Someone posted” entries. Stardock also renders The Rebel Android's daily `Port.mercs` roster with portraits, role descriptions, one-hire-per-day validation, and the existing `buyinventoryitem` crew contract.

### 8.13 AI NPC Chat Architecture

- **Server-Side Generation Only:** React never invokes LLM APIs directly and holds zero API keys. All hails are dispatched via standard `sendhail`.
- **Asynchronous Delivery:** Accepted hails enter an asynchronous waiting state in `useCommunicationsStore`.
- **Timeout & Error Safety:** If an AI reply does not arrive within **25 seconds**, the waiting state releases cleanly without fabricating a fake message. Explicit admission error codes (`AI_HAIL_UNAVAILABLE`, `AI_HAIL_RATE_LIMITED`, `AI_HAIL_BUSY`) immediately release the waiting state and display a neutral status notice.
- **Captured Hull Exclusion:** Hailing captured NPC hulls is routed through standard player messaging because the vessel is now owned by a human commander.

### 8.14 Corporations, Rosters & Leadership (`src/components/game/corporation/` & `useCorporationStore.ts`)

- **Corporation Dashboard:** The My Corporation view separates Management, Planets, Mines, and Fighters into tabs. Management contains the roster and leadership actions; asset tabs load authoritative corporation planets plus corporate mine/fighter deployments, grouped by sector and deployment type.
- **Directory & Recruitment:** Browse all active corporations in the galaxy, review member rosters, and mail corporate CEOs directly.
- **CEO Management:** Create corporations (`formcorporation`), invite commanders, transfer leadership, expel non-CEO roster members with confirmation, and disband the corporation. Member expulsion reuses the server-authorized `leavecorporation` command with the target player ID.
- **Corporate Logos & Commander Avatars:** Render approved corporate logos dynamically across UI tiles using `CorporationLogo.tsx`. Member rosters (`MemberList.tsx`) render custom commander portraits with `CommanderPicture.tsx`, using lightweight server metadata (`hasCustomPlayerPicture` and revision caching) with automatic fallback to default `crewcaptain.png` commander artwork.
- **Asset Commands:** `getcorporationplanets` supplies corporation-owned worlds, while `getcorpfightersandmines` supplies sector items for the active corporation. The React store normalizes the latter's legacy PascalCase result before presentation. Server-generated Caprica markers (`itemKey=custom`, `itemData=caprica`) are rendered as `QUEST ITEM` entries with tablet/map-fragment labels and use a quest-specific information dialog instead of the generic recovery dialog; once the Caprica quest is finished or Caprica has been discovered, clue markers are automatically hidden from sector entity grids and scanner displays.
- **Planet Registry Details:** Personal and corporation planet tables resolve class metadata to labels such as `Earth Like (M)` and show each planet's defensive fighter count. Corporation planet tables support clickable sorting by sector, name, type, fighters, Citadel level, and treasury; name is the default, while sector sorting provides a harvest-friendly grouping. The active PLANET tab keeps the class key out of the planet name, and the selector presents the type as `(M) Earth Like`.
- **Ship Ownership Approval Queue:** `getshipownershipapprovals` loads pending and recent requests for the requester or owning CEO. `ShipOwnershipApprovals.tsx` exposes CEO APPROVE/REJECT actions and requester CANCEL REQUEST, while `messageStore.ts` handles `shipownershipapproval` notifications and refreshes the queue after a decision.

### 8.15 Recent Activity & News Log Presentation (`src/features/activity/`)

- **Backend Side-Effect Model:** Gameplay actions trigger server-side `AddGalaxyLogEntry` logging.
- **Galaxy Entry Parity:** React calls `playerlaunchedgalaxy` when entering a joined galaxy, just as Flutter does. The server records that arrival as a non-personal public news item. React calls `playerleftgalaxy` when returning to galaxy selection or logging out so active-player presence is removed; that command is presence cleanup only and does not create a public “left” news item.
- **Public Feed Scope:** `RecentActivityPanel` loads `getgalaxylogmessages` with the public `(galaxyID=0, playerID=0)` query, which returns non-personal activity from the server's recent window. React deduplicates and sorts the response but does not remove the current commander's entries. The login screen refreshes it every 30 seconds and resets it on logout so the next session fetches current activity.
- **Regex Presentation Classifier (`activityPresentation.ts`):** Parses unformatted server news logs into structured display items with semantic icons and color-coded tags:
  - **Galaxy Director Events:** Market advisories use a market-trend icon and the tooltip “Galaxy Director: Market Price Event”; exploration dispatches use a radar icon and the tooltip “Galaxy Director: New Discovery”.
  - Combat action terms are matched as whole words and their common verb forms, so names such as “Astrafire” do not produce false Combat labels.
  - **Travel & Discovery:** Warp jumps, Caprica discovery, homeworld first contact, and generated entry narration such as ships rising from stellar dust or descending from the outer rim.
  - **Combat & Raids:** Ship-to-ship combat, raid attacks, base assaults, PvE threat-objective clears, and Quantum Key credit theft, presented with the `crosshair` icon.
  - **Destruction & Pods:** Ship explosions, escape pod ejections, planet obliterations.
  - **Economy & Ports:** Artifact sales, Void Market listings, port purchases.
  - **Casinos & Gambling:** Casino game outcomes.
  - **Corporations:** Corporation founding, CEO transfers, mergers.

### 8.16 Admin Debug Menu & Privileged Operations (`src/features/admin/`)

The React client includes a full admin debug menu mirroring the Flutter client's debug menu, available exclusively to privileged administrators.

**Security Architecture (Double-Gated):**
1. **Client-Side Gate:** The `⚙ DEBUG` button in `GameHeader.tsx` only renders when `user.isAdmin === true` AND `user.loginID` is `chuck` or `mike` (case-insensitive). Computed in `GameShell.tsx` from `useSessionStore`.
2. **Server-Side Gate:** The backend `eadmc` endpoint calls `IsPrivilegedAdmin(user)` which independently validates `user.isAdmin && (loginID == "chuck" || loginID == "mike")`. Even if the UI were to leak, all commands would return `FAILURE`.

**Debug Commands Available (`AdminDebugModal.tsx`):**

| Category | Commands | Description |
|---|---|---|
| **Resources** | Give Credits, Give XPs, Give/Take Alignment, Give Turns, Give Fuel/Ore/Equip, Give Colonists, Give Figs/Shields/Holds, Give Equipment, Give Weapons, Give All Crew, Give Inventory Item | Grants resources to the current ship/player for testing |
| **Admin** | Jump to Sector #, Add NPC Ship (Alien/Police/Pirate), Check Exturn, Run Exturn, Add NavHaz, Map Sectors 1-10, Map Galaxy, Add Citadel Level, Create Dis-Ship, Create Planet (class picker), Fill Planet | Sector manipulation and server management tools |
| **Super Admin** | Make God, Do Housekeeping, Assume Player | Full resource max-out, server maintenance, and player identity assumption |

- **API Integration (`adminApi.ts`):** All debug commands route through the `eadmc` backend command type. `mapsectors1-10` records sectors 1–10 as visited, while `mapgalaxy` records every numbered sector through the galaxy's configured `numberOfSectors`. Specialized endpoints include `placeship` (Jump to Sector), `apl` (Assume Player), and `checkexturn`.
- **Assume Player:** Calls the privileged `apl` backend command with a login ID. The server creates an isolated session for the selected player and returns `sessionGUID___TW___userID___TW___playerID`; no process-global assumed-user state is retained.
- **Assumed Privileges:** The client preserves no elevated privilege flag for an assumed player. Authorization remains determined entirely by the server session.
- **Tooltips:** Every debug button has a descriptive hover tooltip explaining what it does.
- **Exturn Log Viewer:** The Check Exturn command retrieves the most recent exturn processing log and displays it in a scrollable `<pre>` container within the modal.

### 8.17 Outer Rim Telemetry HUD & Regional Starmap Navigation (`src/features/map/OuterRimHUD.tsx`)

When a commander enters an Outer Rim region through an Ancient Gateway, the client activates regional exploration mode:
- **Outer Rim HUD (`OuterRimHUD.tsx`, `OuterRimHUD.css`):** An ambient tactical telemetry HUD mounted over the cockpit and Starmap. Displays the active region name, instability status, local sector coordinates, gateway passage count, a quick-action **SURVEY CURRENT SECTOR** button, and an **EXIT THROUGH GATEWAY** return control when positioned at the region's entry sector.
- **Starmap Regional Mode (`starmapLayout.ts`, `starmapRenderer.ts`):** `useMapStore` tracks `mode: 'Core' | 'OuterRim'`. When in Outer Rim mode, the PixiJS renderer projects local sector cards (sectors 1..N) along validated `OuterRimWarp` links. Unsurveyed sectors display outbound warp conduits while masking local hazard ratings and hidden anomalies.
- **Sector Inspector Telemetry (`SectorInspector.tsx`):** In Outer Rim sectors, the inspector displays regional survey tiers (0 = Unsurveyed, 1 = Surveyed, 2 = Analyzed), spectrographic scanner triggers, and discovered anomaly targets.
- **API Transport (`src/api/outerRimApi.ts`):** Dispatches `getouterrimregion`, `getouterrimmap`, `getouterrimsector`, `traversegateway`, `moveouterrimship`, and `surveyouterrimsector`.

### 8.18 Research Console & Technology Progression (`src/features/research/ResearchConsole.tsx`)

Version 2.4.0 introduces the **Research Console**, accessible from the primary cockpit navigation (`GameNav.tsx`):
- **Console Interface (`ResearchConsole.tsx`, `ResearchConsole.css`):** Displays available, active, and completed projects with their server-provided requirements and progress.
- **Progress Tracking:** Progress rows show server-verified requirement counts, including distinct Outer Rim sectors surveyed.
- **Outer Rim Survey Protocol:** The foundational research project seeded in 2.4.0, requiring 5 Outer Rim sector surveys to complete.
- **State & Store Integration (`src/state/stores.ts`):** Managed by `useResearchStore`, fetching authoritative project definitions and commander progress via `getresearchdashboard` and starting projects via `startresearchproject` in `src/api/researchApi.ts`.

### 8.19 Galaxy Pulse Observatory & Returning Commander Telemetry (`src/features/activity/GalaxyPulsePanel.tsx`)

The Galaxy Pulse observatory translates AI Galaxy Director developments into tangible in-universe signals:
- **Observatory Feed (`GalaxyPulsePanel.tsx`, `GalaxyPulseModal.tsx`):** Available via the header "GALAXY PULSE" beacon button and within the Communications Console. Categorizes dispatches into All Signals, Major Crises, Cooperative Directives, Local Operations, and Rumors.
- **Cooperative Directives:** Visualizes community goals (commodity delivery, sector surveys, anomaly investigations) with live progress bars and personal contribution telemetry.
- **"While You Were Away" Telemetry (`LoginEventsModal.tsx`):** Preserves connection windows (`previousConnectionUtc` to `lastConnectionUtc`) to generate an intelligence briefing summarizing galactic events that transpired while the commander was offline.

---

## 9. Shared Ownership Model & Cross-Cutting Helpers

To ensure absolute consistency across fleet displays, starmaps, boarding modals, transfers, and tactical deployments, ownership logic is centralized in `src/features/ship/shipOwnership.ts`:

```typescript
// Canonical Ownership Classification
isShipPersonallyOwned(ship, playerID)      // ship.owningPlayerID === playerID && !ship.owningCorporationID
isShipCorporationOwned(ship, corpID)       // ship.owningCorporationID === corpID && corpID > 0
isShipEffectiveOwned(ship, playerID, corp) // isPersonallyOwned || isCorporationOwned
isShipCapturedNpcHull(ship)                // ship.owningPlayerIsNpc === false && original NPC metadata preserved
getShipOwnershipLabel(ship, player, corp)  // "PERSONAL" | "CORPORATE" | "CAPTURED" | "HOSTILE"
```

### Item & Inventory Formatting Helpers (`src/utils/formatters.ts`, `src/features/ship/transfer/transferWorkflow.ts`)

- **`formatEntityKey(rawKey: string): string`**: Converts internal keys (e.g. `artifactFortunesBeacon`, `crewCaptain`, `itemFuel`) to clean presentation names. Strips camelCase prefixes (`artifact`, `crew`, `item`), splits camelCase, and strips any redundant `"Artifact "` prefix.
- **`formatItemDetails(itemDetails?: string): { name: string; description: string; type: string }`**: Parses server pipe-delimited records (`itemType|itemName|role|description` or legacy `name|description`). Formats crew members as `Role (Name)` (falling back to `Role` when no name is provided or matches the role) and strips redundant `"Artifact "` prefixes from artifact names.
- **`getTransferItemPresentation(item: StoredShipInventoryItem): { displayName: string; category: string; description: string }`**: Derives uniform display labels and categories for ship and planet transfers, ensuring artifacts display cleanly without duplicate "Artifact" prefixes and crew rows show `Role (Name)`.
- **`groupTransferableItems(items: InventoryItem[]): TransferItemGroup[]`**: Applies the canonical ship-transfer category order and player-facing name sort to any eligible inventory list, including the landed planet inventory picker.
- **`getFighterProductionBreakdown(planet, planetClass)`**: Mirrors server/Flutter fig-factor contributions and the combined fighter cap for React production and telemetry displays; it does not read or mutate commodity inventories.

---

## 10. Live Real-Time Message Monitor

`useMessageStore.ts` maintains an adaptive background polling loop (every 4–8 seconds) calling `getplayermessages`:

| Message / Event Key | Triggering Event | Client Reaction & State Synchronization |
|---|---|---|
| `newhailmessage` | Incoming player/NPC hail or AI reply | Routes message into `useCommunicationsStore` active transcript. |
| `newemail` | Subspace mail received | Increments unread mail counter and emits alert notice. |
| `moveship` / `addship` / `removeship` | Fleet movement into/out of sector | Authoritatively reloads `useSectorStore` if in the affected sector; `moveship` emits arrival/departure notices for visible ships. |
| `moveship` response | Ion-cannon or tractor-beam defense report | Emits a dedicated danger notice containing the authoritative defense report, including movement termination when a tractor beam holds the ship. |
| `shipchanged` | Ship ownership or state modified | Reloads `useSectorStore` and `usePlayerStore`. |
| `sectorchanged` | Sector item deployed/recovered | Reloads `useSectorStore`. |
| `planetownershipchanged` | Planet captured, abandoned, or otherwise changes owner | Shows a planet-ownership notice and reloads `useSectorStore` for commanders in the sector. |
| `planetexplodes` | Red Matter detonation or other server-broadcast planet destruction | Shows the server destruction text and reloads `useSectorStore` for commanders in the affected sector. |
| `hostilewarning` | NPC locks weapons (pre-attack) | Dispatches `danger` countdown notice via `useNoticeStore` alerting the commander to flee or dock within ~5 seconds. |
| `hostileattack` | Asynchronous NPC ambush executed | Decodes the strongly escaped payload, parses the combat report via `useCombatStore.processAutomaticEncounter()`, and opens `BattleReportModal.tsx`. Refreshes player and sector state. |
| `shipownershipapproval` | Corporate ship ownership request or decision | Displays an approval-status notice and reloads the Corporation → Management approval queue. The payload data is `ApprovalID|Status`. |
| `turntickcompleted` | Periodic turn tick finished | Reloads `usePlayerStore` (updating `turnsLeft`) and displays a success notice with the server's message (e.g. "Turn tick: +75 turns."). |
| `exturncompleted` | Scheduled exturn finished | Reloads both `usePlayerStore` and `useSectorStore` (ports, planets, NPC positions may have changed during the exturn) and displays an info notice. |

---

## 11. Design System & Shared UI Primitives

All reusable UI components live under `src/components/ui/`, styled with vanilla CSS tokens (`src/styles/` and `src/styles.css`):

```
┌────────────────────────────────────────────────────────────────────────────────────────┐
│                                 SHARED UI PRIMITIVES                                   │
│                                                                                        │
│  ┌──────────────────────┐  ┌──────────────────────┐  ┌──────────────────────────────┐  │
│  │    SectorumButton    │  │    SectorumModal     │  │        SectorumBadge         │  │
│  │ (Primary, Danger...) │  │ (Body Portal, ESC)   │  │ (Status, Tone, Monospace)    │  │
│  ├──────────────────────┤  ├──────────────────────┤  ├──────────────────────────────┤  │
│  │     SectorumTabs     │  │    SectorumPanel     │  │        SectorumCard          │  │
│  │ (Nav, Facility Tabs) │  │ (Sci-Fi Border Deck) │  │ (Interactive Entity Card)    │  │
│  ├──────────────────────┤  ├──────────────────────┤  ├──────────────────────────────┤  │
│  │   SectorumProgress   │  │     SectorumStat     │  │       SectorumStatus         │  │
│  │ (Gauges, Vitals)     │  │ (Key-Value Pair)     │  │ (Online, Hostile, Docked)    │  │
│  └──────────────────────┘  └──────────────────────┘  └──────────────────────────────┘  │
└────────────────────────────────────────────────────────────────────────────────────────┘
```

- **Portal Modals (`SectorumModal.tsx`):** Mounts directly to `document.body` to prevent blur clipping from sidebar containers. Handles backdrop clicks and `Escape` key dismissal.
- **Design Tokens:** CSS variables define colors (`--sectorum-cyan`, `--sectorum-gold`, `--sectorum-red`, `--sectorum-surface-dark`), typography (`--sectorum-font-mono`, `--sectorum-font-display`), and border accents.
- **State Treatment:** `SectorumButton` primary actions and active `SectorumTabs` use the bright cyan treatment; `ghost` buttons remain visibly outlined; disabled buttons, text inputs, progress gauges, and port capacity meters retain readable borders and contrast so their state is not lost against the cockpit surface. Pill tabs are used where a two-way mode selection needs a clear Send/Receive affordance.

### 11.1 Visual Themes & Token Architecture (`src/styles/themes.css`)

Sectorum uses a centralized CSS custom property theming system declared via `[data-theme="..."]` attributes on the root document:
- **Canonical Default (`dark_electric`):** Matches canonical `tokens.css` exactly with cyan primary (`#79e6ff`), slate-blue surfaces (`#091724`), and deep navy backgrounds (`#070d14`). Free for all players.
- **Alternate Themes:** Amber Terminal (`theme_amber_terminal`), Green Phosphor (`theme_green_phosphor`), Federation Blue (`theme_federation_blue`), Nebula Purple (`theme_nebula_purple`), Crimson Pirate (`theme_crimson_pirate`), and Retro BBS (`theme_retro_bbs`).
- **Semantic Danger Isolation:** In `theme_crimson_pirate`, theme primary chrome is garnet rose (`#d63353`) and brass (`#d97706`), while tactical danger alerts and destructive actions explicitly override to high-visibility neon hazard red (`#ff1744`, border `#ff5252`, bg `rgba(255, 23, 68, 0.28)`) to preserve unmistakable tactical readability.
- **Zero-Flash Paint:** An inline `<script>` in `index.html` inspects `localStorage['sectorum.react.themeHint']` and applies `data-theme` to `document.documentElement` before the browser's first render pass.
- **Stripe Catalog Pricing:** `useThemeStore` consumes the sanitized `getthemestatus` catalog and server-provided admin flag, shows the configured Stripe price, disables checkout for unavailable theme prices, and lets admins select themes without an entitlement.
- **Non-Destructive Live Previews:** `useThemeStore.setPreviewTheme(themeKey)` updates the live DOM attribute immediately for interactive testing without persisting to storage or server until explicit user selection or purchase. `ThemeCustomization` cancels an active preview when it unmounts.

---

## 12. Accessibility & Responsive Layout Behavior

- **Desktop (Wide Cockpit):** Multi-column dashboard with fixed telemetry sidebar, center tactical display, and right-hand inspector/comms panels.
- **Mobile & Tablet (Responsive Cockpit):** Single-column stacked layout with collapsable telemetry drawers, touch-friendly tap targets ($\ge 44\text{px}$), and swipeable tabs.
- **Keyboard Navigation:** Native button focus rings, `Escape` key modal dismissal, and tab index order.
- **Monospace Telemetry:** Critical numerical figures (credits, turns, coordinates, hull percentages) use tabular numbers (`font-variant-numeric: tabular-nums`) to prevent layout jitter.

---

## 13. Testing Architecture & Verification

The React test suite is built on **Vitest** and **Testing Library React**:

```
react-client/
├── src/test/
│   ├── client.test.ts               # Protocol framing, headers, error conversion
│   ├── enlistment.test.tsx          # Account creation, validation, crypto parity
│   ├── movement.test.ts             # Warp outcomes, challenge response parsing
│   ├── portTrade.test.ts            # Trade quotes, idempotency token generation
│   ├── portFacilities.test.ts       # Facility routing (Stardock vs Class 0 vs Special)
│   ├── specialPorts.test.tsx        # Void Market, Repo Depot, Artifact Exchange
│   ├── hailConversation.test.tsx    # Hails, AI timeouts, late replies, scrambling
│   ├── liveSync.test.tsx            # Hostile ambush timers, hostilewarning handling, sector reload events
│   ├── communicationsExtras.test.tsx# Subspace Radio, Tavern Wall scrawls
│   ├── hosting.test.ts             # Billing transport, hosting polling, recovery guards
│   ├── hostingUI.test.tsx          # Hosting panel, creation modal, and dashboard flows
│   ├── quests.test.ts               # Quest parsing, reward formatters, claim states
│   ├── scanner.test.ts              # Gravity scanner density & anomaly parsers
│   ├── activityPresentation.test.ts # News feed regex categorization
│   ├── shipTransfer.test.ts          # Transfer ordering, categories, and workflow rules
│   ├── transferModal.test.tsx        # Send/Receive transfer direction interaction
│   └── components.test.tsx           # Shared UI primitives and telemetry interaction
```

### Verified Test Suite Results (As of September 16, 2026):
- **Test Files:** **57 total** (all passed)
- **Tests:** **418 total** (all passed)
- **`liveSync.test.tsx`:** **11 passed (11 total)** — covers `hostilewarning` message handling, hostile ambush countdown, hostile departure abort, player escape abort, sector reload synchronization.
- **Coverage:** All combat, live sync, transfer, telemetry, and hosting regression tests pass.

---

## 14. Build, Tooling & Deployment Infrastructure

### 14.1 Development & Verification Commands

Execute from `react-client/`:

```bash
# Start Vite development server with proxying
npm run dev

# From the repository root, start Vite through the project-local binary and use
# the deployed API by default (`VITE_API_TARGET` can override it)
./RunLocal.sh

# Run TypeScript compiler check without emitting files
npm run typecheck

# Run ESLint validation across all TypeScript and React files
npm run lint

# Run full Vitest suite in single-run CI mode
npm test -- --run

# Build optimized production bundle to dist/
npm run build

# Run the Steam-free Tauri shell with Vite HMR and the local API proxy
npm run desktop:dev

# From the repository root, run the Tauri shell through the deployed API
RunDesktopDev.cmd

# Build the Windows NSIS package; frontend assets go to dist-desktop/
npm run desktop:build

# Run/build the Steam-enabled client or stage its raw Windows x64 depot files
npm run desktop:steam:dev
npm run desktop:steam:build
npm run desktop:steam:stage

# Install the exact package-lock dependency tree and verify advisories
npm ci
npm audit
```

Vite's filesystem watcher ignores `src-tauri/target/` so Cargo build artifacts, including locked Windows executables, do not cause watcher errors during desktop development.
`RunDesktopDev.cmd` sets `VITE_API_TARGET=https://game.sectorum.net`; direct `npm run desktop:dev` uses the local ASP.NET backend at `https://localhost:44379`.

In Windows PowerShell, set up the local Steam SDK runtime and development App ID before running Steam commands (replace the example ID and SDK path):

```powershell
$env:SECTORUM_STEAM_APP_ID = "480"
$env:STEAMWORKS_REDIST_DIR = "C:\Steamworks SDK\redistributable_bin\win64"
npm run desktop:steam:dev
```

Steam commands require Windows x64, a positive decimal `SECTORUM_STEAM_APP_ID`, and `STEAMWORKS_REDIST_DIR` pointing to a directory containing the Valve `steam_api64.dll` redistributable. The Steam App ID is compiled into the native build through `Client::init_app`; no `steam_appid.txt` is needed. The repository has no assigned production App ID yet, so use an authorized development/test App ID and replace it when Steamworks access is available. Supply Google OAuth build values through the process environment and keep them out of version control.

`desktop:steam:dev` starts the Steam-specific React mode (`P(STEAM)`) and enables the optional Rust `steam` Cargo feature. `desktop:steam:build` produces the Tauri Windows package with `steam_api64.dll` mapped beside `Sectorum.exe`. `desktop:steam:stage` prepares a raw depot folder at `steam-stage/windows-x64/` containing only `Sectorum.exe` and `steam_api64.dll`; it deliberately omits `steam_appid.txt`. The ordinary `desktop:dev` and `desktop:build` commands do not initialize Steam or require the DLL. Steam init failure is reported by the bridge and does not block normal Sectorum login/gameplay. The adapter returns SteamID64 and persona name only for diagnostics; the app does not send them to the Sectorum API or use them to link accounts.

The bridge pumps Steam callbacks on a 10 ms Rust worker. Application exit stops and joins that worker before dropping the final Rust client, which calls `SteamAPI_Shutdown` once. `SteamAPI_RestartAppIfNecessary` is intentionally not used; direct launching is supported for development and a missing Steam client leaves optional Steam features unavailable. Launch-from-Steam, direct-launch, no-client, wrong-App-ID and shutdown behavior still require Windows/Steam acceptance. Overlay compatibility was not tested in this environment and remains a separate non-blocking spike.

### 14.2 Production Deployment Architecture

- **Deployment URL:** `https://game.sectorum.net/`
- **Acquisition Analytics:** `index.html` loads the shared GA4 measurement ID. `src/analytics.ts` records registration starts, completed traditional registrations, and the first successful galaxy join without account identifiers; public SEO pages record Play CTA clicks through `website/analytics.js`.
- **IIS Layout:** React occupies `C:\inetpub\wwwroot\SectorumGame`; Flutter is a static subdirectory at `old`, and ASP.NET remains the `/api/` application.
- **Deployment Script:** `Rebuild-React-Frontend.ps1` installs the exact `package-lock.json` dependency tree with `npm ci`, compiles the Vite project, and deploys `dist/` to the IIS site root.
- **Transport Security:** The deployed IIS configuration uses the IIS URL Rewrite module to permanently redirect only HTTP requests to `https://game.sectorum.net` and emits `Strict-Transport-Security: max-age=31536000`. The public website applies the same policy for `sectorum.net`; the URL Rewrite module must be installed on the IIS host.
- **Rewrite Preflight:** `Rebuild-React-Frontend.ps1` verifies the global `RewriteModule` registration before changing the deployed React files and points administrators to Microsoft's installer if it is missing.
- **Deployment Protection:** Root deployment preserves `/old/` and `/api/`; Flutter deployment is scoped to `/old/`.
- **Desktop POC:** Tauri reads the isolated `dist-desktop/` bundle produced by the `desktop-production` Vite mode. Its stable identifier/origin are `net.sectorum.desktop` and `https://tauri.localhost`; both must remain stable for WebView session resume. Add only the actual, verified package origin to production API CORS after a Windows build. Desktop package version metadata is independent from the game protocol (`APP_VERSION`).
- **Initial Cutover Order:** Run `Rebuild-Flutter-Frontend.ps1` and verify `/old/` before running `Rebuild-React-Frontend.ps1`; the latter requires `/old/index.html` before replacing root client files.

---

## 15. Current Known Limitations

1. **Silent NPC Exturn & Turn-Tick Relocations:** NPC movements occurring during scheduled Exturns or 30-minute turn ticks (Police, Karen, Scraps, Tom, Blorp, and Pirate respawns) update the database directly without emitting real-time `moveship` events. When `exturncompleted` or `turntickcompleted` is received, the React client reloads player and sector data, which picks up new NPC positions. However, individual NPC relocation steps are not animated or announced.
2. **AI NPC Hail In-Memory State:** Conversation histories in `AiNpcChatService` are maintained in-memory on the backend server. An IIS application pool restart resets the sliding 8-turn conversation window (gameplay state is unaffected).
3. **No Direct Custom Logo File Upload in React:** Corporate custom logos are rendered via `CorporationLogo.tsx`, but uploading and cropping new logo files remains exclusive to the Flutter client / Admin panel.

---

## 16. Remaining Migration Work (React vs Flutter Parity)

| Feature Subsystem | Current Status in React | Status in Flutter | Notes / Next Steps |
|---|---|---|---|
| **Account Creation & Recovery** | ✅ Fully Implemented (`EnlistScreen.tsx`, `ForgotPasswordPanel.tsx`) | ✅ Implemented | Complete cryptographic, email verification, and multi-step password recovery parity. |
| **Cockpit & Navigation** | ✅ Fully Implemented (`SectorScreen.tsx`, `SectorActionsGrid.tsx`) | ✅ Implemented | Responsive telemetry, warps, conduits, scanning, and Next Unexplored BFS navigation. |
| **Interactive Starmap** | ✅ Fully Implemented (`src/features/map/`) | ✅ Implemented | Hardware-accelerated PixiJS canvas, fog of war. |
| **Standard Starports** | ✅ Fully Implemented (`src/features/port/`) | ✅ Implemented | Dynamic quotes, commodity trading desk, port actions, and PvE Contract Board. |
| **PvE Contract Board** | ✅ Fully Implemented (`PveContractBoardView.tsx`, `useContractStore.ts`) | ✅ Implemented | Available from standard-port operations and from Stardock → Imperial Police HQ, with offered/active contract tracking, objective progress bars, and reward claiming. |
| **Adventures & NavHaz** | ✅ Fully Implemented (`AdventureModal.tsx`, `adventureStore.ts`) | ✅ Implemented | Deep space anomalies, stasis pods, and derelicts use a one-shot result flow; NavHaz exploration has session/server repeat protection and immediate turn/XP reconciliation. |
| **Planet Operations** | ✅ Fully Implemented (`src/components/game/planet/`) | ✅ Implemented | Telemetry, personal & corporate sovereignty claims (`PlanetAdminTab`), all three colonist assignment lines (`PlanetProductionTab`), fig-factor fighter assembly with non-consuming commodities, grouped/sorted stored-inventory transfers, full commodity/colonist ship↔planet transfers (`PlanetCommoditiesTransfer`), Citadel, Worm Drive, Red Matter, and Trade Agreements. |
| **Port Combat & Bounties** | ✅ Fully Implemented (`PortActionsGrid.tsx`, `PolicePanel.tsx`) | ✅ Implemented | Rob credits, steal holds (alignment-gated), and full bounty system (post, claim, withdraw) at Police Panel. |
| **Stardock & Shipyard** | ✅ Fully Implemented (`stardock/`) | ✅ Implemented | Hardware upgrades, ship purchases, trade-in, repairs. |
| **Special Ports** | ✅ Fully Implemented (`special/`) | ✅ Implemented | Void Market, Repo Depot, Artifact Exchange. |
| **Fleet Operations** | ✅ Fully Implemented (`src/features/ship/`) | ✅ Implemented | Boarding, towing, mass transfer, tactical deployments. |
| **Ship Combat & Raids** | ✅ Fully Implemented (`src/features/combat/`) | ✅ Implemented | Manual combat, hostile ambushes, normalized battle reports with readable outcome/transcript layout, capture-aware disabled-hull cards, and functional Continue/Close report actions. |
| **Quests & First Flight**| ✅ Fully Implemented (`src/features/quests/`)| ✅ Implemented | 5-part tutorial campaign tracking and reward claiming. |
| **Communications** | ✅ Fully Implemented (`communications/`) | ✅ Implemented | Subspace Mail, Live Hails, Radio, News Feed, and the retained Personal News archive. Tavern Wall accessible from Stardock. Modal backdrop persistence ensures incoming hails require user interaction. Custom portraits are dynamically loaded for NPCs (Karen, Scraps, Tom, Lenny, Blorp) and aliens based on `contact.name` or `alienClassKey`. |
| **Corporations** | ✅ Fully Implemented (`corporation/`) | ✅ Implemented | Formation, directory, roster, CEO actions, logo rendering. |
| **Leaderboard** | ✅ Fully Implemented (`src/features/leaderboard/`) | ✅ Implemented | Galactic leaderboard tracking experience and alignment, with frontend NPC filtering. |
| **Recent Activity Feed** | ✅ Fully Implemented (`activity/`) | ✅ Implemented | Regex-based categorization with responsive SVG icons; React records galaxy arrivals, polls for new entries, and refreshes the public feed across logout. |
| **Sector Entry Reports** | ✅ Fully Implemented (`stores.ts`) | ✅ Implemented | Persisted offline entry reports for mines and combat shown on galaxy load; loan-repossession notices use the login-news flow. |
| **News Since Last Login** | ✅ Fully Implemented (`LoginEventsModal.tsx`, `PersonalNewsView.tsx`) | ✅ Implemented | Personal tax, mine, combat, towing, repossession, and other `showAtLogin` events open on return and can be reopened from the GameHeader during the active React cockpit session; the Communications Personal News tab retains a read-only 30-day reference archive, while retrieval marks only the return endpoint's rows viewed server-side. |
| **Admin Debug Menu** | ✅ Fully Implemented (`features/admin/`) | ✅ Implemented | Full debug command grid, double-gated security, assume player, exturn log viewer. |
| **Casino Mini-Games** | ✅ Fully Implemented (`features/casino/`) | ✅ Implemented | Korva's Vault, Zygon's Gambit, Drift Racer, Blork Flork Scimitars, Zetrona Wheel, Procyon — all 6 wagered games server-authoritative, with an optional local Procyon practice preview. Loan system verified. |
| **Banking Transactions** | ✅ Verified (`BankPanel.tsx`) | ✅ Implemented | Deposit, withdraw, deposit-max, withdraw-max, insufficient-funds validation all working. |
| **Navigation Parity** | ✅ Fully Implemented | ✅ Implemented | Standard autopilot, Express mode, personal-Danger route avoidance, final-Danger confirmation, server red halts, hazard stops, and BFS "Next Unexplored" frontier routing all working. Docked autopilot blockage pauses and preserves the route across undock-confirmation prompts. Flutter carries the shared destination/permission arguments but retains its local routing and has no visible red-sector toggle. PixiJS Starmap Renderer fully handles React strict-mode unmounts without `app.screen` crashes. |
| **Private Galaxy Billing**| ✅ Fully Implemented (`billingApi.ts`, `useHostingStore.ts`, hosting components) | ✅ Implemented | Entitlement-aware Stripe Checkout/Billing Portal, hosted-galaxy generation polling, owner dashboard, deletion, and recovery controls. |
| **Name a Star** | ✅ Implemented (`starNamingApi.ts`, `useStarNamingStore.ts`, `StarNamingCustomization.tsx`) | ✅ Implemented | Galaxy-scoped credit packs, server-authoritative map selection and claims, checkout polling, clickable named-star details, zoom-gated labels, and a persisted starmap visibility toggle. |
| **Logo File Upload Modal**| ⏳ **Deferred (Phase 3)** | ✅ Implemented | Custom corporate logo upload & cropping interface. |

---

## 17. Key File Map & Directory Index

```
react-client/src/
├── api/
│   ├── client.ts                    # Core API transport, session resume, error normalization
│   ├── protocol.ts                  # Transport delimiters (TW_SEPARATOR, TWALT)
│   ├── protocolCodes.ts             # Authoritative protocol status codes
│   ├── crypto.ts                    # Legacy-compatible encryption helpers for non-login protocols
│   ├── movementApi.ts               # Warp, continue move, clear report
│   ├── portApi.ts                   # Starport, Stardock, Shipyard, Special Ports, PvE Contracts
│   ├── planetApi.ts                 # Landing, launch, planet telemetry, claims
│   ├── mapApi.ts                    # Visited sectors, routing, map notes
│   ├── combatApi.ts                 # Attack ship, hostile encounter
│   ├── shipApi.ts                   # Boarding, ship passwords, inventory transfer
│   ├── deploymentApi.ts             # Fighter & mine deployment/recovery
│   ├── questApi.ts                  # Quest listing, reward claim
│   ├── communicationsApi.ts         # Mail, hails, radio, tavern wall
│   ├── corporationApi.ts            # Corp registry, invites, CEO actions, ship approval queue
│   ├── messageApi.ts                # Real-time player message polling
│   ├── adventureApi.ts              # Go-on-adventure and NavHaz exploration
│   ├── authApi.ts                   # Security questions and account recovery
│   ├── billingApi.ts                # Private hosting billing and hosted-galaxy commands
│   ├── starNamingApi.ts             # Galaxy-scoped credit status and star claims
│   ├── themeApi.ts                  # Theme status query and theme selection commands
│   ├── outerRimApi.ts               # Gateways, regional navigation, and sector surveying
│   ├── researchApi.ts               # Research dashboard and project progression
│   └── adminApi.ts                  # Admin debug commands (eadmc, placeship, apl, checkexturn)
├── components/
│   ├── App.tsx                      # Root screen orchestrator & session booter
│   ├── LoginScreen.tsx              # Password, Google OAuth, and Enlistment switcher
│   ├── EnlistScreen.tsx             # New commander account registration
│   ├── GalaxyScreen.tsx             # Galaxy selection, private join, recent activity
│   ├── SectorScreen.tsx             # Primary sector cockpit view
│   ├── game/
│   │   ├── GameShell.tsx            # Persistent cockpit frame & header/nav container
│   │   ├── GameHeader.tsx           # Telemetry header, breadcrumbs, logout
│   │   ├── GameNav.tsx              # Primary view tab navigation with badge counts
│   │   ├── GameNotices.tsx          # Real-time toast notifications
│   │   ├── ShipStatusPanel.tsx      # Sidebar ship vitals and resources
│   │   ├── corporation/ShipOwnershipApprovals.tsx # CEO/member ship approval queue
│   │   ├── ShipStatsModal.tsx       # Interactive vessel profile modal
│   │   ├── GravityScannerPanel.tsx  # Mass density & anomaly scanner modal
│   │   ├── ShipStateIndicators.tsx  # Visible disabled/towing/towed/piloted ship states
│   │   ├── profile/
│   │   │   ├── ThemeCustomization.tsx # Account-wide theme selector, live previews, and checkout
│   │   │   └── CommanderPictureCustomization.tsx # Live avatar upload, status, and checkout
│   │   ├── CargoJettisonModal.tsx   # Cargo release modal
│   │   └── SectorEntryModal.tsx     # Movement challenge resolution dialog
│   └── ui/                          # Shared UI primitives (Buttons, Modals, Badges, Tabs, CommanderPicture...)
├── features/
│   ├── activity/                    # Recent activity classification & presentation
│   ├── admin/                       # Admin debug modal and privileged operations
│   │   └── AdminDebugModal.tsx      # Debug command grid (double-gated: client + server)
│   ├── casino/                      # Casino lobby, wager panel, result modal, and 6 games
│   ├── combat/                      # Battle report modal, encounter manager, availability
│   ├── communications/              # Subspace Mail, Hails, Radio, News, Tavern Wall
│   │   ├── newsfeed/                # Galaxy logbooks (NewsFeedView.tsx, PersonalNewsView.tsx)
│   ├── map/                         # Starmap canvas, PixiJS renderer, inspector, OuterRimHUD, notes
│   ├── port/                        # Trading desk, Stardock shipyard, Special ports
│   ├── quests/                      # Quest hub, objective cards, reward formatting
│   ├── research/                    # Research Console (ResearchConsole.tsx, requirements, projects)
│   ├── feedback/                    # Authenticated in-game feedback modal
│   ├── ship/                        # Boarding, towing, mass transfer, deployments
│   └── theme/                       # Theme registry definitions, metadata, and swatches
├── models/                          # Strongly-typed domain models and protocol mappers
├── state/                           # Zustand stores (Session, Theme, Galaxy, Player, Sector, Comms...)
├── stores/                          # Specialized stores (Combat, Deployments, Quests, ShipOps)
├── styles/                          # CSS tokens, base styles, and themes.css (7 color palettes)
└── test/                            # Comprehensive Vitest and Testing Library test suites
```

---

*End of React Modern Client Developer Documentation*
