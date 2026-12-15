# S.W.A.R.M. — Developer Reference & Architecture Documentation

**Module:** Sectorum Wide Automation & Routing Module (`swarm-client/`)
**Deployment URL:** `https://game.sectorum.net/swarm/` (local: `/swarm/`)
**Protocol Version:** `TW v2.4.1 P(SWARM)`
**Status:** Living Canonical Architecture Document — update in place whenever S.W.A.R.M. stores, parser logic, runtime limits, models, event policies, or UI components change.

---

## Table of Contents

1. [Architectural Principles & Philosophy](#1-architectural-principles--philosophy)
2. [Technology Stack & Configuration](#2-technology-stack--configuration)
3. [Authentication, Entitlements & Session Lifecycle](#3-authentication-entitlements--session-lifecycle)
4. [Application State Architecture (Zustand Stores)](#4-application-state-architecture-zustand-stores)
5. [Cockpit Layout Management & Cross-Browser Sharing](#5-cockpit-layout-management--cross-browser-sharing)
6. [Command Parser & Execution Context Model](#6-command-parser--execution-context-model)
7. [Macro Architecture](#7-macro-architecture)
8. [Scripting Language & Sandboxed Runtime (.swarm)](#8-scripting-language--sandboxed-runtime-swarm)
9. [Event-Driven Automation & Reactive Operations](#9-event-driven-automation--reactive-operations)
10. [Developer Tools & Workbench Studio Architecture](#10-developer-tools--workbench-studio-architecture)
11. [Package Management Architecture](#11-package-management-architecture)
12. [User Interface Architecture (Windows 3.1 Styling)](#12-user-interface-architecture-windows-31-styling)
13. [Security Policies & Non-Goals](#13-security-policies--non-goals)
14. [Testing Architecture & Verification](#14-testing-architecture--verification)
15. [Build & Deployment Infrastructure](#15-build--deployment-infrastructure)
16. [Economic & Logistics Automation Architecture](#16-economic--logistics-automation-architecture)

---

## 1. Architectural Principles & Philosophy

The S.W.A.R.M. (Sectorum Wide Automation & Routing Module) client is a high-efficiency alternate web frontend for Sectorum. Built specifically for advanced commanders, it provides a bare-bones, text-driven terminal experience styled after classic 16-bit windowing environments (Windows 3.1).

### Core Principles
- **Identical Authoritative Backend:** SWARM communicates exclusively with the standard Sectorum ASP.NET Web API backend (`/server/command`). It shares the same game rules, turns, database state, and economic mechanics as the primary React and classic Flutter clients.
- **Client-Initiated & Session-Bound:** All macros, scripts, and event automations execute client-side and remain bound to the active authenticated browser session. If a commander closes the browser tab, logs out, or exits the galaxy, all automation halts immediately.
- **Strict Anti-PvP Boundary:** Official S.W.A.R.M. macros, `.swarm` scripts, event handlers, and economic jobs are strictly forbidden from executing competitive PvP commands (`attack`, `raid`, planetary bombardment, sector defense assaults).
- **Single Concurrency Coordinator:** At any given moment, only one mutation-capable automation routine may run (`activeType: 'NONE' | 'MACRO' | 'SCRIPT' | 'EVENT' | 'JOB'`).
- **Retro Windows 3.1 Aesthetic:** Constructed purely with lightweight DOM elements and custom CSS themes, avoiding modern heavy component frameworks.

---

## 2. Technology Stack & Configuration

Underneath its retro exterior, SWARM is powered by modern frontend tooling:

- **Framework:** React 19 (`^19.2.8`)
- **Language:** TypeScript (`~6.0.2`)
- **State Management:** Zustand
- **Build Tool:** Vite (`v8.2.2`)
- **Testing:** Vitest + React Testing Library + JSDOM
- **Styling:** Vanilla CSS (`styles.css` global Win31 color tokens, bevels, inset drop-shadows)

### Vite Configuration (`vite.config.ts`)
Configured to build and serve with base path `/swarm/` to coexist alongside the primary React client at `/` and legacy Flutter client at `/old/`. During development, API calls proxy to `VITE_API_TARGET` (default `https://localhost:44379`).

---

## 3. Authentication, Entitlements & Session Lifecycle

SWARM enforces entitlement-based access on every command:

1. **Access Rule:** `user.isAdmin OR active command_interface entitlement`. The pilot allowlist is fully retired from runtime.
2. **Access Probing:** After login, Google login, or session resume, the client calls `getswarmaccessstatus` — the single authoritative access check point. The client never duplicates entitlement logic.
3. **Session Status Flow:**
   - `'anonymous'` → login → `'unauthorized'` (no `command_interface`) OR `'authenticated-no-galaxy'` (has access)
   - `'unauthorized'` → subscription checkout + polling → `promoteToAuthorized()` → `'authenticated-no-galaxy'`
4. **Billing Bootstrap & Management:** When `status === 'unauthorized'`, the session (user, sessionGuid) is preserved. Authenticated users can call 5 billing commands: `getbillingplans`, `getswarmaccessstatus`, `startcheckout`, `getsubscriptions`, `billingportal`. When authorized inside a galaxy, users can inspect active subscriptions, days remaining, and launch Stripe customer portal via `SubscriptionManagementDialog` or top status bar. The valid session can also call `resumesession` so this state survives a page reload.
5. **Session Storage (`useSessionStore.ts`):** Session tokens, user profiles, and active galaxy registrations persist in `localStorage` under `sectorum.swarm.session`.
6. **Graceful Entitlement Revocation:** If an API command responds with `ADVANCED_INTERFACE_UNAUTHORIZED`, SWARM cancels active automation, clears the active galaxy, and transitions to `'unauthorized'` while preserving the session for billing bootstrap. Logout and session expiry fully clear state and reset billing.

---

## 4. Application State Architecture (Zustand Stores)

State is strictly partitioned across specialized Zustand stores:

- **`useSessionStore`**: Authenticated commander profile, session token, SWARM access status, active galaxy ID.
- **`useBillingStore`**: Billing plan catalog, checkout state, plan-aware activation polling, subscription list.
- **`useGameStore`**: Telemetry caches for current sector, ship status, cargo hold quantities, bank credits, ship cash, visible ships, port stock, and planet data.
- **`useMacroStore`**: Macro definitions, sequential command lists, creation/update timestamps.
- **`useScriptStore`**: `.swarm` scripts, execution delay pacing, validation state, sample scripts.
- **`useModuleStore`**: Reusable `.swarm` module definitions (`trade-utils`, `nav-utils`, `cargo-utils`), import resolution.
- **`useEventStore`**: Armed scripts, active handlers, event logs, execution statistics, error counters.
- **`useNotificationStore`**: Notification log, severity levels (`info`, `warning`, `critical`), unread counters, audio alerts.
- **`useAutomationStore`**: Concurrency coordinator lock (`activeType`, `activeName`, execution source).
- **`useKnownUniverseStore`**: Visited sector graph (`VisitedSectorData`), timestamped historical port cache (`CachedPortReport`), active job telemetry, and bounded in-memory session job history (`recentJobs`).
- **`useWindowLayout`**: Window positioning, stacking order (z-index), dimensions, minimization states, and cross-browser shareable URLs.
- **`useDebuggerStore`**: Statement-based breakpoint registry, stepping mode (`INTO`, `OVER`, `OUT`, `CONTINUE`), active stack frames, and inspected variables.
- **`useTraceStore`**: Bounded, sanitized execution trace buffer (1,000 entries max) with redaction of tokens and GUIDs.
- **`useHistoryStore`**: Change-only version snapshots (20 snapshots max per target) and unified diff computation.
- **`useWorkbenchStore`**: Active editing target, bottom pane tab selection, find/replace state, simulation flag, and active modal dialogs.

---

## 5. Cockpit Layout Management & Cross-Browser Sharing

The multi-pane interface (`src/state/useWindowLayout.ts`) manages positioning and dimensions for all floating cockpit windows:

- **Windows:** `console`, `sector`, `ship`, `cargo`, `port`, `planet`, `events`, `notices`.
- **Minimization Support:** Minimized windows clamp to `MIN_MINIMIZED_HEIGHT = 28` allowing title bars to be dragged cleanly to the desktop bottom edge.
- **Sharing Architecture:** Layouts can be exported as base64 URLs (`#layout=<b64>`) or JSON files for instant cross-device sharing.

---

## 6. Command Parser & Execution Context Model

The Command Parser (`src/parser/CommandParser.ts`) parses terminal input and routes requests:

### Execution Context (`ExecutionContext`)
```typescript
export interface ExecutionContext {
  source: 'MANUAL' | 'MACRO' | 'SCRIPT' | 'EVENT' | 'JOB';
  client?: string; // 'SWARM'
}
```

### Turn Accounting & Authoritative Rules
- **0-Turn Operations:** `buy` (`makebuyfromportoffer`), `sell` (`makeselltoportoffer`), `port report [sector]` (`getsector`), and all queries (`status`, `sector`, `inventory`, `jobs`).
- **Turn-Consuming Operations:** `warp` uses the active ship class's `turnsPerWarp` (including supported inventory modifiers); `dock` and `undock` use galaxy `turnsToPort` and `turnsToDisembark`; `launch` remains server-authoritative. The trade job reads these values before each action and refuses to cross its frozen reserve.
- **Warp Adjacency Guard:** Manual `warp <sectorId>` checks the current sector's outbound warps before calling `moveship`. Non-adjacent destinations return `ERROR: Sector N is not adjacent. Available warps: …` and do not hit the server.
- **Undock State Guard:** Manual `undock` reads the active ship from `player.ships` (`currentPortID` / `currentPlanetID`). Landed ships and ships not docked at the current sector port return clear local errors and do not call `disembarkship`.
- **No Fuel Consumption:** Sectorum trading and navigation do not consume or require fuel.
- **Shared Movement Protocol Compatibility:** The backend accepts the trailing React/Flutter autopilot arguments `allowRedSectors` and `requestedDestinationSector`. S.W.A.R.M.'s direct `warp`/trade commands remain its existing command-driven movement flow and do not expose the React starmap's `USE RED SECTORS` control; the React Danger-note confirmation and autopilot halt UI are not part of the S.W.A.R.M. cockpit.

### Command Registry (`src/parser/commandRegistry.ts`)
- **Permitted Read-Only Query Commands (`['MANUAL', 'MACRO', 'SCRIPT', 'EVENT', 'JOB']`):** `status`, `refresh`, `sector`, `warps`, `port`, `planets`, `items`, `scan`, `inventory`, `ships`, `map`, `find`, `jobs`.
- **Permitted Automation Commands (`['MANUAL', 'MACRO', 'SCRIPT', 'EVENT']`):** `warp`, `dock`, `undock`, `launch`, `buy`, `sell`.
- **Economic Automation Execution (`['MANUAL']`):** `trade route` or `trade path` starts a background job only from an interactive command. `job status`/`jobs` are read-only telemetry; macros and scripts can use `find` but cannot hand off the shared coordinator to a background job.
- **Restricted Commands (`['MANUAL']` only):** PvP combat (`attack`, `raid`), automation controls (`macro`, `script`, `run`, `stop`, `events`, `layout`, `package`), and environment utilities (`alias`, `help`, `manual`, `clear`, `history`).

---

## 7. Macro Architecture

Macros are linear, step-by-step command sequences without variables, branching, or loops.

- **Data Structure (`SwarmMacro`):** `{ id, name, description, commands: string[], createdAt, updatedAt }`
- **Execution Lifecycle (`MacroExecutor.ts`):**
  1. Validates command syntax and verifies command count (1–50).
  2. Claims lock in `useAutomationStore` (`activeType = 'MACRO'`).
  3. Executes commands sequentially with configured pacing delay (500 ms–5,000 ms, default 1,000 ms).
  4. Halts on first error response or on user `stop` / session termination.

---

## 8. Scripting Language & Sandboxed Runtime (.swarm)

The `.swarm` DSL is a safe, deterministic, sandboxed scripting language.

### AST Extensions (Phase 7)
- **`FunctionDeclaration`**: `{ name: string, params: string[], body: BlockStatement }`
- **`ReturnStatement`**: `{ argument?: Expression }`
- **`ImportStatement`**: `{ moduleName: string }` (top-level only)

### Function Scope & Scoping Rules
- Variables defined or assigned inside a function body (`let x = 1` or `x = 2`) are strictly function-local.
- Top-level constants and telemetry built-ins are accessible within functions.
- Assignments inside functions do not mutate global variables.
- Direct and indirect recursion cycles are detected via depth-first call graph traversal during pre-flight validation and rejected.
- Maximum call stack depth is 15 frames (`MAX_CALL_STACK_DEPTH = 15`).

### Pre-Flight Diagnostics (`ScriptValidator.ts`, `Diagnostics.ts`)
- Computes Levenshtein distance for typo corrections (`didYouMean(target, candidates)`).
- Validates top-level-only imports and module encapsulation.
- Transitive indirect mutation analysis: strictly rejects `NOTIFICATION_ONLY` event handlers that call local functions or imported module functions that attempt gameplay mutations (`buy`, `sell`, `warp`, `dock`, etc.).

### Sandboxed Runtime (`ScriptRuntime.ts`)
Enforces safety budgets:
- Statements: Max 500
- Loop Iterations: Max 100
- Gameplay Mutations: Max 50
- Call Stack Depth: Max 15
- Execution Timeout: 5 minutes (300,000 ms)
- Mutation Pacing: Minimum 1,000 ms between server mutations

---

## 9. Event-Driven Automation & Reactive Operations

Reactive operations use a decoupled event pipeline (`src/events/`):

### 24-Event Policy Matrix (`EventPolicy.ts`)
- **`AUTOMATION` (9 events — Mutation-Capable):** `sectorEntered`, `docked`, `undocked`, `landed`, `launched`, `cargoChanged`, `creditsChanged`, `shipChanged`, `portUpdated`.
- **`NOTIFICATION_ONLY` (15 events — Read-Only Observational):** `shipEnteredSector`, `shipLeftSector`, `hostileDetected`, `attackStarted`, `attacked`, `raidAttempted`, `battleReport`, `shipDestroyed`, `planetDestroyed`, `mailReceived`, `commReceived`, `newsReceived`, `corporationMessage`, `turnTick`, `serverTick`.

---

## 10. Developer Tools & Workbench Studio Architecture

Phase 7 introduces the S.W.A.R.M. Workbench / Developer Studio (`src/views/Workbench/`):

### Workbench Components
1. **`Editor.tsx`**: Monospaced code editor with line numbers, statement breakpoints, active debug pointer, autocomplete popup (keywords, builtins, commands, events, modules), comment toggling (`Ctrl+/`), and Find/Replace bar (`Ctrl+F`).
2. **`FileNavigator.tsx`**: Left sidebar for managing scripts and reusable modules with search filter, creation, duplication, and deletion.
3. **`VariablesInspector.tsx`**: Scoped variable inspector with type badges and formatted structures.
4. **`CallStackPane.tsx`**: Interactive call frame navigation displaying function names, file sources, and line numbers.
5. **`ExecutionTracePane.tsx`**: Bounded, sanitized trace logs with event filtering (`ALL`, `COMMAND`, `FUNCTION`, `STATEMENT`, `NOTIFY`, `ERROR`), copy trace, and auto-scroll.
6. **`DiagnosticsPane.tsx`**: Structured compiler diagnostic list with error codes, line/column markers, and typo hints.
7. **`EventContextPane.tsx`**: Event policy inspector with capability badges (`AUTOMATION` vs `NOTIFICATION_ONLY`) and payload property tables.
8. **`UnifiedDiffViewer.tsx`**: Line-by-line unified diff viewer with additions (`+`) and deletions (`-`).
9. **`VersionHistoryDialog.tsx`**: Snapshot list with timestamps, diff comparison against current buffer, and 1-click restore.
10. **`DevReferenceDialog.tsx`**: Searchable reference manual for syntax, builtins, commands, event policies, and limits.
11. **`TemplatesDialog.tsx`**: Starter template browser with preview and insertion/creation actions.
12. **`TestHarnessDialog.tsx`**: Simulation fixture editor for configuring mock turns, credits, cash, fuel, holds, and event triggers. Fixture telemetry is injected through runtime builtin overrides, and event scripts are dispatched through the event simulation path.
13. **`Workbench.tsx`**: Master dialog window providing top menu bar, quick action toolbar, split workspace, and status bar.

### Backward Compatibility Alias
`ScriptManager.tsx` is preserved as a lightweight compatibility alias that seamlessly renders `Workbench.tsx`.

---

## 11. Package Management Architecture

Phase 8 introduces the S.W.A.R.M. Package Manager, enabling distribution, conflict resolution, and dependency management of modular `.swarm` scripts and libraries.

### Package Origin & Determinism
- **Package Origin:** Tracks whether a script/module is `LOCAL`, `PACKAGE` (installed from a third party), or `BUILT_IN` (standard library).
- **Deterministic SHA-256 Integrity:** Manifests and file contents are sorted and hashed (SHA-256) to verify package integrity and detect modifications.

### Package Parser & Quarantine
- **Strict Quarantine (`PackageParser.ts`):** All packages are parsed in an isolated quarantine environment before installation.
- **Transitive Safety:** Any dependencies with `PvP` capabilities (`attack`, `raid`) trigger a rejection of the entire package tree. Event handlers requesting capabilities beyond `NOTIFICATION_ONLY` are also strictly rejected if they attempt mutations.

### Dependency Resolution
- **DFS Cycle Detection:** Evaluates imports through a depth-first search to detect circular dependency loops during quarantine.
- **Install Transactions:** Missing, incompatible, and circular manifest dependencies block installation and updates; file writes roll back if any package file cannot be installed.
- **Dependency Viewer:** Visualizes transitive trees in a tree-view UI, blocking uninstallation if a package is relied upon by others.

### Versioning & Updates
- **Semantic Versioning (PvP Validation):** Updates are validated against protocol versions (`APP_VERSION`).
- **Conflict Management:** Users can view side-by-side diffs (using `PackageUpdateConflictDialog.tsx`) and selectively fork modified files as local copies (`Save as Local Copy`) or revert back to the package baseline (`Revert to Baseline`).

---

## 12. User Interface Architecture (Windows 3.1 Styling)

The visual layer lives in `src/views/` and `src/components/`:
- **`Win31Window`**: Core window container with title bar, minimize/restore toggle, close button, and classic Windows 3.1 styling.
- **`DialogWindow`**: Viewport-clamped movable and resizable frame for dialogs and modals (`zIndex: 1000`).
- **`FloatingWindow`**: Cockpit pane container integrating with `useWindowLayout`.
- **`Win31Button`**: Classic 3D beveled button with inset click animation.

---

## 13. Security Policies & Non-Goals

The S.W.A.R.M. system enforces strict safety guarantees:
- **No Arbitrary Code Execution:** Zero JavaScript `eval`, `Function`, or external script loading.
- **Trace Sanitization:** All auth tokens, passwords, session GUIDs, and bearer headers are sanitized before entering the trace store.
- **No Offline / Unattended Bots:** Automation requires an active, connected browser session.
- **No Automated PvP / Hunting:** PvP commands (`attack`, `raid`) cannot be invoked by macros, scripts, event handlers, or economic jobs.
- **Workbench Lock Integration:** Live Workbench runs claim the shared `useAutomationStore` coordinator and register a cancellation callback, so console `stop`, galaxy leave, logout, session expiry, and Workbench close/unmount stop the same runtime.
- **Server Authority Preserved:** All gameplay mutations pass through standard server-side validation.

---

## 14. Testing Architecture & Verification

The SWARM codebase emphasizes logic decoupling for headless testing:

- **Runner:** Vitest (`npm test -- --run`).
- **Suites:** 39 test suites / 295 unit tests covering:
  - Lexer, Parser, AST Validator, Diagnostics, and Sandboxed Runtime.
  - User-defined functions, return values, and module import resolution.
  - Recursion cycle detection and transitive mutation checking.
  - Statement-level breakpoints and debugger stepping.
  - Event Queue deduplication, coalescing, and staleness dropping.
  - Event Dispatcher anti-looping and concurrency locking.
  - Macro and Script Executors.
  - Window Layout management, shareable URLs, and presets.
  - Session, Game, Module, Trace, History, Debugger, and Workbench Zustand stores.
  - Full Workbench UI workflow rendering and interaction.
  - Known Universe store (`useKnownUniverseStore`), port caching, and BFS shortest pathfinding.
  - Trade Discovery 3-tier confidence classification, discrete turn costing, and Cycle PPT ranking.
  - Economic Job Runner state machine, frozen turn reserve, cash floor guards, and blocker aborts.
  - Console commands (`find`, `trade`, `jobs`, `job`, `port report`).
  - Strict AST and Package Analyzer rejection of PvP or mutating commands in notification-only event handlers.

---

## 15. Build & Deployment Infrastructure

- **Local Dev Server:** Run `npm run dev` in `swarm-client/` to serve at `http://localhost:5173/swarm/`.
- **Production Bundle:** Compiled via `npm run build` (`tsc -b && vite build`), outputting static assets to `dist/`.
- **IIS Deployment Script (`Rebuild-Swarm-Frontend.ps1`):** Deploys to `https://game.sectorum.net/swarm/` while preserving `/api/` and classic client endpoints, with full CSP and HSTS header protection. It injects `GoogleClientId` from `C:\SectorumData\sectorum.config` and fails validation if that exact ID is not present in the production bundle.
- **Google Sign-In:** The button enables FedCM where supported and falls back to the popup flow with `Cross-Origin-Opener-Policy: same-origin-allow-popups`.

---

## 16. Economic & Logistics Automation Architecture

### Overview & Boundaries
Economic automation enables unattended port querying, route discovery, direct path trading, and discovered multi-port loop opportunities. It operates strictly within Sectorum's turn-based action economy without fuel mechanics and adheres to the absolute anti-PvP boundary.

### Components
1. **`useKnownUniverseStore.ts`**:
   - Manages client-side knowledge graph built from `VisitedSectorData` (`getvisitedsectordata`).
   - Maintains timestamped historical port cache (`CachedPortReport`). Stored reports are not invalidated merely by traveling; age is computed dynamically at ranking time.
   - Holds active job telemetry and bounded recent completed session jobs (maximum 10 entries).
2. **`TradeDiscovery.ts`**:
   - **Pathfinding:** Queue-based BFS shortest path across visited-sector adjacency. Outbound warp numbers that have not themselves been visited are excluded; results are bounded by the discovery hop limit (0–100).
   - **Route Shapes:** Discovery returns direct complementary pairs plus triangular `A→B→C→A` opportunities when the three-port and five-hop-per-leg constraints are satisfied. `TradeRouteSummary` carries arbitrary `TradeLeg[]` data and classifies routes as `loop`, `path`, or `multi`.
   - **Three-Tier Confidence Classification:**
     - `Candidate`: Port classifications are structurally complementary (e.g. SBB sells fuel and buys organics/equipment, paired with BSS which buys fuel and sells organics/equipment), but market prices are unvisited.
     - `Estimated`: Both endpoints have cached port reports with recorded timestamps and calculated unit/cycle profits.
     - `Validated`: A job has refreshed both endpoints for the current session and records that pair as validated.
   - **Discrete Action Turn Costing:** Evaluates turn costs by summing dynamic gameplay operations rather than arbitrary formulas:
     - Startup Cost: travel from the current known sector, plus the required dock/undock actions.
     - Single Leg Cost: configured undock + `turnsPerWarp` per hop + configured dock.
     - Steady-State Full Cycle Cost: $\sum \text{hops} + \sum \text{docks} + \sum \text{undocks}$ using the active ship and galaxy values.
   - **Cycle Profit Per Turn (PPT):** Ranks routes by total net cycle profit divided by full cycle turn cost. `find best` presents the strongest currently known opportunity, including a discovered multi-leg route when applicable.
3. **`EconomicJobRunner.ts`**:
   - Deterministic state machine: `IDLE` $\rightarrow$ `INITIALIZING` $\rightarrow$ `PLANNING_LEG` $\rightarrow$ `TRAVELING` $\rightarrow$ `REFRESHING_PORT` $\rightarrow$ `EVALUATING_TRADE` $\rightarrow$ `DOCKING` $\rightarrow$ `SELLING` $\rightarrow$ `BUYING` $\rightarrow$ `UNDOCKING` $\rightarrow$ `CHECKING_STOP_CONDITIONS` $\rightarrow$ `COMPLETED` / `STOPPED` / `FAILED`.
   - **Frozen Turn Reserve:** Evaluated at job inception using nullish fallback:
     ```typescript
     reserveTurns = config.reserveTurns ?? Math.max(20, Math.ceil(startingTurns * 0.10));
     ```
     This value is **frozen** at launch and remains constant throughout execution.
   - **Active Ship Cash Floor (`keep-cash`):** Operates on `ship.credits`. Purchase quantities are capped and re-quoted if the initial quote would breach `keepCash`; if zero units can be purchased safely, the job follows `on-change` (stop by default).
   - **Mandatory Live Pre-Trade Refresh:** Always executes 0-turn `getsector` upon arrival before committing to dock or buy/sell.
   - **Targeted Threat Aborts:** Stops only on real blockers or threats (combat alerts, entry toll demands, warp blockage, movement failure, `IN_BATTLE`), ignoring passive neutral vessel contacts.
   - **Execution Budget:** Every job is capped at five minutes and 50 state-changing requests. Step delays are clamped to 1,000–5,000 ms, and a job without an explicit repeat count uses a 50-turn ceiling. In-flight responses are checked for cancellation before the next mutation.
   - **Route Replanning:** Each leg is re-evaluated against live market data. Repeat cycles reverse path endpoints where appropriate, and `on-change replan` searches for a replacement route before falling back to `STOPPED` when no profitable route remains.
   - **Universal Cancellation:** Integrated with `useAutomationStore` coordinator lock and cancel callbacks. Supports `trade stop`, `job stop [id]`, universal `stop`, and Cockpit UI **STOP TRADE** button.

---

## 17. Subscription & Billing Management UI Architecture

### Overview
In-session subscription telemetry and management allows pilots to inspect active subscriptions, remaining subscription term, and access the Stripe Customer Portal without leaving the Cockpit.

### Components
1. **Toolbar Status Indicator (`MainInterface.tsx` / `styles.css`):**
   - Recessed status panel positioned on the left side of `.swarm-desktop-toolbar`.
   - Displays real-time subscription status: `👑 Sub: Admin` for administrators, `Sub: Active (<N>d)` for active subscriptions, or `Sub: Active (Permanent)` for manual grants.
   - **7-Day Threshold Warning:** When active subscriptions are within 7 calendar days of renewal or expiration, the indicator transitions to `⚠️ Sub: Renews in <N>d` (or `⚠️ Sub: Expires in <N>d`) with `#800000` warning styling and emits a single session warning notification into `useNotificationStore`.
   - Click handler opens the `SubscriptionManagementDialog`.
2. **`SubscriptionManagementDialog.tsx`:**
   - Movable, resizable `DialogWindow` (initial 500×420).
   - Displays pilot handle, account ID, member status, plan name, entitlement keys, and current period end date.
   - For users $\le 7$ days from expiration/renewal, displays a prominent beveled alert banner.
   - Provides direct "Manage in Stripe..." action with popup blocker detection and fallback direct URL link.
   - Provides "Change / View Plans..." link transitioning to `PlanChooserDialog`.
3. **Command Console Shortcut:**
   - Console inputs `billing`, `subscription`, and `sub` open the `SubscriptionManagementDialog`.
4. **Billing Utilities (`formatBilling.ts`):**
   - `getSubscriptionDisplayName(planKey)`: Maps internal plan/entitlement keys to user-facing labels.
   - `getSubscriptionDaysRemaining(subscription, now?)`: Computes integer calendar days until `currentPeriodEnd`.
   - `getPrimarySwarmSubscription(subscriptions)`: Resolves authoritative subscription associated with `command_interface`.
   - `formatPeriodEndDate(dateString)`: Formats ISO timestamp to human-readable date.
