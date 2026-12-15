# Sectorum — Master Developer Documentation

**Version:** 2.4.0 (game protocol; desktop package version is maintained separately)
**Last updated:** 2026-12-14
**Audience:** Engineers, architects, and contributors building and maintaining the Sectorum universe  
**Status:** Canonical Living Reference Document — update in place whenever architecture, protocol, data models, AI integrations, or gameplay mechanics change.

---

## Table of Contents

1. [Project Overview & Technology Stack](#1-project-overview--technology-stack)
2. [Repository Structure](#2-repository-structure)
3. [High-Level Architecture & Core Principles](#3-high-level-architecture--core-principles)
4. [Command Protocol & Transport Framing](#4-command-protocol--transport-framing)
5. [Authentication, Accounts & Sessions](#5-authentication-accounts--sessions)
6. [Galaxy Architecture & World Generation (Big Bang)](#6-galaxy-architecture--world-generation-big-bang)
7. [Navigation, Movement & Starmap](#7-navigation-movement--starmap)
8. [Turn Tick, Daily & Exturn Systems](#8-turn-tick-daily--exturn-systems)
9. [Player Progression, Levels & Alignment](#9-player-progression-levels--alignment)
10. [Ships, Classes & Vessel Telemetry](#10-ships-classes--vessel-telemetry)
11. [Ship Operations, Transfers & Towing](#11-ship-operations-transfers--towing)
12. [Sector Assets: Fighters, Mines & Beacons](#12-sector-assets-fighters-mines--beacons)
13. [Combat, Raids & Destruction Recovery](#13-combat-raids--destruction-recovery)
14. [PvE vs PvP Rules & Threat Systems](#14-pve-vs-pvp-rules--threat-systems)
15. [Planet Colonization, Defenses & Production](#15-planet-colonization-defenses--production)
16. [Ports & Economic Ledgers](#16-ports--economic-ledgers)
17. [Special Ports: Void Market, Repo Depot & Artifact Exchange](#17-special-ports-void-market-repo-depot--artifact-exchange)
18. [Quest & Tutorial Architecture (First Flight, Caprica, Lenny)](#18-quest--tutorial-architecture-first-flight-caprica-lenny)
19. [AI NPC Communications & Lore Dossiers](#19-ai-npc-communications--lore-dossiers)
20. [NPC Catalog (Aliens, Pirates, Police, Karen, Scraps, Tom, Blorp)](#20-npc-catalog-aliens-pirates-police-karen-scraps-tom-blorp)
21. [Player Communications, Subspace Mail & Tavern Wall](#21-player-communications-subspace-mail--tavern-wall)
22. [Corporations & Custom Logos](#22-corporations--custom-logos)
23. [Activity & Galaxy Logging (News Events)](#23-activity--galaxy-logging-news-events)
24. [Casino Gaming & Banking](#24-casino-gaming--banking)
25. [Private Galaxy Hosting & Stripe Billing](#25-private-galaxy-hosting--stripe-billing)
26. [Email System & Delivery](#26-email-system--delivery)
27. [Authoritative Ownership Model](#27-authoritative-ownership-model)
28. [Live Real-Time Message Model](#28-live-real-time-message-model)
29. [Client Architecture & Dual-Client Coexistence](#29-client-architecture--dual-client-coexistence)
30. [Deployment Architecture & Infrastructure](#30-deployment-architecture--infrastructure)
31. [Security Architecture & Validation](#31-security-architecture--validation)
32. [Logging, Diagnostics & Telemetry](#32-logging-diagnostics--telemetry)
33. [Current Known Limitations & Server Edge Cases](#33-current-known-limitations--server-edge-cases)
34. [Current Client Migration Status (React vs Flutter)](#34-current-client-migration-status-react-vs-flutter)
35. [Formulas Reference Guide](#35-formulas-reference-guide)
36. [Data Model & Persistence Relationships](#36-data-model--persistence-relationships)
37. [Developer Guide: Adding Content](#37-developer-guide-adding-content)
38. [Database Migrations & Maintenance](#38-database-migrations--maintenance)
39. [Testing & Quality Assurance](#39-testing--quality-assurance)
- [Appendix A: Galaxy Property Quick Reference](#appendix-a-galaxy-property-quick-reference)
- [Appendix B: Key Source Code Map](#appendix-b-key-source-code-map)
- [Appendix C: Related Documents](#appendix-c-related-documents)

---

## 1. Project Overview & Technology Stack

Sectorum is a persistent, server-authoritative space trading, exploration, combat, colonization, and corporate empire-building game inspired by classic BBS door games (notably TradeWars 2002). Players inhabit **galaxies** (distinct game universes), command customizable **starships**, trade dynamic commodities across hundreds of **ports**, colonize and fortify **planets**, deploy sector **fighters** and **mines**, engage in tactical ship-to-ship and raid **combat**, complete deep multi-stage **quests**, converse with generative **AI NPCs**, form **corporations**, and compete for economic and territorial supremacy.

### Technology Stack Overview

| Layer | Technology | Primary Location | Role & Responsibility |
|---|---|---|---|
| **Classic Client** | Flutter (Web, Desktop) | `sectorum/` | Legacy web client (`game.sectorum.net/old/`). Monolithic game state. |
| **Production Client** | React 18 + TypeScript + Vite + Zustand | `react-client/` | Primary client deployed at `game.sectorum.net/`. Full-viewport cockpit, reactive modular stores. |
| **Desktop Clients** | Tauri v2 + Windows WebView2 | `react-client/src-tauri/` | Shared React app in separate standalone and Steam-enabled builds; the optional Steam bridge does not affect the browser or standalone package. |
| **Backend Server** | ASP.NET Web API 2 + MVC 5 (.NET 4.8) | `SectorumApp/Sectorum/` | Fully authoritative API, command routing, state persistence, exturn engine, admin panel. |
| **Database** | Microsoft SQL Server | `General/dbcreate.txt` | Relational store, stored procedures, transactional concurrency locks, deadlock retries. |
| **Data Directory** | Local File System | `C:\SectorumData\` | File-based runtime config (`sectorum.config`), operational logs, crew profiles, names. |
| **AI LLM Service** | Google Gemini API via Google AI Studio | `AppCode/Services/AiNpcChatService.cs` | Asynchronous generative NPC hail dialogues with character lore dossiers. |
| **Payment & Billing** | Stripe Checkout & Customer Portal | `AppCode/Services/PaymentService.cs` | Private hosted galaxy subscriptions, entitlement syncing, webhook processing. |
| **Email Service** | System.Net.Mail (SMTP) | `AppCode/Services/EmailService.cs` | Account verification tokens, password resets, admin feedback routing. |
| **Marketing & Manual** | Static HTML5 / CSS3 | `website/` | Public Captain's Manual, game overview, release roadmaps. |
| **Ops & Automation** | PowerShell 5.1 / 7+ | `General/*.ps1`, root `*.ps1` | Scheduled exturns, turn ticks, IIS builds, deployment automation. |

General sector telemetry excludes other players' cloaked ships before serialization. Clients also filter cloaked contacts defensively. Both logout-assisted cloaking and the Sector Actions Activate & Exit workflow must receive a successful authenticated activation response before ending the session; Activate & Exit performs a full logout rather than returning to galaxy selection.

---

## 2. Repository Structure

```
Sectorum/
├── sectorum/                         # Flutter classic client
│   ├── lib/
│   │   ├── main.dart                 # Application entry point & route bootstrapping
│   │   ├── sectorum_app.dart         # Flutter app singleton & theme configuration
│   │   ├── sectorum_game.dart        # Monolithic in-game state manager (~3,800 lines)
│   │   ├── galaxy_manager.dart       # API command transport wrapper & response unpacker
│   │   ├── server.dart               # Low-level HTTP POST client & session storage
│   │   ├── models/                   # Client-side domain models mirroring backend entities
│   │   ├── screens/                  # Top-level view screens (home_screen, game_screen)
│   │   ├── managers/                 # Specialized controllers (combat, autopilot, map, casino)
│   │   └── widgets/                  # Modular UI components grouped by display mode
├── react-client/                       # React 18 + TypeScript modern browser client
│   ├── src/
│   │   ├── api/                      # Typed API clients & command transport wrappers
│   │   ├── state/                    # Zustand stores (session, player, sector, ship, navigation)
│   │   ├── components/               # Cockpit views, modals, HUD widgets, starmap
│   │   └── test/                     # Vitest unit and integration suites
│   ├── index.html                    # Modern web client entry template
│   ├── src-tauri/                    # Windows Tauri shell and scoped external-link capability
│   └── README.md                     # React and desktop client development guide
├── SectorumApp/Sectorum/              # ASP.NET Web API backend (.NET Framework 4.8)
│   ├── Controllers/
│   │   ├── ServerController.cs       # Primary gameplay command dispatcher (~3,700 lines)
│   │   ├── AdminController.cs        # MVC web admin panel for operators
│   │   ├── LogoController.cs         # Custom corporate logo upload, approval, and streaming
│   │   └── BillingWebhookController.cs # Stripe webhook receiver & idempotency processor
│   ├── AppCode/
│   │   ├── SectorumApp.cs            # Backend application singleton & service container
│   │   ├── Constants.cs              # Global enumerations, defaults, lore catalogs
│   │   ├── ProtocolCodes.cs          # Authoritative response protocol constants
│   │   ├── CommandArgs.cs            # Pipe-delimited argument parser
│   │   ├── InputValidator.cs         # Parameter security validation & App-Source gates
│   │   ├── GalaxyCache.cs            # In-memory galaxy runtime cache & concurrency locks
│   │   ├── Casino/                   # Casino game abstractions & server-authoritative game implementations
│   │   ├── Database/                 # DatabaseHelper with SQL Server deadlock victim retry
│   │   ├── Models/                   # Domain entities (Player, Ship, Sector, Planet, Port, etc.)
│   │   ├── Services/                 # Authoritative business logic operations (Ops classes)
│   │   └── Util/                     # Pathfinding (Dijkstra), encryption, string tools
│   └── Web.config                    # IIS ASP.NET configuration
├── General/                          # Operations, schema, and documentation assets
│   ├── DEV_DOCUMENT.MD               # [CANONICAL MASTER DEVELOPER REFERENCE]
│   ├── DEV_DOC_REACT_CLIENT.md       # React modern client developer reference
│   ├── CHANGELOG.md                  # Comprehensive chronological change log
│   ├── dbcreate.txt                  # Authoritative SQL Server schema & stored procedures
│   ├── galaxydefaults.txt            # Default galaxy tuning properties
│   ├── STRIPE_HOWTO.md               # Stripe billing setup and deployment manual
│   └── run_exturn.ps1                # Scheduled exturn batch execution script
├── website/                          # Public marketing site and Captain's Manual
└── BaseInstallers/                   # Server bootstrap and IIS deployment scripts
```

---

## 3. High-Level Architecture & Core Principles

```
┌────────────────────────────────────────────────────────────────────────────────────────┐
│                                    CLIENT LAYER                                        │
│  ┌────────────────────────────────────────┐  ┌──────────────────────────────────────┐  │
│  │     React Client (Production)          │  │     Flutter Classic Client (/old/)   │  │
│  │   - game.sectorum.net/                 │  │   - game.sectorum.net/old/           │  │
│  │   - Monolithic SectorumGame State      │  │   - Modular Zustand State Stores     │  │
│  └───────────────────┬────────────────────┘  └──────────────────┬───────────────────┘  │
└──────────────────────┼──────────────────────────────────────────┼──────────────────────┘
                       │ HTTP POST (type___TWALT___args; X-Sectorum-Session header)
                       ▼                                                                  
┌────────────────────────────────────────────────────────────────────────────────────────┐
│                              ASP.NET BACKEND SERVER LAYER                              │
│  ┌──────────────────────────────────────────────────────────────────────────────────┐  │
│  │ ServerController (Command Dispatcher)                                            │  │
│  │   - InputValidator (App-Source, injection defense, argument bounds)              │  │
│  │   - Session Verification (GetUserForGUID -> SectorumUser)                        │  │
│  └───────────────────────────────┬──────────────────────────────────────────────────┘  │
│                                  │ Invokes Operations Layer                             
│  ┌───────────────────────────────▼──────────────────────────────────────────────────┐  │
│  │ Authoritative Services & Ops Layer                                               │  │
│  │   - GalaxyOps, ShipOps, PortOps, PlanetOps, SectorOps, CorporationOps            │  │
│  │   - ShipCombatService, ShipMovementService, ShipDeploymentService                │  │
│  │   - QuestManager, AiNpcChatService, HostilePopulationService, PaymentService     │  │
│  │   - GalaxyCache (Concurrent in-memory cache, transaction locks, battle locks)    │  │
│  └───────────────────────────────┬──────────────────────────────────────────────────┘  │
│                                  │ DatabaseHelper (Bounded Deadlock Retries - Err 1205) 
│  ┌───────────────────────────────▼──────────────────────────────────────────────────┐  │
│  │ Microsoft SQL Server Database                                                    │  │
│  │   - Authoritative Tables: SectorumUser, Player, Ship, Sector, Port, Planet...    │  │
│  │   - Stored Procedures (GetPlayer, SaveShip, MovePlanetAndShipsOnPlanet...)       │  │
│  │   - Ledgers: PortTradeLedger, PortAgreementRun, PortExturnPhaseLedger, ItemRecovery│
│  └──────────────────────────────────────────────────────────────────────────────────┘  │
└────────────────────────────────────────────────────────────────────────────────────────┘
```

### 3.1 Core Architecture Principles

1. **Absolute Server Authority:** All gameplay outcomes—movement validation, combat odds and damage calculation, commodity pricing, inventory adjustments, quest progression, and turn consumption—are calculated and persisted exclusively on the backend server. Clients are purely presentation and command-dispatching layers; client-calculated values are never accepted as authoritative state mutations.
2. **Galaxy-Scoped Persistence:** All gameplay data is partitioned by `GalaxyID`. A single user account (`SectorumUser`) can participate in multiple concurrent public or private galaxies, possessing exactly one `Player` character and commanded `Ship` fleet per galaxy.
3. **Session Token Isolation:** Authentication produces an opaque `SessionGUID` stored on the user record. Every authenticated gameplay command carries it only in `X-Sectorum-Session`; gameplay authorization verifies the active session before resolving the associated player entity.
4. **Idempotency & Concurrency Safety:** Registered economic commands are declared in `MutationRegistry`, require `X-Sectorum-Request-Id`, and execute with serializable row locks plus `EconomicRequestLedger` response replay. Approval decisions and cancellations use the same durable request ledger and lock the relevant ship, player, corporation, and approval rows before changing state. Player state mutations (authoritative web commands, nightly Exturn settlement, turn regeneration, character reset, background combat retaliation, multi-player ship combat, and administrative revival of a target player) coordinate through `PlayerMutationScope`, pairing fast in-process locks with session-scoped cross-process SQL Server application locks (`sp_getapplock` on `Sectorum:PlayerMutation:{GalaxyID}:{PlayerID}`). Multi-player combat (`attackship`, `raidship`, and `attackport`) bypasses the controller's single-player wrapper, locks every human participant in ascending `PlayerID` order, then reloads each player before mutation or full-row persistence. Pure read queries remain lock-free. Player settlement phases use `ClaimToken` fencing; existing port and planet phases retain null tokens and complete within their serializable transactions. `PortTradeLedger` ensures idempotent route settlement, and `ItemRecovery` guarantees safe item recovery escrow.
5. **SQL Server Deadlock Resilience:** High-concurrency operations (such as parallel client movement, port trading, or concurrent exturn execution) utilize bounded retry logic in `DatabaseHelper`. When SQL Server raises deadlock-victim error `1205`, operations are automatically retried up to three times with progressive backoff before reporting an error.
6. **No Pay-to-Win Monetization:** Monetization is strictly confined to player-hosted private galaxy infrastructure. Subscriptions do not confer combat, turn, ship class, or commodity advantages in public galaxies.

---

## 4. Command Protocol & Transport Framing

Sectorum communicates over HTTP using a custom delimited string protocol optimized for BBS-style low overhead and minimal JSON serialization penalties for high-frequency commands.

### 4.1 Request Framing

`POST /server/Command` is the sole command-dispatch route. Session GUIDs are accepted only in `X-Sectorum-Session`, never in URLs or payloads. The body format is:

```
[CommandType]___TWALT___[PipeDelimitedArguments]
```

- **Primary Request Delimiter:** `___TWALT___` (three underscores + `TWALT` + three underscores).
- **Session GUID:** The opaque token issued on login, sent only as `X-Sectorum-Session`.
- **Idempotency Request ID:** Registered economic mutations require `X-Sectorum-Request-Id`. IDs are trimmed, limited to 100 characters, and compared case-insensitively. They are bound to the galaxy, authenticated player, command, and a deterministic SHA-256 hash of normalized arguments. The hash excludes only the transitional body ID used by the two legacy port-offer commands. An identical retry returns the committed response; changed arguments return `IDEMPOTENCY_CONFLICT`.
- **Mutation Policy:** `MutationRegistry.cs` declares authentication, identity source, request-ID policy, mutated entities, transaction owner, POST transport, and post-commit notification policy. `ServerController` rejects client command GET requests, requires `X-Sectorum-Scheduler-Secret` authentication for scheduled maintenance endpoints (`runexturns`, `runexturnswarning`, `runturntick`), and enforces request IDs before dispatch.
- **Pipe Delimiter:** `|` separates command arguments.
- **Command Argument Parsing:** `CommandArgs.cs` parses the argument string into indexed parameters:
  - String parameters: `args.string0` through `args.string9`
  - 32-bit Integer parameters: `args.int0` through `args.int9`
  - 64-bit Long parameters: `args.long0` through `args.long9`
  - Placeholder for empty strings: `_E_` (automatically sanitized to empty string `""`).

### 4.2 Response Framing

Server responses fall into three structural formats:
1. **Single Protocol Code:** A string code such as `1` (SUCCESS), `0` (FAILURE), `NOTENOUGHTURNS`, or `SESSION_EXPIRED`.
2. **Delimited Protocol Tuple:** Compound values separated by `___TW___` (`Constants.TW_SEPARATOR`):
   ```
   [ResultCode]___TW___[DataField1]___TW___[DataField2]...
   ```
   Or pipe-delimited sub-fields: `1|1000|itemBloomMissile`.
3. **JSON Payloads:** Complex nested data (such as `getplayer`, `getsector`, `getshipclasses`, or `getquestsforplayer`) is returned as serialized JSON strings.

Ship ownership approval commands use these response shapes:
- `getshipownershipapprovals` returns a JSON array of pending and recent approval records visible to the requester or the current CEO of the owning corporation.
- `boardship` returns `SHIP_OWNERSHIP_APPROVAL_REQUIRED|[ApprovalID]` when a non-CEO request would change the effective ownership of a corporate ship. No ship or player ownership fields are changed at that point.
- `decideshipownershipapproval` returns `1` on an accepted decision, `SHIP_OWNERSHIP_APPROVAL_EXPIRED` for an expired pending request, or `SHIP_OWNERSHIP_APPROVAL_ALREADY_DECIDED` for a request already finalized.
- `cancelshipownershipapproval` returns `1` when the requesting member cancels a pending request.

Outer Rim exploration and Research commands use these response shapes:
- `getouterrimregion` (`args.long0 = galaxyID, args.long1 = regionID`) returns serialized JSON `OuterRimRegionDto` for the player's active region.
- `getouterrimmap` (`args.long0 = galaxyID, args.long1 = regionID`) returns serialized JSON `OuterRimMapDto` containing sectors, warps, and player survey progress.
- `getouterrimsector` (`args.long0 = galaxyID, args.long1 = regionID, args.int2 = localSectorNumber`) returns serialized JSON `OuterRimSectorDetailDto` for the sector, hiding undiscovered hazards and discoveries until surveyed.
- `getouterrimgateways` (`args.long0 = galaxyID`) returns a serialized JSON array of active `OuterRimGatewayDto` records in the galaxy.
- `traversegateway` (`args.long0 = galaxyID, args.long1 = gatewayID, args.string2 = "Enter"|"Exit"`) transitions the commander and active ship between Core and Outer Rim space; returns `1` on success, or `0` with failure detail.
- `moveouterrimship` (`args.long0 = galaxyID, args.int1 = destinationLocalSectorNumber`) warps to an adjacent local sector along an active warp in the region; returns `1` on success, or `0`.
- `surveyouterrimsector` (`args.long0 = galaxyID, args.int1 = currentLocalSectorNumber`) surveys the active sector, upgrading survey tier and advancing research milestones; returns `1` on success, or `0`.
- `getresearchdashboard` (`args.long0 = galaxyID`) returns serialized JSON `ResearchDashboardDto` with project statuses, requirement tracks, and current research points.
- `startresearchproject` (`args.long0 = galaxyID, args.long1 = projectID`) enrolls the commander in an eligible research project; returns `1` on success, or `0`.

### 4.3 Headers & Security Validation

- **`App-Source` Header:** Clients transmit an application source header. Authenticated clients also transmit `X-Sectorum-Session`; the server rejects command GETs and URL-token authentication for client sessions.
- **Source attribution:** Browser React and standalone Tauri send `P(REACT)`; the Steam-specific Tauri build sends `P(STEAM)`. `InputValidator.ParseClientSource` extracts either through its existing generic `P(...)` parser. This value is client-supplied diagnostic metadata only and never proves Steam identity or grants authentication, authorization, or entitlements. SWARM's existing source restrictions remain unchanged.
- **`X-Sectorum-Scheduler-Secret` Header:** Automated background maintenance tasks (such as Exturns and turn ticks) transmit the configured scheduler secret in this header, authorizing scheduled endpoints without requiring client application source headers or player session GUIDs.
- **Credential Configuration:** Repository configuration files contain blank values for database, SMTP, scheduler, reCAPTCHA API, and Gemini credentials. Supply live values only through the server's machine-local `C:\SectorumData\sectorum.config`; the SQL installer requires `SQL_SA_PASSWORD`, `SECTORUM_DB_PASSWORD`, and `SECTORUM_ADMIN_EMAIL` in its process environment. The log-report scripts also read database and SMTP settings from the machine-local config. Desktop Google OAuth build values are supplied through build-process environment variables. Do not commit `.env` files or populated runtime configuration.
- **CORS:** Browser origins are allowed only when listed in `AllowedCorsOrigins`. The production allowlist includes the Sectorum web origins and the Tauri desktop WebView origin `https://tauri.localhost`. Logo upload and private preview use CORS-allowed `POST`/`GET` requests with `X-Sectorum-Session` and `X-Sectorum-GalaxyID`. Vite's `/api` development proxy remains same-origin and needs no CORS allowance.
- **File Uploads & Private Previews:** Custom corporate logos and avatar files are submitted via multipart HTTP POST with the session GUID in `X-Sectorum-Session`. React fetches private logo previews from the configured API base URL and sends the session GUID in that header; session tokens never appear in URLs.

### 4.4 Authoritative Protocol Response Codes

The table below enumerates all standard response codes defined in `SectorumApp/Sectorum/AppCode/ProtocolCodes.cs` and mirrored across all client implementations:

| Protocol Code | Value | Description / Trigger Condition |
|---|---|---|
| `SUCCESS` | `"1"` | Command executed successfully. |
| `FAILURE` | `"0"` | Generic command failure or invalid parameters. For `moveship`, the server appends pipe-delimited diagnostic suffixes (e.g. `0|NOT_IN_OPEN_SPACE|portID=123|planetID=0|towed=False`, `0|AUTOPILOT_NO_PATH`, `0|PATH_INVALID_WARP`, `0|SHIP_MISMATCH`, `0|AUTOPILOT_RED_SECTOR|sector=N`, and `0|AUTOPILOT_DESTINATION_MISMATCH|requested=N|pathEnd=N`). Clients must match with `startsWith("0")` rather than exact equality. |
| `SESSION_EXPIRED` | `"-12345"` | Session GUID is missing, expired, or invalid. |
| `INVALID_APP_SOURCE` | `"88888"` | `App-Source` header is missing or unrecognized. |
| `NOT_ENOUGH_TURNS` | `"NOTENOUGHTURNS"` | Player lacks the required turns to complete the action. |
| `NOT_ENOUGH_CREDITS` | `"NOTENOUGHCREDITS"` | Ship or player lacks credits for purchase or fee. |
| `INVALID_ITEM` | `"INVALIDITEM"` | Inventory item no longer exists on the current ship for an item sale. |
| `IN_BATTLE` | `"INBATTLE"` | Player is currently locked in combat. |
| `PROTECTED_SPACE` | `"PROTECTEDSPACE"` | Action blocked by Imperial Space or Safe Zone protections. |
| `INVALID_PASSWORD` | `"INVALIDPASSWORD"` | Password mismatch for galaxy join, citadel, or ship boarding. |
| `PASSWORD_LOCKED_OUT` | `"PASSWORDLOCKEDOUT"` | Lockout triggered after 3 consecutive failed password attempts (5-minute cooldown). |
| `TRADE_QTY_FAIL` | `"-999Q"` | Port trade failed due to insufficient commodity quantity. |
| `TRADE_CREDITS_FAIL` | `"-999C"` | Port trade failed due to insufficient credits. |
| `TRADE_ROOM_FAIL` | `"-999R"` | Port trade failed due to insufficient cargo hold capacity. |
| `RETURN_TO_ISSUING_PORT` | `"RETURN_TO_ISSUING_PORT"` | PvE contract claim/cancel attempted away from the originating port. |
| `AI_HAIL_UNAVAILABLE` | `"AI_HAIL_UNAVAILABLE"` | Gemini AI NPC hail service is disabled or unconfigured. |
| `AI_HAIL_RATE_LIMITED` | `"AI_HAIL_RATE_LIMITED"` | Player submitted an AI hail within the 3-second cooldown window. |
| `AI_HAIL_BUSY` | `"AI_HAIL_BUSY"` | Global AI queue has reached its maximum concurrent capacity (32). |

---

## 5. Authentication, Accounts & Sessions

### 5.1 Account Management & Data Architecture

User identity is decoupled from galaxy-specific player characters:
- **`SectorumUser` Table:** Stores account credentials, administrative roles, email verification status, and external identity links.
- **Password Hashing:** Account passwords use versioned PBKDF2-SHA256 hashes through `PasswordHasher`; successful legacy logins upgrade stored hashes. Synthetic neutral accounts receive an inaccessible random password stored as a PBKDF2 hash, and generated alien/pirate ships receive unique random access passwords.
- **Google OAuth Federated Sign-In:** The `/server/GoogleLogin/` endpoint validates Google ID tokens using `Google.Apis.Auth`, including signature, expiry, issuer, and audience. Its audience is the explicit configured allowlist formed by `GoogleClientId` (browser/SWARM) and optional `GoogleDesktopClientId` (standalone Tauri desktop). Standard clients resolve accounts by immutable `GoogleSubject`, then verified email on first login, or provision a new active user; SWARM permits existing accounts, rejects unknown identities before persistence, and applies its admin-or-entitlement access rule after authentication. Browser React/SWARM continue their existing Google Identity Services flows. Tauri uses system-browser Authorization Code + S256 PKCE, random state and nonce, and a single-use callback on a random `127.0.0.1` port; Rust checks callback host/path/state, exchanges the code with the issued Desktop client secret, checks ID-token audience/expiry/issuer/nonce claims, then sends only the ID token to the existing endpoint for cryptographic server validation. Google treats installed-app client secrets as public credentials, so this value is embedded in the package and is supplied through build-process environment variables; never use a Web application client secret.

### 5.2 Session Lifecycle & Persistence

```
Client App Load
  │
  ├─► Check Local Storage for SessionGUID (key: sectorum.react.session or session.json)
  │     │
  │     ├──► Found GUID ──► POST resumesession (GUID)
  │     │                     │
  │     │                     ├──► Valid & within 30 days ──► Load User Data ──► Galaxy Select Screen
  │     │                     └──► Expired / Invalid ───────► Clear Local Storage ──► Login Screen
  │     │
  │     └──► No GUID ─────────────────────────────────────────────────────────────► Login Screen
```

1. **Login:** A successful password or Google login generates a new `SessionGUID` on the `SectorumUser` record and updates `LastLoginDate`. Passwords are verified and stored server-side with PBKDF2; a successful plaintext login upgrades a legacy SHA-1 account. React and Flutter submit the complete password first and, after a generic rejection of a value longer than 25 characters, retry the first 25 characters once for compatibility with the classic Flutter field's historical limit.
2. **Client Persistence:** Native Flutter persists the GUID in `session.json`; React uses its isolated `sectorum.react.session` key and sends it only in `X-Sectorum-Session`; SWARM uses its isolated `sectorum.swarm.session` key, sends the GUID only in that header, and explicitly omits ambient browser credentials on API requests.
3. **Session Resumption:** On application launch or page refresh, the client dispatches `resumesession`. The server verifies that `(DateTime.Now - user.LastLoginDate).Days < SessionTokenTimeout` (default: **30 days**, configured in `sectorum.config`).
4. **Logout:** Dispatches `logout`, best-effort removes the commander from the active galaxy presence cache with `playerleftgalaxy`, and purges all session keys and in-memory caches from local storage.

### 5.3 Account Recovery & Anti-Spam Protections

- **Email Verification:** If `EmailVerificationRequired = true`, newly registered accounts receive a verification email containing a secure token pointing to `/Admin/VerifyEmail?token={token}`. Unverified users cannot join galaxies.
- **Password Storage:** New and upgraded password/security-answer records use versioned `pbkdf2-sha256` with a random salt and 120,000 iterations. Legacy raw SHA-1 and `pbkdf2-sha1` values remain verifiable and upgrade after successful verification.
- **Account Password Length:** Account creation and every password-reset path enforce a maximum of 100 characters on both clients and the server. The classic client's former 25-character field limit remains supported only as a login fallback for affected accounts.
- **Password Reset:** Email recovery uses a dedicated `PasswordResetToken` record containing a PBKDF2 hash of a random secret, purpose, creation/expiry time, user ID, and one-time consumed timestamp. Tokens expire after 30 minutes. Consumption, password replacement, token invalidation, and persisted session invalidation occur atomically; matching in-memory sessions are removed after commit. Reset-email requests are throttled and return a generic response to prevent account enumeration.
- **Retention:** Hourly housekeeping removes consumed/expired reset tokens after one day and completed economic request-ledger rows after 90 days.
- **Account Lockout:** Multiple rapid invalid login attempts trigger rate-limiting guards to prevent credential brute-forcing.

---

## 6. Galaxy Architecture & World Generation (Big Bang)

### 6.1 Galaxy Entities & Properties

A galaxy is an isolated universe instance defined in the `Galaxy` table and configured via key-value records in `GalaxyProperties`:
- **Geometry:** Bounded coordinate space defined by `Cols`, `Rows`, and `MaxRings`.
- **Lifecycle Flags:** `BigBangComplete` (generation finished), `ReadyForJoin` (players permitted), `Locked` / `Closed` / `GameOver`.
- **Elimination Mode:** `Constants.ELIMINATION_MODE_STANDARD` (1), `EASY` (2), `HARDCORE` (3).
- **Tuning Properties:** Copied from `General/galaxydefaults.txt` on galaxy creation into `GalaxyProperties`.

In `galaxydefaults.txt`, a single-token `# name` line starts a property group used as an administration tab. Other `#` lines are comments, including disabled `# property=value` examples, and do not change the active group.

The privileged `eadmc` debug command supports two map-reveal scopes: `mapsectors1-10` creates visited-sector data for sectors 1–10, and `mapgalaxy` does the same for every numbered sector from 1 through the configured `numberOfSectors`. Both remain protected by the server-side privileged-admin gate.

The same privileged debug route accepts `createplanet` with a configured planet-class key. The server validates the key against the active galaxy's planet classes, generates and saves the planet in the current sector, and rejects unknown types.

### 6.2 The Big Bang Generator (`BigBangGenerator.cs`)

World generation is strictly deterministic based on the galaxy's integer `Seed`:
1. **Core Cluster (Imperial Space):** Sectors 1 through 10 are generated inside the central `GalaxyBox` (`TerritoryID = 1`, `Ring = 0`). Sector 1 is initialized with the homeworld planet **Terra** and the primary **Stardock**.
2. **Sector Ring Expansion:** Subsequent sectors are clustered into concentric `GalaxyBox` structures expanding outwards up to `MaxRings` until `NumberOfSectors` is satisfied.
3. **Warp Network Generation:** Symmetrical intra-box warps are generated, followed by inter-box connecting bridges. A configurable percentage of warps are rendered one-way (`oneWaySectorPct`), and two-way wormholes are placed per `wormholeChance`.
4. **Port Allocation:** Ports are distributed across sectors per `NumberOfPorts` adhering to the weighted classification distribution (`PORT_CLASSIFICATION_PERCENTAGES`).
5. **Planet Placement:** Planets are seeded across sectors based on `planetsPerGalaxyPct`.
6. **Alien Homeworlds & Territories:** 10 distinct alien species territories are carved out in outer sectors (`TerritoryID > 1`), and initial homeworld planets are established.
7. **Special Port Injection:** Exactly one **Lenny's Repo Depot**, **Artifact Exchange**, and **Void Market** (Smuggler's Den) are guaranteed placement outside Imperial Space.
8. **Graveyard Sector:** Sector `-1` (`SECTOR_TYPE_RESTRICTED`) is created to hold destroyed hulls and out-of-play assets.

---

## 7. Navigation, Movement & Starmap

### 7.1 Movement Modes & Mechanics

Actionable sector-entry states for defensive fighters, toll fighters, and stay-or-retreat hazards are retained in the movement store and shown as a blocking decision dialog. Reloading a player with a pending actionable entry report reconstructs that dialog instead of acknowledging and clearing the report automatically. The server rejects attempts to clear an actionable report and uses the ship's persisted entry status—not the client-supplied phase—when continuing resolution.

```
Player Action: Move Ship to Destination Sector
  │
  ├─► Check Turns Left >= turnsPerWarp (modified by Chief Engineer / Nebular Prism)
  ├─► Check Fuel Holds >= fuelCost
  ├─► Check Destination is Connected via Warp (or Worm Drive jump)
  │
  ▼
Server: ShipMovementService.ExecuteMove()
  │
  ├─► Deduct Turns & Fuel
  ├─► Update Ship CurrentSectorNumber & LastSectorNumber
  ├─► Move Towed Ships (if any)
  ├─► Execute Sector Entry Lifecycle (Sector.ProcessSectorEntry):
  │     1. Navigation Hazards Check (Hull damage vs Helmsman / Scanner)
  │     2. Defensive Fighters Challenge (Fight / Pay Toll / Retreat)
  │     3. Toll Fighters Challenge (Pay Toll / Attack / Retreat)
  │     4. Sentry Mines Detonation (50% detonate; Sentry damage vs Shields/Hull)
  │     5. Tracking Mines Attachment (Attaches tracker to hull)
  │     6. Stay-or-Go Final Confirmation Prompt
  │
  ▼
Commit Sector & Ship State to DB -> Return Sector Payload & Entry Report
```

- **Manual Warp (`moveship`):** Moves between adjacent warp-linked sectors. Turn cost is `ShipClass.TurnsPerWarp` minus 1 if `crewChiefEngineer` is equipped, minus 1 if `artifactNebularPrism` is equipped (both stack, minimum 1 turn).
- **Towing Movement:** Towing an unmanned vessel costs: `(TowingShip.TurnsPerWarp + TowedShip.TurnsPerWarp) - (ChiefEngineer + NebularPrism discounts)`.
- **Fedspace Ship Limits:** Active commanders can freely navigate into and through Federation sectors (1–10). Federation regulations enforce capacity limits (`fedspaceShipLimit`, default: 10 ships in open space) by relocating unpiloted or excess hulls when commanders log out, leave the galaxy, switch ships, or during nightly Exturn sweeps. Relocated pilots receive an informative `ShowAtLogin` notice at their next login.
- **Planet Worm-Drive Jumps (`MovePlanetAndShipsOnPlanet`):** Moves an entire planet along with all landed vessels and their pilots to a target sector. Serialized under `GalaxyCache.GetPlanetLocationLock`. Active trade agreements are broken upon planet jump. If the planet is an alien homeworld, `AlienClass.HomeworldSectorNumber` is atomically updated within the stored procedure transaction and in-memory cache to ensure quest discovery credits map to the destination sector.
- **Autopilot:** Automatically navigates multi-hop paths using server-side breadth-first shortest-path calculations across explored/visited sectors. `getshortestpath` accepts an optional `allowRedSectors` flag; by default, the server removes the requesting player's `MapNote.badSector` entries from intermediate route candidates while still permitting the requested endpoint. Standard mode may stop at ships, ports, and planets; Express mode skips those ordinary points of interest. Both modes still resolve damaging entry hazards such as mines, fighters, and navigation hazards, with unresolved fighter attacks returned for player action before the route can continue. Roaming-hostile warnings are scheduled only when autopilot stops at a sector or reaches its final destination, so Express does not surface delayed warnings for hostile ships it passed en route. The active React client preserves the remaining route and shows the battle report before asking whether to continue.
- **Danger map-note execution guard:** `moveship` carries both `allowRedSectors` and `requestedDestinationSector`. Before every Standard or Express hop, `ShipMovementService` reloads the player's red map-note sectors and checks the next sector before entry. A red endpoint is exempt only when it is the original requested destination and the validated remaining path terminates there; being the last item in a stale or altered path is not approval. An unapproved red hop returns `FAILURE|AUTOPILOT_RED_SECTOR|sector=N`, and a path whose terminal item differs from the requested destination returns `FAILURE|AUTOPILOT_DESTINATION_MISMATCH|requested=N|pathEnd=N`. The active React client exposes route-level permission, final-Danger confirmation, and explicit continuation after a server halt. The legacy duplicate `ShipOps` movement implementation is intentionally unchanged.
- **Manual Danger warnings:** React uses the same personal `MapNote.badSector` data for direct Warp, Celestial Compass, Worm Drive, and starmap movement. The first marked sector in the requested movement is shown in a confirmation modal; confirming applies only to that request. Green, Yellow, and no-note sectors retain existing behavior.

### 7.2 Sensor Scanners & Anomaly Detection

| Scanner Type | Turn Cost | Description & Capabilities |
|---|---|---|
| **Gravity Scanner** | **0 turns** (Always Free) | Detects mass signatures and anomalies in adjacent sectors. |
| **Spectrographic Scanner** | 1 turn | Full sector scan revealing NavHaz, port ownership/docked counts, planet classes and defenses, debris counts/ownership, and ship ownership, location, and state. |
| **Subspace Probe** | 1 turn | Remote long-range sector reconnaissance; destroyed if hostile defenses engage it. |
| **Nav Sentinel** | 0 turns | Passive scanner integrated with autopilot to trigger evasive halts on hazards. |

The React spectrographic result view renders the complete structured sector payload instead of only listing object names. It preserves Caprica quest visibility rules while presenting port, planet, ship, and sector-item metadata in readable result rows. Planet citadel levels also expose the corresponding unlocked capabilities (Vault, Fighters, Ion Cannons, Planetary Shields, and Tractor Beam) when the server makes the data visible.

Adventure and NavHaz investigations use a two-stage modal state: acceptance is disabled while the command is in flight, a successful response immediately shows the reward, and the confirmed 50-turn/100-XP outcome is reflected in the React player header before the authoritative player/sector reload completes. The server rejects a previously explored NavHaz sector before deducting turns, protecting both the React and Flutter clients from duplicate charges.

#### Authoritative Gravity Scan Density Formula
`PerformScan` computes sector mass density additively:
- **Navigational Hazard:** $+21$ density per 1% hazard rating.
- **Port / Spaceport:** $+100$ density.
- **Planets:** $+500$ density per planet.
- **Sector Items:** Marker Beacon ($+1$), Sentry Mine ($+10$), Deployed Fighter ($+5$), Pirate Nest / Alien Outpost ($+75$), Hidden Cache ($+25$ $\rightarrow$ **ANOMALY**).
- **Ships:** Manned Ship or Alien ($+40$), Unmanned Ship ($+38$), Tracking Mine ($+2$ $\rightarrow$ **ANOMALY**), Cloaked Ship ($+0$ $\rightarrow$ **ANOMALY**).

### 7.3 Unified World Location Architecture & Outer Rim Regional Navigation

Prior to version 2.4.0, player and ship positions were represented solely by integer sector numbers within the core galaxy grid. Version 2.4.0 establishes the generalized `WorldLocation` model (`WorldLocation.cs`), expanding spatial coordinates across distinct cosmic domains:
- **`LocationType` Enum:** `Core` (canonical galaxy grid, 1..N), `OuterRim` (temporary procedurally generated deep-space regions), `Gateway` (transitional warp conduits linking Core to Outer Rim), `DeepSpace`, and `AnomalySite`.
- **Database Concurrency & Check Constraints:** `dbo.Player` and `dbo.Ship` enforce strict mutual exclusivity:
  - `CHK_Player_CurrentLocation` / `CHK_Ship_CurrentLocation`: If `LocationType = 'Core'`, `CurrentSectorNumber` must be populated while `CurrentOuterRimRegionID` and `CurrentOuterRimSectorNumber` must be `NULL`. If `LocationType = 'OuterRim'`, `CurrentSectorNumber` must be `NULL` while `CurrentOuterRimRegionID` and `CurrentOuterRimSectorNumber` must be populated. Similar check constraints guard `LastLocationType` and last location coordinates.
  - Stored procedures (`SavePlayer`, `SaveShip`, `MovePlanetAndShipsOnPlanet`) clear the inactive coordinate columns before persistence, ensuring atomic transitions and preventing schema-check violations.
- **Ancient Gateways:**
  - Situated in core sectors, linking to active temporary `OuterRimRegion` entities.
  - The Galaxy Director can queue one `CREATE_OUTER_RIM` proposal when no region is queued or active and the seven-day recovery period has elapsed. It chooses an approved theme (`Ruins`, `Nebular`, `Biohazard`, or `MachineGraveyard`) and a 3–5 day duration; it does not choose a sector or generate topology. The theme weights procedural hazard types and ruin probability. The accepted event and `OuterRimDirectorSchedule` row are committed together. During the next Exturn, `OuterRimService.ProcessExturnLifecycle` rechecks the open-region and recovery guards, selects an unoccupied safe core sector, and creates the region, topology, gateway, schedule activation, event activation, and public opening log atomically. Failed activation leaves the schedule queued for a later Exturn retry.
  - During Exturn, regions within 24 hours of expiry receive a one-time public closing notice. Expired or gateway-less regions are collapsed and stranded ships/commanders are evacuated atomically; the schedule is completed in the same transaction. The collapse time starts the seven-day recovery period. A region opening and a closing warning are also sent through the galaxy alert channel, and the client shows a live countdown while exploring or inspecting a gateway.
  - Traversal via `traversegateway` requires that the commander and active vessel are co-located in open space, not docked at a starport, not landed on a planetary surface, not participating in an active tow link, and have resolved any pending sector-entry encounters.
  - Gateway crossings update current and previous locations atomically and increment the gateway's usage telemetry.
- **Outer Rim Movement & Surveying:**
  - Movement within a region (`moveouterrimship`) follows local sector numbering (1..M) along validated `OuterRimWarp` paths. Standard warp turn costs apply.
  - Fog of War: Unknown sectors reveal outbound warps but keep hazard ratings and anomaly discoveries hidden until entered or surveyed.
  - Deep-Space Surveys (`surveyouterrimsector`): Commanders can execute sector surveys to reveal hazards and phenomena. Operating a Spectrographic Scanner records an analyzed tier and unlocks anomaly milestone progress for the commander's active research project.

---

## 8. Turn Tick, Daily & Exturn Systems

### 8.1 Turn Regeneration Ticks (Every 30 Minutes)

Turns are the fundamental action currency of Sectorum. Turn replenishment executes every 30 minutes via `run_turn_tick.ps1` calling `GalaxyOps.RunTurnTick()`:
- **Calculation:** `TurnsPerTick = turnsPerDay / (1440 / turnRegenIntervalMinutes)`. Default: 2,000 turns/day at 30-min intervals $\rightarrow$ **+41 turns per tick**.
- **Turn Cap:** Turns accumulate up to `maxTurnBank` (default **4,500 turns**). Excess turns are discarded.
- The worker takes the player mutation scope before reloading and saving each player. If the 30-second lock budget expires, it skips that player's update, logs the skip, and broadcasts a notice rather than saving without the lock.
- **Periodic NPC Movement:** Turn ticks also trigger opportunistic relocations for roaming unique NPCs (**Tinfoil Tom** in sectors 1–100 and **Blorp** in sectors 1–300).

### 8.2 The Daily Exturn Engine (`RunGalaxyExturn`)

Exturns represent the authoritative daily economic, planetary, and NPC simulation cycle. An exturn runs 1, 2, or 4 times per day (`exturnsPerDay`) with a fractional multiplier `exturnPct` ($1.0$, $0.5$, or $0.25$).

```
                      GALAXY EXTURN EXECUTION PIPELINE
                      
  ┌─────────────────────────────────────────────────────────────────────────┐
  │ 1. Reset Galaxy Cache & Lock Exturn State                               │
  ├─────────────────────────────────────────────────────────────────────────┤
  │ 2. Sector Exturn Phase (Database-backed phase boundaries):               │
  │    - PORT_PROGRESS: Construction, capacity & productivity upgrades     │
  │    - PORT_DIRECTIONAL_ECONOMY: Commodity production & consumption       │
  │    - PLANET_PRODUCTION_AND_AGREEMENTS: Births, deaths, commodity output,│
  │      deferred trade agreement execution & treasury settlement           │
  │    - PLANET_PRODUCTION_WITHOUT_PORT: Standalone planet production       │
  ├─────────────────────────────────────────────────────────────────────────┤
  │ 3. Player Exturn Phase (PLAYER_SETTLEMENT):                             │
  │    - Bank tax deduction (5% over 1,000,000 credits for positive players)│
  │    - Casino loan interest accrual & Lenny debt countdowns               │
  │    - Automated trade route and colony route execution                   │
  ├─────────────────────────────────────────────────────────────────────────┤
  │ 4. Imperial Space & Towing Phase:                                       │
  │    - Idle unmanned ships in Imperial Space towed to connected sectors   │
  │    - Excess ships over fedspaceShipLimit in sectors 1–10 relocated      │
  ├─────────────────────────────────────────────────────────────────────────┤
  │ 5. Cleanup & Evacuation Actions:                                        │
  │    - Purge ordinary GalaxyLog (>5 days); return-news GalaxyLog (>30 days)│
  │      ErrorLog (>7 days), and Bounties (>14 days)                        │
  │    - Expire derelict jettisoned cargo and temporary beacons             │
  │    - Expire Outer Rim regions & gateways; atomically evacuate stranded  │
  │      ships and commanders to verified core sectors                      │
  ├─────────────────────────────────────────────────────────────────────────┤
  │ 6. Ship Cloak Phase: Deduct fuel for active cloaks; decloak empty ships │
  ├─────────────────────────────────────────────────────────────────────────┤
  │ 7. NPC Simulation Phases:                                               │
  │    - Alien Exturns: Replenish trade goods (50%), reconcile roaming aliens│
  │    - Pirate Exturns: Revive dead pirates in nests, move live pirates    │
  │    - Police Exturns: Return stray police to rings 0 & 1; max shields    │
  │    - Karen Exturns: Patrol Ring 1 in The Entitlement Express            │
  │    - Scraps Exturns: Patrol Ring 0 in Scraps; repair simulation         │
  │    - Tinfoil Tom Exturns: Relocate / revive in sectors 1-100            │
  │    - Blorp Exturns: Relocate / revive in sectors 1-300 (Family Truckster)│
  ├─────────────────────────────────────────────────────────────────────────┤
  │ 8. Update Achievements, Leaderboards & Game Statistics                  │
  ├─────────────────────────────────────────────────────────────────────────┤
  │ 9. Increment Galaxy Age (age += exturnPct) & Broadcast exturncompleted  │
  └─────────────────────────────────────────────────────────────────────────┘
```

> [!IMPORTANT]
> **Silent NPC Relocations During Exturn:** When NPCs, Aliens, Pirates, and unique characters are relocated during Exturn or 30-minute turn ticks, their positions are updated directly in SQL Server and the cache. They **do not** emit real-time live sector entry movement messages (`newplayermessage`) to players currently logged into those destination sectors. Players observe newly relocated NPCs upon their next sector scan or movement action.

### 8.3 Player Settlement Concurrency & Lock Architecture
Player settlement (`PLAYER_SETTLEMENT`) runs per active player during Exturn Phase 3. To eliminate multi-session blocking chains without compromising state serialization:
1. **Cross-Process Application Lock:** Before processing a player, the worker acquires a session-scoped SQL Server application lock via `sp_getapplock` on resource `Sectorum:PlayerMutation:{GalaxyID}:{PlayerID}` (coordinated via `PlayerMutationScope`), paired with the in-process `MutationRegistry.GetPlayerMutationLock` monitor. Web commands modifying player state, turn ticks, character resets, administrative revival of the selected target, and background combat retaliation acquire this same scope. Player rows are reloaded after acquiring the scope, and the local cache is refreshed before releasing it, so a snapshot taken before a competing command cannot overwrite newer state.
2. **Short Claim Transaction (< 3 ms):** In a short serializable transaction, the caller verifies the player row with `UPDLOCK, HOLDLOCK` and calls `dbo.ClaimExturnPhase`, which rejects completed phases and unresolved tokened player claims. It stores a unique opaque `ClaimToken` for `PLAYER_SETTLEMENT`. Existing port and planet phases use null claim tokens and retain their existing transaction-scoped retry behavior.
3. **Unenlisted Simulation Execution (~17s):** `player.DoExturn` executes commodity trading, route settlements, loan interest, and bank taxes with no long-lived outer SQL transaction or data locks spanning the simulation. Some Exturn actions issue their own short SQL saves, which can commit before the phase finishes.
4. **Short Persist & Complete Transaction (< 5 ms):** Upon simulation completion, a second short transaction applies date decay, saves the final player snapshot, and calls `dbo.CompleteExturnPhase` to mark the phase completed. Completion must match the worker's `ClaimToken`; a mismatch rolls back this final transaction. Earlier action-specific saves made during `DoExturn` are outside that transaction and may remain if the phase fails. `dbo.ReleaseExturnPhaseClaim` marks the phase `FAILED` strictly matching the worker's token. Since some actions are not idempotent, tokened interrupted or failed player claims are not automatically reclaimed; the failed Exturn requires operator review and reconciliation before an explicit claim reset.
5. **Towing Query & Covering Index:** `dbo.GetShipsNeedingToBeTowed` explicitly filters `p.GalaxyID = @GalaxyID` and utilizes the nonclustered covering index `UX_Player_PlayerID (PlayerID) INCLUDE (GalaxyID, PlayerName, Alignment)` to eliminate heap table RID lookups and object-level shared locking.

### 8.4 Server Scheduled Cadence
Sectorum executes three independent background scheduled operations via Windows Task Scheduler and authenticated endpoints:
1. **Turn Tick (`run_turn_tick.ps1`):** Runs every 30 minutes (`runturntick`). Regenerates player turn banks and executes minor NPC wander ticks.
2. **Exturn (`run_exturn.ps1`):** Runs once daily at midnight on the Windows host's local Task Scheduler clock (`runexturns/full`). The PowerShell job uses `Get-Date`; it does not convert the trigger to UTC. Executes major world simulation, commodity production, planetary growth, interest/tax calculations, and deep NPC reconciliations.
3. **AI Galaxy Director (`run_galaxy_director.ps1`):** Runs at **04:00, 08:00, 12:00, 16:00, 20:00** on that same local Task Scheduler clock (`rungalaxydirector`). It sends the scheduled local wall-clock timestamp to the server; midnight remains reserved for Exturn. Evaluates a curated snapshot and proposes structured server-authoritative events.

---

## 9. Player Progression, Levels & Alignment

### 9.1 Experience & Progression

Experience (XP) measures player accomplishment and unlocks character levels.
- **XP Gains:** Successful combat victories, port robberies, planet colonization, quest completions, and PvE objective destructions.
- **XP Penalties:** Failed port robberies or heist arrests (`robFailXPLoss`, `stealFailXPLoss`).

### 9.2 Alignment Tracks

Alignment ranges from $-1000$ (Extreme Outlaw) to $+1000$ (Galactic Saint):
- Attacking peaceful traders, stealing cargo, robbing ports, or deploying Red Matter shifts alignment towards **Evil**.
- Destroying pirates, honoring police bounties, and eliminating hostile aliens shifts alignment towards **Good**.

### 9.3 23-Tier Level Progression Table

| Level | Good Title | Evil Title | XP Threshold |
|---|---|---|---|
| **1** | Recruit | Troublemaker 3rd Class | $0$ |
| **2** | Private | Troublemaker 2nd Class | $4$ |
| **3** | Corporal | Troublemaker 1st Class | $8$ |
| **4** | Sergeant | Space Punk | $16$ |
| **5** | Lieutenant | Outlaw | $32$ |
| **6** | Captain | Smuggler | $64$ |
| **7** | Major | Renegade | $128$ |
| **8** | Colonel | Marauder | $256$ |
| **9** | Brigadier | Pirate | $512$ |
| **10** | General | Pirate Captain | $1,024$ |
| **11** | Marshal | Warlord | $2,048$ |
| **12** | Commander | Dreadlord | $4,096$ |
| **13** | Admiral | Master of the Void | $8,192$ |
| **14** | Vice Admiral | Shadow Overlord | $16,384$ |
| **15** | Rear Admiral | Galactic Scourge | $32,768$ |
| **16** | Fleet Admiral | Void Ravager | $65,536$ |
| **17** | Galactic Admiral | Star Destroyer | $131,072$ |
| **18** | Galactic Commander | Cosmic Terror | $262,144$ |
| **19** | Galactic President | Universal Despot | $524,288$ |
| **20** | Galactic Leader | Cosmic Tyrant | $1,048,576$ |
| **21** | Galactic Hero | Galactic Arch-Nemesis | $2,097,152$ |
| **22** | Galactic Legend | Void Incarnate | $4,194,304$ |
| **23** | Good Trans-Dimensional Being | Evil Cosmic Horror | $999,999,999$ |

### 9.4 Rookie Protection (Federation Flight Permit)

Active across all galaxies to safeguard new commanders:
- **Eligibility:** Account age $< 48$ hours (`rookieProtectionDurationHours`), Level $\le 5$ (`rookieProtectionMaxLevel`), and $|\text{Alignment}| \le 100$.
- **Protections:** Immunity against PvP ship combat, raids, colonist attacks, and aggressive sector mines. Rookie protection is automatically forfeited if the player attacks another real player.

---

## 10. Ships, Classes & Vessel Telemetry

### 10.1 Ship Classes & Attributes

Every vessel belongs to a `ShipClass` defining its structural limitations:
- **Base Attributes:** `MaxHolds`, `MaxFighters`, `MaxShields`, `TurnsPerWarp`, `OffensiveOdds`, `ShipBaseCost`, `Purchasable`.
- **Capability Flags:** `WormDrive`, `LongRangeScan`, `PlanetScanner`, `PhotonMissiles`, `StealthCapable`, `MaxRedMatterDevices`.
- **Class Catalog:** Includes standard vessels (e.g., *Scout Marauder*, *Wayfarer*, *Nebula Sprinter*, *Huntsman*, *Galactic Marauder*, *Executive Leviathan*) and unique hulls (*The Entitlement Express*, *Scraps*, *The Great Cursor's Vessel*, *The Family Truckster*).

### 10.2 Vessel States & Statuses

- **Piloted vs Unpiloted:** A player commands exactly one active piloted vessel (`Player.CurrentShipID`). Other vessels owned by the player or corporation sit parked in sectors or landed on planets as unpiloted assets (`piloted = false`).
- **Disabled Hulls:** When ship hull/shield integrity is reduced to the disable threshold in combat, the vessel is marked `Disabled = true` and `Piloted = false`. Disabled hulls cannot maneuver, jump, or fire weapons until repaired at a Stardock.

### 10.3 Cargo Holds, Credits & Installed Equipment

- **Cargo Holds:** Dedicated capacity for commodities (Fuel Ore, Organics, Equipment, Colonists).
- **Ship Credits vs Bank Credits:** Credits earned in flight reside on the active ship. Destruction without an escape pod explicitly forfeits carried credits; an escape pod carries them into the pod, then the free Pulse Explorer pity ship can inherit them. Selling a hull adds its remaining `Ship.Credits` to the active ship's sale payout. These operations do not change `Player.BankCredits`. Players can safeguard credits by depositing them into `Player.BankCredits` via Starport Banking.
- **Inventory Items:** Specialized equipment, crew officers, artifacts, and weaponry installed on the hull. Crew entries are displayed in `Role (Name)` format across Ship Ops and inventory pickers, and artifacts strip redundant `Artifact` prefixes in player-facing labels. Officers are hired at Stardock in **The Rebel Android** tavern (daily merc roster, one hire per player per day) and can also be obtained from sector adventures, quest rewards, Union Voucher redemption, or Artifact Exchange destruction-recovery buyback.

---

## 11. Ship Operations, Transfers & Towing

### 11.1 Ship Boarding & Access Passwords

- **Corporate Ship Ownership Display:** When `OwningCorporationID > 0`, effective ownership belongs to the corporation rather than individual pilots. Sector entity grids display the corporate name (`[<CORP NAME>]`), and ship contact dialogs show `OWNER: <CORP NAME>` without personal owner attribution for unmanned hulls. When a corporate vessel is piloted, a separate `PILOT: <name>` attribute identifies the active captain while keeping corporate ownership authoritative.
- **Boarding (`boardship`):** Pilots can switch command between owned or same-corporation vessels that share the same sector and exact port/planet/open-space location. For authorized owners (corporate hulls belonging to the player's corporation or personal hulls belonging to the player), no access code is required; the primary `BOARD` action preserves current ownership and password without prompts. Changing ownership (`CLAIM PERSONAL` for corporate hulls or `CLAIM CORPORATE` for personal hulls) is an explicit secondary choice that clears the ship password. When boarding an unowned or captured ship, commanders choose to claim it as **Personal** or **Corporate** and enter the access code if protected. Claims are persisted via `OwningCorporationID`.
- **Ship Access Codes:** The commander can set, change, or clear the current ship's alphanumeric password via `setshippassword`; the React Ship Ops **Security** tab exposes these actions and shows an unprotected-ship warning in the persistent header. The browser never receives the secret value: serialized protected ships expose `LOCKED`, and React hashes a trimmed entered code as SHA-1(password + owning player ID) before boarding, towing, or password updates. Personal hull owners may manage their own password; corporate hull password changes and clears are restricted to the corporation CEO, with the server re-reading corporation leadership before mutation and returning the existing `FAILURE` response to unauthorized callers. The legacy `boardship.newPassword` argument follows the same CEO-only rule, including `CLEAR`. Same-corporation members bypass password checks if the ship is claimed as Corporate. A corporate captain change preserves the password because the effective corporate owner is unchanged. Personal/corporate ownership transitions and captured-vessel claims clear the old password; an unchanged owner clears it only through an explicit password-clear command.
- **Corporate ownership approval:** If boarding a corporate ship would change its effective owner, a non-CEO receives `SHIP_OWNERSHIP_APPROVAL_REQUIRED|[ApprovalID]` and the server creates a 72-hour `PENDING` record without changing the ship. The owning corporation's current CEO can approve or reject the request from the React Corporation → Management queue; the requester can cancel it. Approval is bound to the ship, owning corporation, requested ownership mode, and authorizing CEO. A retry consumes a still-valid approval atomically only when those authoritative values still match; CEO changes, ship changes, expiry, rejection, cancellation, and already-consumed requests cannot be replayed as authorization. Same-corporation boarding with corporate ownership remains immediate and preserves the existing password.
- **Ship Contact action states & telemetry:** React keeps BOARD and TOW visible for every non-self ship contact. When the server-side eligibility checks reject an action, the control remains visible but disabled and its tooltip identifies the reason, including piloting, location, or an existing tow relationship. If the player carries the Voltaic Stone artifact (`artifactVoltaicStone`), the server delivers unhidden telemetry and React automatically marks encountered vessels as scanned, displaying full shields, fighters, holds, and inventory without requiring a manual scanner. Alien ship contacts expose a TRADE action that opens Alien Commerce for purchasing species trade goods ($10,000) and selling sought commodities ($25,000).

### 11.2 Ship-to-Ship Inventory Transfers

`transferinventorybetweenships` allows moving assets between two co-located ships owned by the player or their corporation:
- **Co-location Authority:** The server requires matching sector, port, and planet IDs. Open-space ships must both be undocked and not landed; docked or landed ships can transfer only with another ship at that exact location. React exposes both transfer directions, while the server remains authoritative.
- **Individual Transfers:** Transfer credits, fuel, organics, equipment, colonists, or specific inventory items from the React picker’s grouped and player-facing sorted rows. Groups identify Credits, Fighters & Shields, Crew, Artifacts, Commodities, trade goods, and portable equipment; crew entries show function first with the crew name in parentheses. `SEND` and `RECEIVE` tabs identify the source and destination, and selected-item details are shown instead of raw keys in the transfer UI.
- **Combat Stores:** Fighters and shields use the same ship-to-ship transfer command and are capped by the destination hull's class capacity. React exposes both as scalar transfer rows.
- **Planet Inventory:** Owners and same-corporation members can move supported crew, artifacts, trade goods, and portable equipment between a landed active ship and the planet through `transferinventorybetweenshipandplanet`. Each request is limited to 100 items by the server and the React control.
- **Mass Transfer ("ALL CONTENTS"):** Transfers available fuel, organics, equipment, colonists, fighters, shields, moveable inventory items, and credits in a single automated sequence. Commodity holds are planned first, combat stores and moveable items follow, and credits move last. Non-removable items (scanners, escape pods, drives, and other hull-bound systems) remain permanently anchored to their original hull and are excluded from the transfer list.

### 11.3 Towing Mechanics

- **Towing (`towship` / `releasetow`):** The commanded vessel can tow one co-located target at the same exact sector, port, and planet IDs; the current `ShipOps.TowShip` path permits the target to be piloted or unpiloted, requires no existing tow relationship, and checks the target password when the target is not disabled. Members of the target ship's owning corporation and personal hull owners bypass access code checks on both client and server when towing their own vessels. Note: Any SQL mutations to `TowingShipID` or `BeingTowedByShipID` must explicitly synchronize with the global server memory cache (`player.ships`) to prevent stale object references from silently reverting the tow state.
- **Towing cleanup on loss:** When a towing or towed ship is destroyed, disabled, or its pilot escapes in an escape pod, `Player.DoShipDestroyedOrDisabled` clears both sides of the relationship before deleting or deactivating the affected hull. A targeted SQL Server update clears the lost ship and every row that references its `ShipID`, rather than relying on sector coordinates, cloaking filters, or a player/sector cache; all matching cached pointers are then cleared as well.
- **Movement Multiplier:** Towing increases warp turn costs. Towed vessels share the towing vessel's physical sector throughout warp transitions.
- **Fedspace Ship Limits & Relocation:** Federation space (sectors 1–10) enforces a ship limit per sector defined by `fedspaceShipLimit` (default: 10 ships in open space). Sector navigation into Fedspace is never blocked for active commanders. Instead, when a sector is over capacity, Federation Traffic Control automatically relocates unpiloted or excess hulls to available sectors within Fedspace (1–10) or connected outer sectors:
  - When a commander logs out or leaves the galaxy (`playerleftgalaxy`).
  - When a commander switches or boards a new ship in Fedspace (`boardship`), leaving an unpiloted vessel in open space.
  - During Exturn Phase 4 automated traffic-control sweeps.
  Affected commanders receive a `ShowAtLogin` GalaxyLog notification describing the relocation and destination sector when they next log in.

---

## 12. Sector Assets: Fighters, Mines & Beacons

Players deploy tactical assets into sectors via `deployitem` / `recoveritem`. A sector may contain at most one active Marker Beacon; the server rejects additional deployment attempts with `BEACONALREADYDEPLOYED`.

```
                               SECTOR ASSET DEPLOYMENTS
                               
  ┌───────────────────────┐   ┌────────────────────────┐   ┌────────────────────────┐
  │   DEPLOYED FIGHTERS   │   │      SECTOR MINES      │   │     MARKER BEACONS     │
  ├───────────────────────┤   ├────────────────────────┤   ├────────────────────────┤
  │ - Defensive:          │   │ - Sentry Mines:        │   │ - Emits navigation tag │
  │   Challenges all non- │   │   50% detonate on      │   │   visible on Starmap   │
  │   friendly ships      │   │   entry, dealing heavy │   │ - Permits Worm Drive   │
  │ - Toll:               │   │   shield/hull damage   │   │   jumps into Imperial  │
  │   Demands credit toll │   │ - Tracking Mines:      │   │   Space for authorized │
  │   or engages combat   │   │   Attaches covert      │   │   commanders           │
  │ - Offensive:          │   │   beacon to hull for   │   │ - Corporate shared     │
  │   Attacks target ships│   │   fleet tracking       │   │   ownership support    │
  └───────────────────────┘   └────────────────────────┘   └────────────────────────┘
```

- **Deployment Restrictions:** Deployed weapons are strictly prohibited in Imperial Space (sectors 1–10), Safe Zones, and Special Port sectors. Illegally placed armaments are decommissioned by authorities.
- **Corporate Asset Management:** Assets deployed with `OwningCorporationID` can be managed, recovered, or reconfigured by any member of the corporation.
- **Sector Ownership Display:** Sector entity cards use the sector-item ownership marker to label corporate fighters and sentry/tracking mines as `CORP: <name>` instead of the responsible captain; corporate planet summaries use the same label from `OwningCorporationName`.
- **Sentry Mine Resolution:** For stacks larger than one, the server detonates `floor(undamaged mines × sentryMineDamageRatio / 100)` and applies `detonations × sentryMineDamage` as raw damage before target-specific reductions. A single undamaged mine instead makes a random percentage roll. The React deployment dialog previews this behavior for the resulting same-ownership stack.

---

## 13. Combat, Raids & Destruction Recovery

### 13.1 Combat Flow & Calculations

Ship combat is resolved entirely server-side in `ShipCombatService.cs`:
1. **Initiation (`attackship`, `raidship`, `attackport`):** `attackship` costs `turnsToAttack` (default 5 turns); ship raids use the same attack-turn cost, and port attacks use `turnsToAttackPort`. Participants must satisfy the applicable location and protection rules.
2. **Location Rules:** Open-space combat requires both ships to be undocked and not landed. Ships docked at ports cannot be attacked or raided. Planet combat requires both ships on the same planet surface, with neither ship inside the citadel; successfully claiming a planet evicts hostile landed ships to orbit.
3. **Combat Odds:** Determined by `AttackerShipClass.OffensiveOdds` + Tactical Officer bonus ($+0.5$).
4. **Damage Resolution:** Laser cannon and fighter barrages deplete defending shields first, then fighters, and finally hull armor.
5. **Disabling Hull vs Complete Destruction:**
   - If hull integrity falls below the disable threshold, the ship is disabled (`Disabled = true`). The victorious attacker immediately receives authoritative salvage ownership of the hull and its cargo.
   - If damage exceeds total structural integrity, the vessel explodes.

The React battle report keeps the outcome banner outside the scrollable combat transcript and opens the transcript for immediate review; Continue dismisses the report by default (or invokes a supplied continuation handler), while Close remains the explicit dismissal action. For capture presentation, an explicit `IS DISABLED` line in the server transcript takes precedence over a pilot-result `KILLED` value when describing the target hull, so React shows `CAPTURED · DISABLED` and preserves the boarding action. The SAR pilot result and the legacy protocol remain unchanged for Flutter compatibility.

### 13.2 Raids & Looting Mechanics

- **Ship Raids (`raidship`):** Pirates and outlaws can raid co-located vessels to siphon cargo and credits without destroying the hull.
- **Combat Player Locking:** `attackship`, `raidship`, and `attackport` acquire all involved human `PlayerMutationScope` locks in ascending `PlayerID` order. Each human Player snapshot is reloaded from the database only after its lock is acquired. Raids save the defender row only when an evasion warp changes that Player's location; port attacks save an owner only when a kill or pod escape awards XP/alignment.
- **Raid Cooldown:** Successful raids trigger a **5-minute per-target cooldown** tracked in `GalaxyCache.raidCooldowns`.
- **Failed Raid Evasion:** If a raid fails, the defending vessel immediately escapes, jumping up to 2 sectors away.

### 13.3 Player Destruction & Escape Pod Rules

- **Tow release:** If the lost vessel was towing another ship or was being towed, the server releases the relationship on both ships before the old hull is deleted or deactivated. The surviving ship is therefore not left permanently marked as towing or being towed.
- **Fleet Cache Maintenance:** When a hull is deactivated or destroyed (`PrepareShipForDeactivation`), the server removes the inactive hull from the player's active runtime fleet dictionary (`ships.TryRemove`), ensuring cache consistency with the database.
- **Escape Pod (`itemEscapePod` or Easy mode):**
  - Character survives immediately and remains active (`Dead = false`).
  - Character Level and Experience Points (XP) are preserved.
  - Bank credits (`Player.BankCredits`) are preserved in full.
  - The escape pod receives half of the destroyed or disabled ship's carried credits. Other cargo remains with the old hull; on destroyed hulls, artifacts and recruited crew have a 50% chance to enter the seven-day ItemRecovery escrow.
  - The escape pod is placed in sector (or Sector 1 / Terra) and immediate continued play is permitted.
- **Standard Mode Without Escape Pod (`Constants.ELIMINATION_MODE_STANDARD`):**
  - The destroyed ship, cargo, and ship-carried credits are lost with the hull. If the ship is disabled, the inactive salvage hull remains available for capture with its carried credits halved.
  - Character Level is preserved.
  - Experience Points (XP) are preserved.
  - Bank credits (`Player.BankCredits`) are preserved in full and survive death.
  - The player receives a replacement starter ship placed at Sector 1.
  - `Player.Dead` is set to `true`, `DeathCount` is incremented, and the player is knocked out until the next daily exturn. Normal play is suspended until the daily exturn runs its revival cycle (`Player.DoExturn`), which clears `Dead` without resetting the character or creating a new player.
- **Hardcore Mode (`Constants.ELIMINATION_MODE_HARDCORE`):**
  - Permanent elimination from the galaxy.
  - The player is deactivated (`active = false`), removed from active galaxy user mappings (`playersByUserID`, `userIDPlayerIDMap`), and orphaned to the system user (`userID = 1`).
  - Destruction does not deduct bank credits, Level, or XP from the retained player row.
  - Active corporation leadership is transferred or dissolved (`HandleCorporationOnPermaDeath`).
  - The commander slot is released so the user may restart with a fresh character if desired.

### 13.4 Destruction Recovery Escrow (Artifact Exchange)

When a ship is destroyed in combat, rare items are preserved through the server's recovery escrow system:
- **50% Preservation Chance:** Artifacts (`artifact*`) and recruited Officers (`crew*`) have a 50% chance of surviving ship destruction.
- **Escrow Persistence:** Preserved items are inserted into the `ItemRecovery` table with a **7-day UTC expiration** (`ExpiresAt = DateTime.UtcNow.AddDays(7)`).
- **Recovery Purchase:** Players dock at any **Artifact Exchange** and call `getitemrecoveries` and `purchaseitemrecovery` to buy back lost artifacts (at standard sell value) and crew officers (at standard 75,000 credit baseline).

### 13.5 Roaming NPC Hostile Encounters & Warning System

- **Encounter Scheduling (`ScheduleHostileEncounter`):** When a player moves into a sector, undocks, or enters orbit, the server identifies whether an uncloaked, non-disabled roaming hostile is co-located in the sector.
- **Hostility & Diplomacy Check:** Pirates are universally hostile. Aliens are hostile if their species has active debt against the player in `PlayerAlienDebt` (surfaced via the `Player.EnemyAliens` compatibility cache and checked by `AlienClass.ClassDislikesPlayer`). Friendly or neutral trading aliens will never initiate unprovoked combat.
- **5-Second Reaction Window:** The server broadcasts an authoritative `hostilewarning` message to the player and waits **13 seconds** before executing combat. Because clients poll every 4–8 seconds, the extended server delay guarantees the warning is delivered before the attack fires. Clients display a local ~5-second countdown from the moment they receive the warning. During Express autopilot, warnings are not queued for intermediate sectors that the route will immediately leave; the final destination is still eligible for an encounter warning.
- **Safe Abort:** If the player flees the sector (warp jump), docks at a starport, lands on a planet, or activates a cloaking device during the countdown window, the engagement aborts safely without damage.
- **NPC Sector Defense Engagement (`ResolveHostileNpcEntry`):** When roaming hostile NPCs (pirates and enemy aliens) are relocated during exturns, they face the full sector-entry defense pipeline (`DoShipSectorEntryPhase`) if the destination sector contains assets owned by a player whom the NPC considers hostile. This includes sentry mines, ion cannons (planet-based, citadel level ≥ 3), offensive/defensive/toll fighters, and nav hazards. NPCs auto-choose "ATTACK" against defensive fighter challenges and "STAY IN SECTOR" after clearing. If the NPC ship is destroyed or disabled, it is removed from the sector. If it survives with damage, the reduced fighters/shields are persisted via `Ship.SaveShip`. Pirates are always hostile. Alien defense targeting uses `ClassDislikesPlayerWithoutShipModifiers`, so persistent diplomacy (enemy debt, trade friendship, alignment, and experience) controls the response; crew, artifacts, and trade goods aboard the owner's active ship affect only that ship's encounters. Friendly/neutral aliens pass through without engagement.

### 13.6 Hostile NPC Population Control, Target Scaling & Batched Pruning

Roaming hostile populations (Aliens and Pirates) are managed authoritatively by `HostilePopulationService` during Exturn ticks:

- **Dynamic Density Evaluation (`roamingAliensPer100Sectors` & `piratesPer100Sectors`):**
  - **PvP Mode:** Aliens default to `20.0` per 100 sectors ($\lceil \text{sectors} / 100 \times 20.0 \rceil \rightarrow$ 200 aliens for 1,000 sectors); Pirates default to `4.0` per 100 sectors (40 pirates for 1,000 sectors).
  - **PvE Standard (Threat 1):** Aliens default to `8.0` per 100 sectors (80 aliens for 1,000 sectors); Pirates default to `6.0` per 100 sectors (60 pirates for 1,000 sectors).
  - **PvE Extreme (Threat $\ge 2$):** Aliens default to `12.0` per 100 sectors (120 aliens for 1,000 sectors); Pirates default to `9.0` per 100 sectors (90 pirates for 1,000 sectors).
  - Dynamic defaults are evaluated at runtime by `GetDefaultAlienDensity()` and `GetDefaultPirateDensity()` unless an administrator configures an explicit custom override in `GalaxyProperties`.
- **Species Distribution (`DistributeAlienTargets`):**
  - Total galaxy alien target is distributed across eligible roaming species (`!ac.staysAtHome`).
  - Guarantees $\sum \text{targetDistribution.Values} \equiv \text{totalTarget}$.
- **Resilient Species Classification:**
  - `GetCurrentRoamingAlienCounts` queries `p.AlienClass` on `dbo.Player`, with a legacy fallback parser extracting species from `p.PlayerName` (`"Alien (" + name + ")"` $\rightarrow$ `name.ToLower()`).
- **Global Population Cap & Strict Branching:**
  - `ReconcileAliens` enforces a strict global cap. If $\text{currentTotal} \ge \text{totalTarget}$, all spawning is blocked.
  - Prune and spawn branches are mutually exclusive: if $\text{currentTotal} > \text{totalTarget}$, pruning executes and spawning is zeroed; if $\text{currentTotal} < \text{totalTarget}$, spawning replenishes shortages up to remaining capacity.
- **Class-Aware Batched Pruning (`PruneExcessRoamingAliens`):**
  - When $\text{currentTotal} > \text{totalTarget}$, the service identifies species whose active population exceeds their target allotment ($\text{excess}_c = \text{current}_c - \text{target}_c$) and prioritizes pruning species furthest above their share.
  - Active, piloted, unengaged roaming hostile vessels (`Ship.FACTION_ALIEN`, `Ship.ROLE_ROAMING_HOSTILE`) are deleted via `Ship.DeleteShip` in batches capped at **100 ships per exturn** to smoothly normalize population without abrupt world-state changes.
- **Unified Population Logging:**
  - `Hostile population check: Galaxy {id} Mode={PvP/PvE} Roaming aliens target={target} current={current} excess={excess} pruned={pruned} spawned={spawned} remaining={remaining}`
  - `remaining` is clamped to $\ge 0$ and never displays negative values.
- **Spawn Avoidance for Fortified Sectors:** `IsHostileNpcSpawnSectorAvailable` prevents new density-based NPC spawns from materializing in sectors defended by player-owned or corporate-owned sector items. Excluded asset types: fighters (all modes — offensive, defensive, toll; item key `fighters`), sentry mines (`itemSentryMine`), and tracking mines (`itemTrackingMine`). Ion cannons are planet-based and already excluded by the existing player-planet check. This applies to both `SpawnPirate` and `SpawnAlien` via `FindSpawnSector`. Existing roaming NPCs that warp into defended sectors via exturn relocation still face the defense pipeline normally.

### 13.7 Alien Diplomacy & Enemy Debt

Alien hostility is governed by the `PlayerAlienDebt` table, which tracks per-species debt accrued through hostile player actions. `Player.EnemyAliens` (comma-separated string) is treated as a derived compatibility cache rebuilt from debt rows.

**Debt Table Schema:**

| Column | Type | Purpose |
|---|---|---|
| `PlayerAlienDebtID` | `BIGINT IDENTITY PK` | Row identity |
| `GalaxyID` | `BIGINT` | Galaxy scope |
| `PlayerID` | `BIGINT` | Owning player |
| `AlienClassKey` | `NVARCHAR(20)` | Alien species (normalized lowercase) |
| `Debt` | `INT CHECK > 0` | Current hostility debt |
| `CreatedDate` | `DATETIME` | When debt was first created |
| `LastDecayDate` | `DATE` | Last date passive decay was applied |

Unique constraint: `(GalaxyID, PlayerID, AlienClassKey)`.

**Debt Values:**
- Attack alien ship: **+3**
- Raid alien ship: **+2**
- Conquer alien homeworld: **+10**
- Repeated hostile actions accumulate (never reset).

**Date-Based Decay:**
- Debt decreases by **1 point per real calendar day** elapsed since `LastDecayDate`.
- Catches up multiple missed days (e.g., debt 5, 3 days missed → becomes 2).
- Same-day exturn rerun causes zero additional decay (idempotent via `LastDecayDate`).
- Turn ticks do not affect debt.
- Processed during `GalaxyOps.DoPlayerExturns`, with lazy decay applied on every debt read/modify as a safety net.

**Trade-Driven Forgiveness:**
- Selling an alien species' trade good reduces debt by **1**.
- If debt remains > 0, the species stays hostile and is not added to `TradeAllies`.
- If the trade reduces debt to 0, the species is removed from enemies and the normal trade-ally add proceeds (friendship restored).

**Passive vs Trade-Driven Expiration:**
- Passive decay to zero: enemy removed → player becomes **neutral** (TradeAllies NOT restored).
- Trade-driven decay to zero: enemy removed → friendship **restored** in the same operation.

**Relationship Precedence:**
1. `Debt > 0` → Enemy
2. Species in `TradeAllies` → Friendly
3. Default → Normal alignment/experience behavior

The React profile and alien contact displays show both this persistent standing and the alien's current behavior toward the active ship. When crew, cargo, a Diplomat, or a Cosmic Resonator changes current behavior, the interface retains the underlying standing and names the modifier.

**Service Architecture:**
All debt operations are centralized in `AlienRelationshipService` (`AppCode/Services/AlienRelationshipService.cs`). Key methods: `AddDebt`, `ReduceDebt` (returns `int?`), `ApplyDateDecay`, `ApplyAllDateDecay`, `GetCurrentDebt`, `RebuildEnemyAliensCache`, `RemoveTradeAlly`, `AddTradeAlly`. All methods normalize alien keys via `Trim().ToLowerInvariant()` and apply lazy date-decay before operating. Cache rebuild sorts keys alphabetically for deterministic output.

---

## 14. PvE vs PvP Rules & Threat Systems

### 14.1 Galaxy Mode Flag (`pvpEnabled`)

- **PvP Galaxies (`pvpEnabled = 1`):** Full player-versus-player combat, planet conquest, and sector asset warfare are permitted across all wild space.
- **PvE Galaxies (`pvpEnabled = 0`):** Real players are immune to harm from other real players (`Player.CanPlayerHarmPlayer`). Direct attacks, planet conquest, and player mine damage between human players are blocked. Combat is focused on Pirates, Alien Fleets, Police, and PvE Boss Objectives.

### 14.2 PvE Threat Scaling & Objectives

Configured via `pveThreatLevel`: `0` = Off, `1` = Standard, `2` = Extreme.
- **Static Objectives:** **Pirate Nests** (`itemPirateNest`) and **Alien Outposts** (`itemAlienOutpost`) are placed across regional sectors.
- **State Serialization:** Objectives track health and lifecycle via `PveObjectiveState` JSON in `SectorItem.ItemData`.
- **Optimistic Concurrency:** `DamageAndClearObjective` executes attacks with strict concurrency checks to prevent duplicate reward claiming during multiplayer boss fights.
- **Rare Drops:** Extreme-threat objectives feature a 10% chance to drop rare consumables (Bloom Missiles, Red Matter Devices, Subspace Probes).

### 14.3 PvE Contract Board & Regional Escalation

- **Contract Board (`PveContractService`):** Eligible docked ports offer bounty contracts for hunting specific Pirate or Alien targets. The React client exposes the board from standard-port operations and from Stardock's Imperial Police HQ. Completing multi-target contracts awards a 15% bonus per additional target.
- **Regional Escalation (`PveProgressService`):** Player combat activity raises regional threat escalation across `GalaxyBoxID` clusters, increasing hostile spawn density in active combat sectors.

---

## 15. Planet Colonization, Defenses & Production

### 15.1 Planet Classes & Discovery

Planets represent persistent territorial strongholds. Planet classes include Earth-like (*Class M*), Desert (*Class K*), Gaseous (*Class U*), Glacial (*Class C*), Volcanic (*Class V*), and Oceanic (*Class O*).

React planet entries in the sector view, planet switcher, spectrographic scan results, and personal/corporation asset registries are ordered A–Z by the visible planet name (with sector and ID used only to break duplicate-name ties). The planet switcher displays the clean planet name above a class-first readable type (for example, `LAHINES` and `(M) Earth Like`), and the PLANET header keeps the class key out of the name. Corporation planet registries additionally support client-side sorting by sector, name, type, fighters, Citadel level, and treasury, with name as the default and sector available for harvest grouping. Supporting lists display the resolved class name and the planet's defensive fighter count where available. This presentation sorting is client-side and does not alter the server/Flutter payload order.

### 15.2 Bloom Missiles & NavHaz Neutralization

Firing an `itemBloomMissile` terraforms empty space into a new planet:
- **Class Determination:** `BloomPlanetClassPicker.RollBloomClass` rolls the planet class, factoring in sector crowding (sectors with $\ge 5$ planets experience "junk drift" skewing towards Gaseous/Glacial types).
- **NavHaz Reduction:** Detonating a Bloom Missile clears up to **5 percentage points** of local navigational hazard (`navHaz`), broadcasting a `navhazupdate` event.

### 15.3 Population Dynamics & Daily Production

During Exturns, `Planet.DoExturn` calculates colony growth and resource output:
- **Births & Deaths:** Base birth rate (18/1000) and death rate (8/1000). Medical Officers (`crewMedicalOfficer`) activate a permanent `medicalBonus`; its population-control effect is evaluated through `MedicalPopulationControlActive` and can be temporarily suspended per planet without clearing the permanent bonus.
- **Commodity Output:** Assigned colonists produce Fuel Ore, Organics, and Equipment based on class efficiency formulas. Operations Experts (`crewOperationsExpert`) grant a permanent $+10\%$ `productionBonus`.
- **Fighter Fabrication:** At Citadel Level 2+, enabled fighter assembly uses the planet class's Fuel/Organics/Equipment fig factors and assigned colonists to add defensive fighters. Fighter assembly does not deduct those commodities; active planetary trade agreements remain a separate goods-sale/purchase system. React places ship↔planet unassigned-colonist transfer beside the production-line assignment controls so colonists can be delivered and assigned from one workflow.

### 15.4 Planetary Fortifications & Citadels

- **Citadel Construction:** Citadels upgrade across Levels 1 through 6, unlocking deep underground treasuries, planetary shields, and heavy defense batteries.
- **Defensive Systems:**
  - **Planetary Shields:** Absorbs orbital bombardment damage.
  - **Ion Cannons:** Automated ground-to-orbit batteries firing at hostile intruders.
  - **Combat Computer:** Intercepts approaching hostile vessels. React labels its percentage as an aggression level: 0% is fully defensive, while higher values commit more fighters to attacks on ships entering the sector.
  - **Tractor Beam:** Prevents hostile targets from fleeing planetary orbit.
- **Citadel Access Presentation:** React treats the personal owner and corporation CEO as directly authorized and does not show an unnecessary Enter button. Other players receive a passcode form only when the Citadel is protected; owner-only defense controls are hidden from non-owner/non-CEO users.
- **Red Matter Devices:** Planetary super-weapons (`deployredmatterdevice`). After a multi-day countdown timer, the device detonates, permanently obliterating the target planet and clearing all landed assets. If the destroyed planet is an alien homeworld, `AlienClass.HomeworldPlanetID` is cleared while preserving `HomeworldSectorNumber`, ensuring quest arrival credits remain achievable at the historic sector.

### 15.5 Planet Telemetry & Ownership Administration

- `getsector` and `getplanetfromsector` clean non-friendly planet data per planet. A ship with `itemPlanetScanner` receives population and resource telemetry from orbit, except when a Level 5+ Citadel has active planetary shields; the response then sets the transient `planetStatsHidden` flag and masks the surface values. A landed ship, the personal owner, a corporation member, and Terra retain full visibility.
- Planet-class telemetry includes commodity efficiency and fighter fig-factor values so the React pre-landing report can calculate the same population, commodity, and fighter production details shown by Flutter. Owner/corporation reports additionally expose defense reaction percentages, Citadel progress, treasury, and permanent Medical Officer / Operations Expert flags.
- `saveplanetclaim` supports direct Personal ↔ Corporation ownership changes while landed. The React Administration tab exposes both transfer actions for an owning player, including dual-identifier legacy records; abandoning first is not required.
- React owner-facing defense mutations re-establish the temporary Citadel session through the existing `entercitadel` command before changing Ion Cannon or Combat Computer settings; no new API or persisted field is required.
- Successful React planet departures always return to Sector view. The Port and persistent telemetry surfaces use the clear `LEAVE PLANET` action while landed instead of implying that the command opens a planet/orbit overview. A React docking request while landed opens a `LEAVE PLANET & DOCK` confirmation; the existing Flutter docking command shape remains unchanged.
- `ShipStatusPanel.tsx` exposes a React-only Quick Move destination field. Its dialog enables a direct current-sector warp when available, a visited-sector Celestial Compass jump when the artifact and open-space rules allow it, or server-side shortest-path plotting on the Starmap. It delegates all movement guards to `useMovementStore`, preserving the existing movement protocol for Flutter.
- Planetary trade-agreement export percentages are accepted only where the co-located standard port buys that commodity (`B`); React purchase allocations are entered as independent percentages of settled export proceeds for commodities the port sells (`S`). React sends those values in the legacy command's optional `PCT:` allocation marker; unmarked Flutter values retain relative-weight semantics. `ImportAllocationIsPercentage` stores the mode, the backend rejects totals above 100%, and unused proceeds remain in the planet treasury.
- React landed-planet production shows the authoritative fig-factor estimate and disables fighter assembly controls below Citadel Level 2. React places ship↔planet unassigned-colonist transfer in Production, while Overview retains commodity and stored-inventory transfers. React sector entity cards show planet type/ownership and ship class/ownership on separate lines with consistent corporate labels; the Flutter client and its command payloads are unchanged.

---

## 16. Ports & Economic Ledgers

```
┌────────────────────────────────────────────────────────────────────────────────────────┐
│                                 PORT ECONOMIC LEDGERS                                  │
│                                                                                        │
│  ┌─────────────────────────┐  ┌─────────────────────────┐  ┌─────────────────────────┐ │
│  │   COMMODITY INVENTORY   │  │   ROBBABLE CREDITS      │  │   OWNER PROFIT CREDITS  │ │
│  ├─────────────────────────┤  ├─────────────────────────┤  ├─────────────────────────┤ │
│  │ - Fuel Ore, Organics,   │  │ - Dedicated balance     │  │ - 5% commission on      │ │
│  │   Equipment stock       │  │   funded by player      │  │   trades by other       │ │
│  │ - Guaranteed trading    │  │   purchases             │  │   players               │ │
│  │   liquidity for ships   │  │ - Target for illegal    │  │ - Withdrawn atomically  │ │
│  │ - Dynamic pricing curve │  │   robbery actions       │  │   to owner bank account │ │
│  └─────────────────────────┘  └─────────────────────────┘  └─────────────────────────┘ │
└────────────────────────────────────────────────────────────────────────────────────────┘
```

### 16.1 Port Classifications & Commodity Trading

Ports feature 8 standard classifications (e.g., *SBB*, *BSB*, *BBS*, *SSB*, *SBS*, *BSS*, *SSS*, *BBB*) where `S` sells to players and `B` buys from players across Fuel Ore, Organics, and Equipment.
- **Guaranteed Trade Liquidity:** Standard ports offer guaranteed credit liquidity for valid commodity trades.
- **Unit Pricing:** Commodity prices are derived from base prices, daily sector variance ($\pm 5\%$), and current inventory midpoint ratios ($u$). Unit prices remain fixed during the execution of a quoted trade quantity.
- **Remote Port Reports:** React's `PortReportModal` uses the existing `getsector` payload for previously visited sectors and preserves the serialized market-direction, directional-price, and Class-0 hardware-price fields in `PortSummary`. Its report matches Flutter's stock/capacity, buy/sell status, unit price, active-ship cargo, guaranteed liquidity, robbable-credit, owner-profit, and Class-0 price readouts. This is a presentation-only client change; the server protocol, pricing authority, database schema, and Flutter client remain unchanged.

### 16.2 Port Ownership & Construction

- **Purchasing & Building:** Players can purchase existing ports or construct new starports (`buildport`).
- **Atomic Ownership Changes:** `upgradeport`, `buyport`, `sellport`, and `buildport` lock the authenticated player, active ship, sector, and affected port, calculate costs from server configuration, and save all credit, ownership, turn, port, and sector changes in the same idempotent ledger transaction. Cache updates and public logs occur only after commit.
- **Owner Commissions:** Port owners earn a 5% commission on all commercial trades conducted at their port. Accumulated commissions reside in `OwnerProfitCredits` and are withdrawn via `withdrawportownerprofit`.
- **Port Upgrades:** Capacity upgrades (`upgradeport`) are available while docked at standard ports and receive a 20% owner discount. Security and defense upgrades remain owner-only and use their configured per-level costs without the capacity discount.
- **Port Upgrade Telemetry:** The general, Fuel, Organics, and Equipment pending-upgrade queues are additive. Client status displays round fractional remaining days up, and the same aggregate is used when calculating remaining queue capacity.
- **Imperial Commission:** `grantcommission` is an existing server command available at Stardock. It requires a docked Stardock ship and alignment of at least 500, then marks the player commissioned and raises alignment to at least 1,000. React adds the application workflow without changing the Flutter client or command protocol.
- **Player Row Persistence:** `BuyShip` and artifact recovery load the Player snapshot under the transaction's player-row lock before a full-row save. `SellShip` changes the ship rows and updates the fleet cache after commit without rewriting unchanged Player state. `AttackPort` reloads the human port owner under the ordered combat mutation locks before applying any XP/alignment reward and saves that row only when a reward was applied.

### 16.3 Port Robbery & Heists

Outlaws ($\text{Alignment} \le -100$) can rob port credits (`robportcredits`) or steal inventory (`stealportholds`):
- **Safe Rob Threshold:** $\text{SafeCredits} = (3.0 / \text{portRobFactor}) \times \text{Experience}$.
- **Bust Rate:** Attempting to rob beyond the safe threshold exponentially increases the bust probability. Arrest results in XP penalties, fine confiscation, and Imperial bounty issuance.

---

## 17. Special Ports: Void Market, Repo Depot & Artifact Exchange

### 17.1 The Void Market (Smuggler's Den — Port Type 6)

An underground black market port operating outside Federation jurisdiction:
- **Alignment Requirement:** Accessible exclusively to outlaws with **$\text{Alignment} \le -100$**. Positively aligned pilots receive a `"WRONG_FREQUENCY"` rejection.
- **Player Listings & Escrow:** Players list cargo, trade goods, and artifacts for sale to other outlaws. The Void Market holds items in escrow until purchased.
- **Transaction Fees:** A **15% transaction fee** (`VOID_MARKET_FEE_RATE`) is deducted from gross sale proceeds upon purchase. Sellers collect net credits via `voidmarketcollectpayouts`.
- **Price Bounds:** Listings are restricted between **500 credits** and **250,000 credits**.
- **Tip & Rumor Board:** Outlaws can post anonymous or signed rumors (`voidmarketleavetip`) for a 1,000 credit fee.

### 17.2 Lenny's Repo Depot (Port Type 4)

Operated by the notorious loan shark **Lenny "The Ledger" Loomis**:
- **Seized Inventory:** Sells repossessed ship equipment and commodities at discounted prices.
- **Lenny's Repo Challenge:** Smugglers and Mercenaries starting with loaner vessels must repay a **50,000 credit debt** within 3 days or Lenny dispatches repo squads to confiscate the ship.

### 17.3 The Artifact Exchange (Port Type 5)

High-tech research hubs named **The Reliquary** or **Archon's Vault**:
- **Relic Sales:** Purchases ancient alien artifacts at fixed high-value credit rates (37,500 to 500,000 credits).
- **Destruction Recovery Escrow:** Houses preserved artifacts and crew officers recovered from player ship explosions.

---

## 18. Quest & Tutorial Architecture (First Flight, Caprica, Lenny)

### 18.1 Quest System Architecture

- **Data Model:** Defined in `Quest` table linked to players via `Player.ActiveQuestID`.
- **Predefined Quests:** Static templates registered in `QuestManager.predefinedQuests`.
- **Reward Format:** Structured string: `[Amount]___TW___[RewardType]` (e.g., `300___TW___credits`, `1___TW___itemBloomMissile`, `50___TW___colonists`). Client presentations format raw item keys into friendly player-facing names (e.g., "1 Bloom Missile"). React treats `MAXITEMSREACHED`, `NOROOM`, and `INVALIDITEMFORCLASS` as failed claims, displays the server-authoritative reason, and keeps the reward claim available until the ship can receive it.
- **React Lifecycle:** The React cockpit reconciles and presents a missing `tutorialpart1` on startup, accepts the server's `forceaccept` tutorial rows, evaluates movement progress, and assigns the next First Flight part after each reward claim. The persistent `GameShell` offer is independent of the Quests route and is idempotent for existing or completed chains. React maps the special `trainingdrone` class to Galactic Marauder artwork, labels the Sector 12 contact as a tutorial target, and permits that target's attack action in protected space to match Flutter.

### 18.2 First Flight Tutorial Quest Line (Dockmaster Jax)

The 5-part introductory campaign guiding recruits from rookie traders to equipped commanders:

```
                          FIRST FLIGHT TUTORIAL CAMPAIGN
                          
  ┌────────────────────────────────────────────────────────────────────────────┐
  │ Part 1: Shakedown Run (tutorialpart1)                                      │
  │   - Objective: Navigate through Imperial Space (Sectors 1 through 10)      │
  │   - Reward: 300 Credits                                                    │
  ├────────────────────────────────────────────────────────────────────────────┤
  │ Part 2: Hauler (tutorialpart2)                                             │
  │   - Objective: Purchase Organics and sell >= 10 units at Jax's Outpost     │
  │     (Sector 14)                                                            │
  │   - Repair Hook: Ensures Jax's Outpost port exists; reconciles sales from   │
  │     PortTradeLedger                                                        │
  │   - Reward: Professional Gravity Scanner (itemGravityScanner)              │
  ├────────────────────────────────────────────────────────────────────────────┤
  │ Part 3: Scanner (tutorialpart3)                                            │
  │   - Objective: Scan adjacent sectors from Sector 14, locate Jax's Cargo    │
  │     Cache, and warp there to retrieve it                                   │
  │   - Reward: Class-M Terraform Bloom Missile (itemBloomMissile)             │
  ├────────────────────────────────────────────────────────────────────────────┤
  │ Part 4: Defender (tutorialpart4)                                           │
  │   - Objective: Warp to Sector 12, target and destroy the malfunctioning    │
  │     Training Drone                                                         │
  │   - Reward: 1,000 Credits                                                  │
  ├────────────────────────────────────────────────────────────────────────────┤
  │ Part 5: Upgrades (tutorialpart5)                                           │
  │   - Objective: Dock at Stardock and purchase any ship upgrade (Holds,       │
  │     Shields, Fighters, or Ship Equipment)                                 │
  │   - Reward: 2,500 Credits                                                  │
  └────────────────────────────────────────────────────────────────────────────┘
```

### 18.3 Caprica Discovery Campaign

A deep exploration quest searching for humanity's legendary lost homeworld **Caprica**:
- **Clue Fragments:** Acquired by investigating deep-space anomalies via `goonadventure`.
- **Sector Presentation:** The React client identifies the server-generated `custom`/`caprica` sector markers as quest items, labels them as the mysterious tablet or Caprica map fragment, and does not route them through owned-defense recovery actions. Once the Caprica quest is completed or Caprica has been discovered (`discoveredCaprica`), clue markers are automatically hidden from sector views and scanner readouts.
- **Completion:** Navigating to Caprica's secret sector completes the quest, awarding **100,000 credits** and a permanent victory achievement point.

---

## 19. AI NPC Communications & Lore Dossiers

```
┌────────────────────────────────────────────────────────────────────────────────────────┐
│                             AI NPC CHAT PIPELINE                                       │
│                                                                                        │
│  Player Hails NPC Ship ──► ServerController: sendhail                                  │
│                                   │                                                    │
│                                   ▼                                                    │
│                    AiNpcChatService.QueueReply()                                       │
│                                   │                                                    │
│                 ┌─────────────────┴─────────────────┐                                  │
│                 ▼                                   ▼                                  │
│       Admission Controller Checks          Background Work Item                        │
│       - Service Enabled? (GeminiApiKey)    HostingEnvironment.QueueBackgroundWorkItem  │
│       - Cooldown Passed? (3s per player)            │                                  │
│       - Max Queue < 32 pending?                     ▼                                  │
│                 │                         GenerateReplyAsync()                         │
│                 ▼                                   │                                  │
│         Return SUCCESS                     ┌────────┴────────┐                         │
│         Immediately to Caller              ▼                 ▼                         │
│                                     Build Prompt       Google Gemini API               │
│                                     (NpcLoreCatalog)   (gemma-4-31b-it)                │
│                                            │                 │                         │
│                                            ▼                 ▼                         │
│                                     Extract Plain Text / Filter Thoughts               │
│                                            │                                           │
│                                            ▼                                           │
│                                     Enforce 5-Second Minimum Delay                     │
│                                            │                                           │
│                                            ▼                                           │
│                                     Deliver via communicationsOps.SendNPCHail          │
└────────────────────────────────────────────────────────────────────────────────────────┘
```

### 19.1 Generative Chat Architecture (`AiNpcChatService.cs`, `IAiNpcChatProvider.cs`)

Sectorum integrates large language models to generate immersive, in-character NPC hail replies in real time behind a provider abstraction:
- **Provider Abstraction (`IAiNpcChatProvider`):** Allows seamless switching and safe rollback between AI backends via `sectorum.config`:
  - **`ChatGptResponsesProvider`:** Uses OpenAI's Responses API (`POST /v1/responses`) backed by eligible ChatGPT subscription plan usage without metered API keys. Prefers `ChatGptNpcModel` and selects `ChatGptNpcFallbackModel` only when the preferred model is not listable for the connected account. NPC chat applies only `ChatGptNpcReasoningEffort` (default `none`), including when the NPC fallback model is selected. It shares the Responses transport with the Director and validates completion through `response.completed`.
  - **`GeminiNpcChatProvider`:** Legacy provider wrapping Google Gemini API via Google AI Studio (`gemma-4-31b-it`).
- **Asynchronous Processing:** Hails are accepted via `QueueReply()` and handed to `HostingEnvironment.QueueBackgroundWorkItem`. The HTTP command returns protocol success immediately; the AI reply is transmitted asynchronously over the live messaging channel (`newhailmessage`).
- **Admission Control:** `AiNpcHailAdmissionController` enforces a 3-second per-player cooldown (`GeminiNpcChatCooldownSeconds`) and caps concurrent in-flight requests at 32 (`GeminiNpcChatMaxPendingReplies`).
- **Serialized Dialogue:** Work for the same player-NPC pair is serialized with `SemaphoreSlim`. The system maintains a bounded in-memory sliding window of the last 8 dialogue turns. Role-based providers receive each turn's text without a repeated speaker label, and generated NPC-name or faction-label prefixes are stripped before replies enter the transcript and history.
- **Captured Hull Exclusion:** If a player captures a disabled NPC ship, its owner becomes the player; captured hulls are automatically excluded from AI generation.
- **Human-like Timing Delay:** Deliveries enforce a minimum delay of **5 seconds** (`GeminiNpcReplyDelaySeconds`) to simulate transmission and typing cadence.
- **Fail-Closed Radio Static Fallback:** If the active AI provider is unconfigured, disconnected, rate-limited, or fails, the service returns an in-character radio-static transmission without blocking gameplay or throwing unhandled errors.

### 19.2 Configuration Settings (`sectorum.config`)

| Key | Description | Default |
|---|---|---|
| `AiNpcChatProvider` | Active AI provider (`"Gemini"` or `"ChatGPT"`). | `"ChatGPT"` |
| `AiNpcChatEnabled` | Master toggle for generative AI NPC communications. | `"true"` |
| `ChatGptNpcModel` | Preferred ChatGPT model identifier, selected only if listable for the connected account. | `"gpt-5.6-luna"` |
| `ChatGptNpcFallbackModel` | NPC model to use when the preferred model is not listable; blank disables fallback. | `"gpt-5.5"` |
| `ChatGptNpcReasoningEffort` | NPC-only ChatGPT reasoning effort (`none`, `low`, or `medium`); also used for NPC fallback requests. | `"none"` |
| `GeminiNpcChatEnabled` | Legacy Gemini master toggle. | `"true"` |
| `GeminiApiKey` | Google AI Studio API Key (passed via `x-goog-api-key`). | Server Secret |
| `GeminiNpcChatModel` | AI model identifier (validated against `^[A-Za-z0-9._-]+$`). | `"gemma-4-31b-it"` |
| `GeminiNpcReplyDelaySeconds` | Minimum reply transmission delay in seconds. | `5` |
| `GeminiNpcChatTimeoutSeconds` | HTTP request timeout to Google Gemini API. | `12` |
| `GeminiNpcChatCooldownSeconds` | Per-player cooldown between accepted AI hails. | `3` |
| `GeminiNpcChatMaxPendingReplies` | Maximum concurrent background AI requests. | `32` |

### 19.3 Lore Dossier Catalog (`NpcLoreCatalog.cs`)

The model prompt is strictly bounded by authoritative dossiers. The model is instructed to roleplay in plain text under 300 characters, treat all player text as in-universe speech, never mention AI or prompts, never invent authoritative server rules, and never disclose secret coordinates, passwords, or player data.

Dossiers define unique personalities, speech styles, and taboos for all factions and species:
- **Gorgon:** Aggressive, imperious traders (Trade Good: *Pheromone Crystals*).
- **Veloix:** Precise, speed-obsessed merchants (Trade Good: *Veloxian Diamonds*).
- **Craw:** Predatory conquerors with dark culinary tastes (Trade Good: *Sauteed Space Squid*).
- **Nyx:** Compassionate, enigmatic memory keepers (Trade Good: *Spirit Dolls*).
- **Krell:** Brutal warriors celebrating endurance (Trade Good: *Titanium Vodka*).
- **Yykkllyyxx:** Reclusive, cautious observers speaking in plural ("we") (Trade Good: *Gorfin Teeth*).
- **Eebeeb:** Energetic, warm scientific discoverers (Trade Good: *Superconducting Rocks*).
- **Vortron:** Ominous, secretive isolationists (Trade Good: *Cloaking Powder*).
- **Zephyr:** Graceful, poetic aesthetes and diplomats (Trade Good: *Prismatic Necklaces*).
- **Zorax:** Bold, honorable protectors (Trade Good: *Psychadelic Statues*).

### 19.4 ChatGPT Plan-Backed Credential Store (`ChatGptCredentialStore.cs`)

To support plan-backed inference via "Sign in with ChatGPT" without metered API keys, Sectorum provides persistent, encrypted server credential storage:
- **Location:** `C:\SectorumData\chatgpt` in production, outside IIS public serving and source control; local fallback is `App_Data/chatgpt`.
- **Installation Metadata (`installation.json`):** Atomically written JSON containing `ext_agent_host_id` (`urn:uuid:<GUID>` generated once per server installation), `issued_client_id` (`oaiapp_...`), account email, subject, granted scopes, token expiration (`access_token_expires_at`), `earliest_refresh_at`, and `connection_state`.
- **Encrypted Secrets (`credentials.dat`):** Protected at rest via Windows DPAPI (`DataProtectionScope.LocalMachine`). Contains a versioned envelope (`version: 1`, `accessToken`, `refreshToken`, and ID token retained for returning-account `id_token_hint`). Production ACLs grant access to SYSTEM, Administrators, the account running `Rebuild-Backend.ps1`, and `SectorumGameAppPool`. Existing files inherit the restricted credential-directory ACL; LocalMachine DPAPI alone does not restrict which local accounts can decrypt readable files.
- **Atomic Disk Writes:** Both metadata and encrypted secrets are written to unique `.tmp` files with `FileOptions.WriteThrough`, explicitly flushed to disk, and committed via atomic replacement (`File.Replace` / move), preventing file corruption during process termination.
- **Credential Locking:** Credential mutations acquire an in-process `SemaphoreSlim(1, 1)` and an exclusive lock file in the credential directory. The file handle is safe to release after asynchronous work resumes on another thread and the operating system releases it if a process exits unexpectedly. Interactive browser waits and network discovery/revocation run outside the lock; refresh re-reads credentials under lock before rotating tokens.
- **Preserved Identity on Disconnect:** Disconnection purges local secrets while permanently preserving `ext_agent_host_id` and registration metadata in `installation.json`.

### 19.5 ChatGPT OAuth CLI & Remote Revocation (`Sectorum.ChatGPTAuth`, `ChatGptAuthService.cs`)

Server administrators manage the ChatGPT plan-backed connection using a dedicated console utility (`Sectorum.ChatGPTAuth.exe`):
- **Deployment & Location:** Compiled from `SectorumApp/Sectorum.ChatGPTAuth/Sectorum.ChatGPTAuth.csproj` during backend rebuilds and by `Check-Build.ps1`. `Rebuild-Backend.ps1` copies it to `C:\deploy\` and `C:\SectorumData\` for convenient command-line execution; the build check does not deploy files.
- **Unified Credential Storage:** Automatically targets `C:\SectorumData\chatgpt` (configured via `DataDirectory` or `ChatGptDataDirectory` in `sectorum.config`, falling back to `App_Data/chatgpt`), ensuring credentials committed via the CLI are immediately accessible to the IIS worker process.
- **Authorization Flow (`connect`):**
  - Generates PKCE `code_verifier` and SHA-256 `code_challenge` (`code_challenge_method=S256`).
  - Spins up an ephemeral `HttpListener` on loopback `http://127.0.0.1:14551/auth/callback/` (5-minute timeout). Remote headless servers use standard local port forwarding (`ssh -N -L 127.0.0.1:14551:127.0.0.1:14551 user@server`).
  - Uses the endpoints and JWKS URI from OpenAI OIDC discovery. Requests identity and plan-use scopes plus `resource=https://api.openai.com/v1`.
  - Initial registration uses `client_id=dynamic_agent_client`, `agent_name_hint=Sectorum`, and the stable `ext_agent_host_id`. OpenAI returns the issued `client_id` in the loopback callback; the CLI saves it before code exchange and uses that issued ID, the exact redirect URI, PKCE verifier, and resource at the token endpoint. Reauthorization reuses the issued ID and may send the retained `id_token_hint`; the hint is never written to logs.
  - Validates callback state and client-ID consistency. Verifies the ID-token RS256 signature using the discovered JWKS, then checks issuer, issued-client audience, expiration, issue time, subject, and nonce. It checks that `chatgpt.tokens.use.direct` was granted before storing credentials.
- **Status Reporting (`status`):**
  - Displays connection state, verified account email, granted scopes, token expiration, issued client ID, host ID, and active storage directory without ever exposing access or refresh tokens.
- **Remote Revocation & Disconnect (`disconnect`):**
  - Discovers the authoritative `revocation_endpoint` via OpenAI OIDC metadata (`https://auth.openai.com/.well-known/openid-configuration`).
  - POSTs the refresh token to OpenAI's revocation endpoint using the issued client ID, with bounded retries. If remote revocation remains unconfirmed, the CLI reports the warning and clears the matching local token set while preserving registration metadata and host identity; a newer token set created during the request is preserved.
- **Verification (`smoke-test`):**
  - Refreshes credentials when needed, then queries `GET https://api.openai.com/v1/models` and checks account-specific `models[].slug` values with `visibility=list`. Pass a model name to test it directly, or omit it to test `ChatGptNpcModel` (default `gpt-5.6-luna`).

### 19.6 ChatGPT Token Refresh Manager (`ChatGptTokenRefreshManager.cs`)

Background inference services obtain valid OAuth tokens through `ChatGptTokenRefreshManager`:
- **Double-Checked Locking:** Checks existing token validity on the fast path; if near expiry (within 5 minutes) or expired, acquires the in-process semaphore and exclusive credential lock file, then re-evaluates freshness before initiating network refresh.
- **Authoritative Rotation:** Treats the newest returned refresh token as authoritative, committing both the new access token and rotated refresh token atomically to `credentials.dat` before releasing locks.
- **Reauthentication Detection:** For known terminal refresh-token errors (`invalid_grant`, `invalid_refresh_token`, `token_expired`, `refresh_token_expired`, `refresh_token_invalidated`, or `refresh_token_reused`), clears the unusable token set, preserves the issued client registration, marks `connection_state=reauthentication_required`, and throws `ChatGptReauthenticationRequiredException` to trigger in-game radio-static fallbacks. `invalid_client` is reported as a client configuration error and preserves credentials.
- **Grace-Period Resilience:** If transient network or DNS errors occur while an existing access token is within its 5-minute pre-expiry grace window, the manager permits continued usage until hard expiration.

ChatGPT plan usage is configured as a server-side provider, so production activation must match OpenAI's current eligibility terms for remotely hosted applications; the repository defaults `AiNpcChatProvider` to Gemini.

### 19.7 AI Galaxy Director Architecture (`GalaxyDirectorService.cs`, `IAiGalaxyDirectorProvider.cs`)

The AI Galaxy Director acts as a persistent storyteller, dungeon master, live event coordinator, and dynamic quest designer. It periodically inspects the curated state of the galaxy and proposes context-aware in-universe events to make the living galaxy visible and meaningful to commanders throughout the day.

> [!IMPORTANT]
> **Core Operating Principle:**
> The AI Galaxy Director has narrative authority but no unrestricted gameplay authority. Every mechanical effect must correspond to a predefined server-side Director action and pass normal authoritative validation. The AI creates the story and proposes what should happen; Sectorum decides whether and how it is mechanically allowed to happen. Players never see raw AI, prompt, or Director terminology; all dispatches are presented through in-universe communications, sensor telemetry, and rumors.

#### 19.7.1 Scheduler Cadence & Bounded Retention
The Galaxy Director runs as a scheduled server operation alongside the existing Windows Task Scheduler jobs using `General/run_galaxy_director.ps1`. Independent galaxy cycles execute concurrently, with a maximum of four model requests at a time, and results are returned in GalaxyID order. The scheduler allows five minutes for the complete request and ASP.NET allows six minutes; this accommodates several sequential batches without a client timeout initiating an ambiguous retry.
- **00:00 — Exturn only** (establishes the starting world simulation state; no Director cycle runs at midnight).
- **04:00 — Galaxy Director**
- **08:00 — Galaxy Director**
- **12:00 — Galaxy Director**
- **16:00 — Galaxy Director**
- **20:00 — Galaxy Director**

Windows Task Scheduler's host-local operational clock is authoritative, matching the existing midnight Exturn task. `run_galaxy_director.ps1` sends that local timestamp unchanged; the server does not reinterpret it as UTC. Scheduler authentication uses `X-Sectorum-Scheduler-Secret`. The script decodes the command's JSON response before checking individual galaxy results, retries failed or malformed responses, logs the affected GalaxyID and rejection reasons, and exits with a failure code if attempts still leave any galaxy cycle rejected or failed. The database filtered unique index on `(GalaxyID, ScheduledCycleTime)` for `ExecutionMode='Scheduled'` prevents duplicate claims across concurrent HTTP requests and IIS workers. A later request can atomically reclaim a cycle marked `Failed` or `Rejected`; successful or in-progress claims remain protected, and the durable claim is committed before the AI call. On reclaim, rejected decision rows are cleared atomically because they committed no event effects, while accepted decision rows remain as idempotency records. Accepted event effects and their decision audit rows are committed together, and the cycle is marked complete only after the full decision batch finishes.

**Bounded Audit Retention:**
Audit cycles in `dbo.GalaxyDirectorCycle` and individual decisions in `dbo.GalaxyDirectorDecision` are pruned after `GalaxyDirectorAuditRetentionDays` (default 30 days; any positive configured value is accepted). The foreign key `FK_GalaxyDirectorEvent_Cycle` uses `ON DELETE SET NULL`, so pruning cycle audit blobs leaves historical events and storylines intact. Cycle purging runs automatically during the daily cleanup exturn via `GalaxyDirectorService.PurgeOldAuditCycles()`.

#### 19.7.2 Curated World Snapshot (`DirectorWorldSnapshot`)
The AI receives a server-generated, read-only DTO and has no direct database access:
- **Galaxy Summary:** ID, name, age, sector count, discovered percentage, total ports/planets, last Exturn time, previous Director execution.
- **Activity Summary (Past 24h):** Player count based on account login timestamps, visits to Director discovery sectors, and recent notable GalaxyLog entries. Avoids unnecessary private player telemetry.
- **Economic Anomalies:** Ports with depleted (<20%) or overflowing (>80%) commodities (`fuel`, `organics`, `equipment`).
- **Exploration Candidates:** Remote candidate sectors in any ring above Ring 0 with no existing adventure and no safe-zone, homeworld, port, or active-player conflicts.
- **Notable NPC State & Grounded Memory:** Current locations and factions of active characters (*Tinfoil Tom*, *Karen*, *Blorp*, *Scraps*, alien commanders) paired with committed narrative memories from `dbo.GalaxyDirectorNpcMemory`.
- **Active Director State & Storylines:** Active events, completion states, remaining durations, phases, cooperative directives, and player interactions.
- **Eligible Corporations:** Corporation records belonging to the current galaxy, used to validate corporation-targeted events. The current `Corporation` schema has no separate active-status column.
- **Recent History (Past 72h):** Recently used NPCs, commodities, sectors, event types, and headlines to prevent repetitive generation.
- **Budgets & Major Event Cooldown:** Remaining slots for major storylines, minor events, contracts, discoveries, market events, and major event availability (governed by `GalaxyDirectorMajorEventCooldownDays`, default 7 days).

New standalone non-major proposals may omit an optional `storylineId` when no major-storyline slot is available. If the model supplies one anyway, validation drops that link and retains the otherwise-valid event. Major events and explicit continuations remain subject to their normal budget and parent-event validation.

#### 19.7.3 Finite Mechanical Vocabulary, Proposal Validation & Privacy Safeguards
The Director returns a strict JSON payload in the format of a multi-decision set (`{ "decisions": [...] }`). Each decision is evaluated independently. If one decision fails validation (e.g. malformed fields, invalid references, out-of-range values), it is rejected and written to the `dbo.GalaxyDirectorDecision` audit table without mutating gameplay state, but the rest of the cycle can still succeed. 

Player-facing GalaxyLog and transmission text has a hard 250-character limit. The Director prompt targets a 200-character assembled-message limit for news, rumor, continuation, conclusion, and NPC transmissions, counting prefixes, titles, and separators; NPC message narratives are additionally limited to 100 characters.

Event categories are normalized by case to `Storyline`, `Rumor`, `Distress`, `Economic`, `Mystery`, `Scientific`, or `Pirate`. Market proposals use the `marketModifierPct` field; the equivalent `modifier` alias is normalized into that field and still passes the same integer and range validation. Rejections are written to the cycle audit; no gameplay mutation occurs. A valid `NO_ACTION` creates no event.

Allowed actions:
1. `NO_ACTION`: The AI concludes the galaxy is already busy or balanced. No game state is mutated.
2. `POST_NEWS`: Publishes an authoritative news bulletin to the Galaxy News Feed (`GalaxyLog`).
3. `POST_RUMOR`: Publishes an unverified spacer rumor, distress chatter, or mystery signal to `GalaxyLog`.
4. `SEND_NPC_MESSAGE`: Publishes a galaxy-wide public NPC transmission through the supported alert channel and `GalaxyLog`. The complete rendered transmission, including its NPC prefix, must fit within 250 characters; generated NPC narrative is kept to 100 characters with a 200-character assembled-message target. It is not a direct ship-to-ship hail and has no co-location bypass.
5. `CREATE_CONTRACT`: Generates a bounded PvE contract objective (`PirateKill`, `AlienKill`, or `ObjectiveCleared`) at an eligible starport. Rewards are server-calculated via `PveContractService.CalculateScaledContractReward`.
6. `CREATE_DISCOVERY`: Deploys an exploration adventure target (`derelictship`, `alienartifact`, `derelictresearchstation`, `abandonedship`, `stasispod`, `derelictspacestation`) in an eligible outer-ring sector.
7. `CREATE_MARKET_EVENT`: Establishes a temporary bounded commodity price modifier (`fuel`, `organics`, `equipment`) at an eligible port within $[-30\%, +30\%]$ for 4–24 hours via `GalaxyDirectorMarketModifier`. Its public market advisory includes the configured duration in hours.
8. `CONTINUE_EVENT`: Advances an eligible active or completed storyline, linking `ParentEventID` and preserving `StorylineID`.
9. `CONCLUDE_EVENT`: Resolves an eligible active storyline. An accepted, unfinished PvE contract cannot be concluded out from under its player.

**Fail-Closed Privacy & Hidden Data Leakage Protection:**
When an event has `Visibility = 'Regional'` or `'Hidden'`, or targets an unvisited sector/port/planet, `ValidateProposal()` scans generated text fields (`Title`, `Narrative`, `PublicClue`, `NpcNarrativeFact`) using sector-number boundaries and literal entity-name matching. If the privacy scan cannot verify hidden entity names, the proposal is rejected. Player-facing pulse and away summaries mask titles, narratives, and locations until the commander has visited the associated sector; public GalaxyLog entries use a clue or generic dispatch for restricted events.

**Grounded NPC Memory Validation:**
The proposal may attach an `npcNarrativeFact` only to a `SEND_NPC_MESSAGE` with a named notable NPC present in the world snapshot. The fact is limited to 300 characters and committed to `dbo.GalaxyDirectorNpcMemory` only with the accepted event. Each NPC retains up to `GalaxyDirectorNpcMemoryLimit` recent memories (default 5).

#### 19.7.4 Major Events & Cooperative Objectives
- **Rare Major Events:** Major galactic incidents (12–48 hour duration) represent significant galactic crises or opportunities. They are gated by `GalaxyDirectorMajorEventsEnabled` and a 7-day cooldown (`GalaxyDirectorMajorEventCooldownDays = 7`). Cooldown expiration permits but never forces the Director to spawn a major event.
- **Cooperative Directives:** Events may define community objectives with `CooperativeObjectiveType` (`CommodityDelivery`, `SectorSurvey`, `AnomalyInvestigation`) and a target quantity. Pirate suppression is not currently enabled because the combat path does not yet provide a retry-stable source identifier.
- **Idempotent Contribution Ledger:** Player contributions are recorded in `dbo.GalaxyDirectorCooperativeContribution` with a unique constraint on `(DirectorEventID, SourceType, SourceID)`:
  - Commodity sales use the economic ledger trade ID.
  - Sector visits and anomaly investigations use event/player source keys.
  Duplicate submissions return the current total safely without double-counting. When the target amount is met, the event phase automatically transitions to `Resolved`.

#### 19.7.5 Player Observability & "Since You Were Away" Telemetry
- **Preserved Connection Window:** `Player.lastConnectionUtc` and `Player.previousConnectionUtc` track player presence. When a commander enters a galaxy (`GalaxyOps.PlayerLaunchedGalaxy`), `previousConnectionUtc` is preserved from `lastConnectionUtc` before recording the new connection time. This ensures that opening the cockpit does not wipe out the away window.
- **Player API Endpoints (`ServerController.cs`):**
  - `getgalaxypulse` (`galaxyID`): Returns active in-universe signals, major events, cooperative progress tracks, and local relevance indicators (`GalaxyPulseItemDto[]`).
  - `getawayactivity` (`galaxyID`): Computes galactic highlights, local relevance alerts, and active crises that transpired between `previousConnectionUtc` and `currentConnectionUtc` (`SinceYouWereAwaySummaryDto`).
- **Canonical React UI Components:**
  - `GalaxyPulsePanel.tsx`: Single authoritative telemetry feed with live beacon animations, filter tabs (All Signals, Major Crises, Cooperative Directives, Local Operations, Rumors), stat counters, and cooperative progress bars.
  - `GalaxyPulseModal.tsx`: Header-accessible modal launched via the "GALAXY PULSE" action button on `GameHeader.tsx`.
  - `CommunicationsView.tsx`: Integrated "Galaxy Pulse" tab within the Communications Console.
  - `LoginEventsModal.tsx`: Displays "WHILE YOU WERE AWAY" intelligence reports alongside the commander event log upon reconnecting.

#### 19.7.6 Hard Safety Boundaries
The Director has **no mechanical pathway** to:
- Attack a player or initiate PvP combat.
- Destroy player ships, ports, planets, mines, or fighters.
- Spend player turns, credits, or items.
- Alter player XP, level, alignment, ownership, or corporation status.
- Target or spawn discoveries in Ring 0 (Federation Safe Zone).
- Bypass safe-zone, combat, or ownership protections.
- Run arbitrary Sectorum commands or execute raw SQL.
- Violate economic price bounds or supply invariants.

Director events do not have authority over player state. Contracts use the existing PvE contract service rules and rewards; discoveries are placed only in eligible outer-ring sectors. Market modifiers are restricted to `[-30%, +30%]`, applied once in `PortEconomy`, and checked again against the active event's status and expiry on each authoritative quote. Quote versions include modifier identity and expiration so activation, cancellation, and expiry invalidate cached quotes. A filtered unique SQL Server index prevents two active modifiers for the same galaxy, port, and commodity.

#### 19.7.7 Persistence Model
Director state is persisted in SQL Server tables:
- `dbo.GalaxyDirectorCycle`: Cycle claim and audit, including execution mode, scheduled slot, status, model, snapshot, prompt, response, proposal, and result. `UX_GalaxyDirectorCycle_Slot` is a filtered unique index on `(GalaxyID, ScheduledCycleTime)` for `ExecutionMode='Scheduled'`. Each live scheduled claim is committed before the model call. Concurrent IIS workers and scheduler retries race on this database key; only one can claim a slot, and a timeout after commit cannot create a second event set.
- `dbo.GalaxyDirectorDecision`: Per-proposal audit and retry idempotency record within a cycle. Stores `DecisionIndex`, `ActionType`, `Category`, `ProposalJson`, `ValidationStatus`, `RejectionReason`, and `CreatedEventID`, indexed uniquely by `UX_GalaxyDirectorDecision_CycleIdx` on `(CycleID, DecisionIndex)`. Reclaimed cycles skip recorded indexes; accepted event effects and their audit row share one transaction.
- `dbo.GalaxyDirectorEvent`: Durable events and storylines with cycle and parent foreign keys, associated discovery/contract references, and V2 metadata: `IsMajorEvent`, `Phase`, `Visibility`, `CooperativeObjectiveType`, `CooperativeTargetAmount`, `CooperativeCurrentAmount`, `PublicClue`, and `CorporationID`. `FK_GalaxyDirectorEvent_Cycle` uses `ON DELETE SET NULL`.
- `dbo.GalaxyDirectorCooperativeContribution`: Authoritative contribution ledger with unique constraint `UX_GalaxyDirectorCoop_Source` on `(DirectorEventID, SourceType, SourceID)` ensuring strict idempotency.
- `dbo.GalaxyDirectorNpcMemory`: Persistent grounded NPC narrative memory linked to committed events, pruned to 5 entries per NPC.
- `dbo.GalaxyDirectorMarketModifier`: Bounded modifier linked to its Director event. It applies only while both modifier and event are active and unexpired.
- `dbo.GalaxyDirectorEventInteraction`: One row per event, player, and interaction type.

#### 19.7.8 Configuration & Administration
Settings in `sectorum.config` / `AppSettings`:
| Key | Description | Default |
|---|---|---|
| `GalaxyDirectorEnabled` | Global toggle enabling or disabling the Galaxy Director. | `true` |
| `GalaxyDirectorProvider` | Active AI provider (`"Gemini"` or `"ChatGPT"`). | Same as `AiNpcChatProvider` |
| `GalaxyDirectorTimeoutSeconds` | HTTP request timeout for model generation. | `30` |
| `ChatGptDirectorModel` | Preferred ChatGPT model for Director evaluations; selected only if listable. Independent of NPC model configuration. | `"gpt-5.6-luna"` |
| `ChatGptDirectorFallbackModel` | Director-only fallback when its preferred model is not listable; Director reasoning policy follows it. | `"gpt-5.5"` |
| `ChatGptDirectorReasoningEffort` | Director-only ChatGPT reasoning effort (`none`, `low`, or `medium`). | `"medium"` |
| `GalaxyDirectorAuditRetentionDays` | Positive number of days to retain audit cycles before automatic deletion. Invalid or non-positive values use the default. | `30` |
| `GalaxyDirectorMajorEventsEnabled` | Enables generation of rare major events. | `true` |
| `GalaxyDirectorMajorEventCooldownDays` | Cooldown period between major events in a galaxy. | `7` |
| `GalaxyDirectorMaxActiveMajorEvents` | Maximum concurrent major events per galaxy. | `1` |
| `GalaxyDirectorNpcMemoryLimit` | Recent narrative memories retained per NPC and galaxy. | `5` |
| `GalaxyDirectorReturnSummaryEnabled` | Enables the player-facing away activity summary. | `true` |
| `GalaxyDirectorAllowForcedLiveRuns` | Allows administrator-only duplicate live debug cycles; leave disabled in production. | `false` |
| `SchedulerSecret` | Shared secret header required for scheduler endpoints. | `C:\SectorumData\sectorum.config` |

The scheduled PowerShell task allows 300 seconds for the bounded concurrent galaxy batch. ASP.NET allows 360 seconds for the endpoint request, so the host timeout exceeds the scheduler's request timeout. The task log reports partial completion with per-galaxy rejection details while keeping a failing task exit code when any galaxy remains rejected or failed.

Administrative endpoints in `ServerController.cs`:
- `rungalaxydirector`: Runs Director evaluation for all active galaxies or a specific galaxy (`long0 = galaxyID`, `int1 = dryRun`, `int2 = force`).
- `getdirectorevents`: Lists active and recent Director events for diagnostics (`long0 = galaxyID`, `int1 = activeOnly`).
- `canceldirectorevent`: Administrator command to cancel an active Director event and revert its mechanical effects (`long0 = eventID`).

#### 19.7.9 Shared AI Provider Infrastructure
ChatGPT Director and NPC conversation consumers share the Responses API transport, OAuth token refresh manager, and model discovery service, while keeping independent model, fallback, and reasoning settings. NPC ChatGPT requests use `gpt-5.6-luna` with effort `none`; Director requests use `gpt-5.6-luna` with effort `medium`. Fallback selection retains the consumer's reasoning policy. Unsupported effort settings fail closed, and a model API rejection is recorded as a failed cycle rather than retried at another reasoning level. The shared transport preserves full output; the NPC consumer applies its 300-character dialogue limit, while the Director receives its complete structured proposal. Gemini consumers share `GeminiGenerateContentClient` for authenticated GenerateContent transport, timeout, HTTP errors, and response parsing while keeping separate prompts, generation settings, and reply validation. No Director-specific auth or transport stack is maintained.

SQL Server is the exclusive runtime database for Director persistence. The authoritative schema is in `General/dbcreate.txt`; upgrades use `Update SQL/migration_galaxy_director_v2.sql`. PostgreSQL and SQLite Director migrations are not maintained.

### 19.8 Outer Rim Navigation & Commander Research

Outer Rim position is stored on both `dbo.Player` and `dbo.Ship` as a `LocationType`, region ID, and local sector number. Core and Outer Rim positions are mutually exclusive under the location check constraints. The player and ship save paths clear the inactive location columns before persistence so a return from the Outer Rim cannot leave stale region IDs that violate the constraints. Forced ship relocation records the prior typed location, then clears Outer Rim columns when placing the ship in core space. `dbo.OuterRimRegion`, `OuterRimSector`, `OuterRimWarp`, `OuterRimGateway`, and `OuterRimSurvey` hold temporary region topology, active gateway lifetimes, and player survey tiers. Region generation writes the region, its sectors, and connecting warps in one transaction and requires a valid core anchor sector. Gateway creation requires an active region, a valid core sector, and its entry sector. Gateway entry and exit update player/ship current and last locations together, verify the authoritative current ship and gateway location, require the current sector-entry encounter to be resolved, and increment the gateway passage count transactionally. Gateway traversal, Outer Rim movement, gateway creation, and expiry evacuation use a consistent region-first lock order. Outer Rim movement accepts only a recorded outgoing warp in the same active region; it spends the ship's warp turn cost and updates player/ship locations atomically. Docked, landed, and tow-linked ships cannot traverse a gateway.

`OuterRimSurvey` is unique per galaxy, player, region, and local sector. The survey command verifies the active region and authoritative player/ship location inside the same transaction as the survey write. Unsurveyed map data hides hazards and discoveries; a spectrographic scanner records the analyzed tier. First-time surveys feed survey milestones, while first-time analysis feeds anomaly milestones only for sectors that contain a hazard or discovery. `dbo.ResearchProject`, `ResearchProjectRequirement`, `CommanderResearchProgress`, and `CommanderResearchRequirementProgress` store project definitions and player progress. The research API exposes the dashboard and permits the seeded Outer Rim Survey Protocol to start; requirement updates and project completion are transactional and scoped by galaxy and player.

The React Starmap switches to local-sector selection and direct recorded-warp travel while the player is in the Outer Rim, and the Research view displays project status and requirement progress. Director scheduling and Exturn activation are separate: Director cycles queue only a bounded plan, while Exturn rechecks eligibility and performs the atomic region-and-gateway creation. The generated region uses the server's procedural map generator, weighted by the approved theme; the Director supplies its display title/narrative, theme, and duration rather than inventing custom mechanics. Expired or gateway-less regions are collapsed and stranded ships/players are moved to a verified core sector in one transaction during Exturn; failed evacuations can be retried on later Exturns.

`General/dbcreate.txt` is the authoritative fresh-install schema. Existing SQL Server databases must have the Galaxy Director V2 schema from `Update SQL/migration_galaxy_director_v2.sql`, then apply `Update SQL/migration_galaxy_director_phase1.sql`, `Update SQL/migration_world_location_phase2.sql`, `Update SQL/migration_world_location_phase3_outerrim_research.sql`, and `Update SQL/migration_outerrim_director_lifecycle.sql` in that order. The phase 3 migration creates the Outer Rim/research schema and installs the current `SaveShip`, `SavePlayer`, and `MovePlanetAndShipsOnPlanet` procedures; the lifecycle migration adds the queued schedule table and one-time closing-warning timestamp. The planet-move procedure canonicalizes both current and previous world locations so it remains valid after a gateway return. The runtime uses SQL Server through `System.Data.SqlClient`; PostgreSQL and SQLite are unsupported and require no migration.

---

## 20. NPC Catalog (Aliens, Pirates, Police, Karen, Scraps, Tom, Blorp)

| NPC Name | Vessel Name | Vessel Class | Primary Territory | Personality & Behavioral Mechanics |
|---|---|---|---|---|
| **Assistant Regional Orbit Supervisor Karen** | *The Entitlement Express* | Wayfarer | Ring 1 | Officious, entitled bureaucrat demanding permits and complaining about space turbulence. Relocates across Ring 1 each Exturn; revives immediately if destroyed. |
| **Service Drone Theta ("Scraps")** | *Scraps* | Huntsman | Ring 0 | Malfunctioning service droid offering dubious, improvised ship repairs. Patrols Imperial Ring 0; reassembles with full stats each Exturn. |
| **Tinfoil Tom** | *The Great Cursor's Vessel* | Wayfarer | Sectors 1–100 | Fourth-wall breaking conspiracy theorist warning of "The Devs" and "The Great Cursor". Relocates every Exturn and 30-min turn tick. |
| **Blorp from Alpha Centauri** | *The Family Truckster* | Wayfarer | Sectors 1–300 | Naive alien family tourist asking for directions to fast food and taking selfies. Relocates every Exturn and 30-min turn tick. |
| **Imperial Police Fleet** | *The Law Liberator*, etc. | Law Enforcer | Rings 0 & 1 | Enforces Federation law, claims player bounties, and intercepts outlaws in Imperial space. Returns to core rings on Exturns. |
| **Roaming Pirates** | *The Star Saber*, etc. | Huntsman, Marauder | Wild Space | Opportunistic raiders attacking vulnerable traders. Revives in Pirate Nests and maintains density targets. |
| **Alien Fleets (10 Species)** | Species-specific | Alien Cruisers | Alien Territories | Defends homeworlds, patrols native territories, and trades signature goods with aligned commanders. |

---

## 21. Player Communications, Subspace Mail & Tavern Wall

- **Ship-to-Ship Hails (`sendhail`):** Direct real-time hailing between co-located uncloaked vessels in the same sector.
- **Subspace Mail (`sendemail`):** Persistent asynchronous mail stored in the `Email` table. Supports personal and corporate group messaging. The player directory and server-side recipient validation restrict personal mail to non-NPC, non-alien players in the active galaxy. Delivery queues a `newemail` player notification from the sending commander; clients also reconcile unread mail from the persisted inbox so messages remain visible after a missed live event or login.
- **Galaxy Radio Broadcasts:** Galaxy-wide emergency broadcasts and system notifications delivered via `GalaxyMessenger`.
- **Tavern Wall (`posttavernwallmessage`):** Localized message board attached to ports. Messages persist per port and can be viewed by all docking commanders. Galaxy-news announcements retain the post text but use player ID `0` and the attribution “Someone posted” so the author is not exposed through news content or metadata.

---

## 22. Corporations & Custom Logos

### 22.1 Corporate Hierarchy & Shared Assets

- **Formation:** Players found corporations via `formcorporation` ($50,000$ credits). Maximum membership: 5 pilots (`maxPlayersInCorp`).
- **Shared Assets:** Members share access to corporate planets, deployed fighters/mines, and docked corporate vessels.
- **Corporate Executive Ships:** The *Executive Leviathan* is purchasable exclusively by active corporate CEOs.
- **Ship Ownership Approval:** Effective ownership changes on corporate ships enter the `ShipOwnershipApproval` queue for CEO review. Requests support pending, approved, rejected, cancelled, expired, and consumed states; decisions and cancellations are idempotent and re-check current CEO/ship/corporation state inside the transaction.

### 22.2 Custom Logo Pipeline & Entitlement Sync

The ASP.NET backend runs as the IIS `/api` sub-application. Web API attribute route prefixes are relative to that application root: `LogoController` uses `logos` and `PictureController` uses `pictures`, while clients address them externally as `/api/logos/...` and `/api/pictures/...`.

Custom corporate logos can be unlocked either via an active qualifying subscription (**Private Galaxy Hosting** or **Sectorum Bundle**) or à la carte via a standalone **$0.99 Custom Corporation Logo** one-time cosmetic purchase:

1. **Dual Scoping Model:**
   - **Purchased Entitlement:** Scoped to `(UserID, GalaxyID, CosmeticKey = 'custom_corporation_logo')` in `dbo.GalaxyCosmeticEntitlement`. Valid for the lifetime of that galaxy. Preserved across character resets within that galaxy (replacement commanders inherit the entitlement).
   - **Uploaded Logo Assets:** Scoped to `(GalaxyID, PlayerID)` in `dbo.UserCorporationLogo` and `dbo.PlayerCorporationLogoProfile`. Independent uploads, revisions, moderation statuses, and corporate assignments per galaxy.
2. **Access Evaluation:**
   `HasCustomLogoEntitlement(UserID, GalaxyID)` evaluates:
   `HasActiveSubscription(UserID) OR HasActiveGalaxyCosmeticEntitlement(UserID, GalaxyID, "custom_corporation_logo")`
3. **Upload & Moderation:**
   Commanders upload logos via `/api/logos/upload` (accepting PNG/JPG/WebP up to 2MB). React normalizes the configured API base path and summarizes HTML server errors instead of exposing full error pages in the UI. Regular uploads enter `Pending` moderation and send an email to configured `AdminEmail` (falling back to `SmtpFromEmail`) with the account, filename, scope, and moderation-queue link. Email delivery failures are logged without failing the upload. Logos are reviewed in the Admin Panel (`/Admin/Logos`). Rejected uploads include the moderator note in the player's status response. Super-admin uploads auto-approve.
4. **Corporate Assignment & Resolution:**
   - CEOs apply approved logos to their corporation via `applylogotocorporation`, storing `Corporation.CustomLogoID` and `CustomLogoAppliedDate`. When an already-applied logo is approved as a replacement, the corporation binding moves to the new approved row.
   - `Corporation.ResolveCorporationLogoData()` evaluates live entitlement (subscription or galaxy cosmetic), verifies the logo row matches `c.CustomLogoID` and `c.GalaxyID`, and confirms `Approved` and `Stored` status.
5. **Physical Asset Protection:**
   File deletion operations in `LogoController`, `AdminController`, and `GalaxyManager` (`ClearExpiredLogos`, `DeleteAccountLogo`) use reference-counted checks (`SELECT COUNT(*) FROM dbo.UserCorporationLogo WHERE FileKey = @FileKey AND FileStatus = 'Stored' AND LogoID <> @LogoID`). If other records share the same physical `FileKey` (such as cloned legacy rows), physical disk files are preserved.
6. **Grace Period & Expiration:**
   If entitlement access lapses without a qualifying subscription, corporations lose logo display immediately, and personal logo profiles enter a **30-day grace period** before scheduled deletion. Galaxy-scoped cleanup applies only to that galaxy; account-level cleanup is restricted to legacy unscoped logo rows and assignments. Reactivation or re-purchase before deletion cancels pending cleanup.

### 22.3 Custom Player Picture Pipeline & Account Entitlement

Custom player / commander pictures are account-wide cosmetics belonging to the `SectorumUser` (`UserID`), unlocking the ability to upload a personalized commander portrait displayed on the Commander Profile and in Corporation rosters. The standalone one-time purchase costs $1.00:

1. **Account-Wide Entitlement:**
   - **Purchased Entitlement:** Modeled in `dbo.UserCosmeticEntitlement` keyed by `(UserID, CosmeticKey = 'custom_player_picture')`. Survives character resets and applies across all galaxies.
   - **Payment Auditability:** `dbo.UserCosmeticPurchaseHistory` records immutable purchase, payment-success, refund, and dispute event rows with Stripe Session ID, Payment Intent ID, Charge ID, event ID, amount in minor units, refunded amount, and currency, while `UserCosmeticEntitlement` tracks current state. Payment Intent success and reversal events use trusted payment metadata to correlate records even when webhook delivery order varies. Checkout fulfillment checks prior refund or lost-dispute events for the same Payment Intent and cannot reactivate that payment.
2. **Access Evaluation:**
   `HasCustomPlayerPictureEntitlement(UserID)` evaluates super-admin access, an active `private_galaxy_basic` subscription entitlement (including the Sectorum Bundle mapping), or an active `custom_player_picture` account cosmetic entitlement.
3. **Upload & Processing Pipeline:**
   - Commanders upload pictures via `POST /api/pictures/upload` (accepting PNG/JPG/WebP up to 2MB).
   - Server validates image data using SixLabors ImageSharp, resizes/crops to 256x256 square PNG, and computes SHA-256 `ContentHash`.
   - Checks daily upload limit (max 5/day), rejection cooldown (1 hour), and abusive hash block (`SELECT 1 FROM dbo.UserPlayerPicture WHERE ContentHash = @Hash AND IsAbusiveBlocked = 1`).
   - Super-admin uploads auto-approve. Regular uploads enter `Pending` moderation in `dbo.UserPlayerPicture` and trigger an email to configured `AdminEmail` (falling back to `SmtpFromEmail`) with the account, filename, and moderation-queue link. Email delivery failures are logged and do not fail the upload. Admin approval, rejection, hide, restore, file deletion, and hash-blocking POST actions require ASP.NET MVC anti-forgery tokens.
4. **Serving & Private Preview:**
   - **Public Serving:** `GET /api/pictures/users/{userID}/picture` rechecks account, moderation, file, and entitlement state on each request, then serves the active 256x256 image with ETag revalidation. Requires **both** `ModerationStatus = 'Approved'` and effective entitlement. Returns 404 if missing, pending, lapsed, or admin-hidden.
   - **Private Preview:** `GET /api/pictures/user/picture/{pictureId}` allows authenticated owners to preview their own stored uploads. React fetches the image with `X-Sectorum-Session` and displays it through a temporary object URL.
   - **Profile and Roster Integration:** `GetCorporationMembers` returns lightweight metadata `HasCustomPlayerPicture` (1 only when approved, stored, and entitled) and `PlayerPictureRevision` without returning image blobs. `Player.LoadPlayer` maps those fields for roster serialization; both My Corporation and public corporation directory detail rosters load member profiles with EXP and level, render eligible portraits, and fall back to default `crewcaptain.png` artwork when a picture is absent or ineligible. The `getplayer` command adds the same metadata for the signed-in commander.
5. **Independent Moderation & Hard Release Gate:**
   - Moderation statuses: `Pending`, `Approved`, `Rejected`, `Hidden`, `Superseded`, `Canceled`.
   - `Hidden` strictly denotes explicit administrative moderation action.
   - **Hard Release Gate:** An admin-`Hidden` picture is **never** unhidden or reverted by billing events (refund, repurchase, subscription activation, renewal). Billing events only activate/deactivate the entitlement and schedule/cancel grace periods.
6. **Grace Period & Abuse Controls:**
   - If account-cosmetic or hosting-subscription access lapses, public serving halts immediately and `UserPlayerPictureProfile` enters a 30-day grace period when no other access source remains. Re-purchase or subscription reactivation within 30 days clears the grace period and restores serving of existing approved pictures.
   - Rejected and superseded assets are queued for deletion. After a lapse grace period, expired pictures are purged by housekeeping `ClearExpiredPlayerPictures()`.
   - Physical asset deletion (`DeletePictureFile`) uses reference counting across identical file keys.
   - Abusive hash blocking (`BlockPictureHash`) sets `IsAbusiveBlocked = 1`, blocking that image hash across all users permanently.

### 22.4 Name a Star Pipeline & Entitlement

Name a Star is a galaxy-scoped cosmetic purchase. Players buy a $1.00 one-credit pack or a $4.00 five-credit pack, then use one credit to name one available decorative star. Names are visible to all current galaxy members on the React starmap and do not affect gameplay.

1. **Decorative Star Pool:** `dbo.GenerateGalaxyDecorativeStars` creates deterministic candidate coordinates from distinct sector grid coordinates. The default pool is 250 per galaxy; `StarNaming_DefaultPoolSize` can set a value from 1 to 5000. The migration backfills active, completed galaxies, and Big Bang generation creates a pool for new galaxies. `dbo.GalaxyDecorativeStar` holds the immutable coordinate and visual fields.
2. **Financial Records:** `dbo.GalaxyStarNamingPurchase` stores each pack and its cached remaining count. `dbo.GalaxyStarNamingPaymentEvent` records checkout, successful-payment, refund, and dispute events with a unique Stripe event ID; orphan events can be correlated when checkout fulfillment arrives later. `dbo.GalaxyStarNamingTransaction` records credit deltas, and the user/galaxy balance is `SUM(CreditDelta)`.
   - For a free support grant, run `General/Grant-FreeStarCredits.ps1`. It reads database settings from `C:\SectorumData\sectorum.config`, prompts for the account `UserID` and target `GalaxyID`, and grants 3 credits by default (`-CreditCount` can override the amount).
3. **Claims:** `dbo.GalaxyNamedStar.DecorativeStarID` is the authoritative claim. Filtered unique indexes protect active star and display-name claims. `dbo.ClaimAndNameStar` validates the star, name uniqueness, funded purchase, and remaining balance before atomically consuming a credit and inserting the claim. Transaction-scoped application locks serialize balance and star claims.
4. **Refunds and Disputes:** A full refund or lost dispute revokes unused credits and removes funded stars from public rendering while preserving moderation history. An unexpected partial refund revokes unused credits and leaves existing stars visible for admin review. A newly opened dispute is recorded without revoking credits. Admin credit returns require a still-paid source purchase.
5. **Moderation:** `/Admin/NamedStars` supports name edits, hide, restore of hidden stars, and revoke, with optional return of one credit. Human actions are written to `dbo.GalaxyNamedStarModerationLog`. A character reset does not remove galaxy-scoped star purchases or claims.
6. **React Map and Access:** The `getstarnamingstatus`, `getvisiblenamedstars`, and `geteligiblestars` commands require the authenticated user to have a character in the requested galaxy. The map loads public approved claims and the remaining decorative candidates. `starmapLayout.ts` places candidate stars at half-grid offsets in the open spaces between sector cards. PixiJS renders clickable star cores, zoom-gated named-star labels and details, and a locally persisted stars visibility toggle. The profile's **Enter Star Naming Mode** action navigates to the map; clicking an eligible star opens the 3–32 character naming modal.
7. **Configuration and Migration:** `PlanRegistry` maps `star_naming_1` and `star_naming_5` to `Stripe_PriceId_StarNaming1` and `Stripe_PriceId_StarNaming5`. Configure both prices on `/Admin/Billing`. Apply `Update SQL/migration_name_a_star.sql` in SQL Server Management Studio. The application uses SQL Server only; PostgreSQL and SQLite are unsupported and need no migration.

### 22.5 Account-Wide Visual Themes & Interface Customization

Visual themes provide account-wide cosmetic color customization across the React interface without altering gameplay, starmap markers, or combat telemetry:

1. **Available Themes:**
   - `dark_electric`: Canonical Sectorum military telemetry console (cyan accents, slate-blue surfaces). Free and active by default; never requires purchase.
   - `theme_amber_terminal`: Warm monochrome cathode amber display ($1.00 target, one-time).
   - `theme_green_phosphor`: High-contrast P1 phosphor radar console ($1.00 target, one-time).
   - `theme_federation_blue`: Naval bridge interface with deep indigo surfaces and cerulean telemetry ($1.00 target, one-time).
   - `theme_nebula_purple`: Deep void violet with interstellar magenta accents ($1.00 target, one-time).
   - `theme_crimson_pirate`: Outlaw raider terminal with garnet chrome (`#d63353`) and brass (`#d97706`) ($1.00 target, one-time). Danger states remain distinct neon hazard red (`#ff1744`) to guarantee tactical separation.
   - `theme_retro_bbs`: High-contrast 16-color ANSI console with cyan and amber on pitch black ($1.00 target, one-time).
2. **Server Authority & Fallback:**
   - Stored in `dbo.UserThemePreference` (`UserID` PK, `SelectedThemeKey`, `UpdatedDate`). Apply `Update SQL/migration_theme_customization.sql` in SQL Server before deployment; PostgreSQL and SQLite are not supported runtime engines.
   - `PaymentService.GetEffectiveSelectedTheme(userID)` is the centralized server authority. It resolves active entitlement from `dbo.UserCosmeticEntitlement` (`CosmeticKey = themeKey`). If unentitled or invalid, it automatically falls back to `dark_electric` and persists the correction.
   - Login, Google Login, and `resumesession` projections populate `user.selectedTheme` through this helper.
3. **Billing & Lifecycle:**
   - Standalone one-time Stripe purchases mapped via `PlanRegistry` with isolated billing families (`theme_<key>`). Theme prices are configured as $1.00 in Stripe; `getthemestatus` returns the configured catalog price and purchase availability to the client.
   - Webhook `checkout.session.completed` fulfills via `PaymentService.FulfillUserCosmeticCheckout` granting the theme entitlement.
   - Refunds and lost disputes revoke the entitlement via `PaymentService.RevokeUserCosmeticEntitlement`; if the revoked theme was active, `UserThemePreference` resets to `dark_electric`.
4. **React Client Architecture:**
   - Initialized at page load via a zero-flash inline script in `index.html` reading `localStorage.getItem('sectorum.react.themeHint')` and applying `data-theme` to `document.documentElement`.
   - `useThemeStore.ts` manages authoritative selection, server status synchronization, and non-destructive ephemeral live previews.
   - Profile Customization tab hosts `<ThemeCustomization />` allowing live interactive previews with immediate DOM reflection before choosing to purchase or select.


---

## 23. Activity & Galaxy Logging (News Events)

Authoritative gameplay events invoke `GalaxyManager.AddGalaxyLogEntry()`:
- **Tracked Event Categories:**
  - **Travel & Discovery:** First Flight completions, Caprica discoveries, alien homeworld first contacts.
  - **Combat & Destruction:** Ship destruction, player kills, escape pod ejections, base destructions.
  - **Trade & Economy:** High-value artifact sales, Void Market listings, major port transactions.
  - **Casinos & Gambling:** Casino game wins, losses, and ties.
  - **Corporations:** Corporation founding, CEO leadership transfers, corporate mergers.
  - **Loan Recovery:** Unpaid origin-story loaner repossessions and replacement-ship notices.
  - **Galaxy Presence:** `playerlaunchedgalaxy` records a non-personal public arrival entry when a commander enters a galaxy (posting `{PlayerName} logged in via S.W.A.R.M.` when launched from S.W.A.R.M. or a randomized arrival flavor string for other clients). `playerleftgalaxy` removes that commander from active-player presence but intentionally does not create a public departure news entry. React, Flutter, and S.W.A.R.M. all use these commands in their galaxy entry/exit flows.
- **Delivery:** Log records reside in the `GalaxyLog` table and are fetched via `getgalaxylogmessages`.
- **Public Activity Feed:** The unauthenticated-style public query `(galaxyID=0, playerID=0)` returns non-personal activity from the recent server window; it does not suppress the current commander's public arrival entry. React deduplicates and sorts the response for the login-screen feed and polls it every 30 seconds while that screen is mounted.
- **Return Notices:** Personal records marked `ShowAtLogin` are retrieved by `newssincelastlogin` when a commander returns. The endpoint returns only unviewed records for that player and marks each returned record viewed, covering events such as bank tax, mine damage, ship destruction, Imperial towing, and loaner-ship repossession. The React cockpit keeps the returned records in session state and lets the commander reopen the return log from the persistent header after closing it; this does not change the shared server or Flutter retrieval semantics.
- **Personal News Archive:** React's Communications → Personal News tab calls `searchgalaxylog` with the server-side `PersonalNews` display type. It returns only the authenticated player's `ShowAtLogin` records, never changes `MessageViewed`, and caps the requested range to 30 days. The existing Exturn purge removes ordinary logs after 5 days and personal return-news after 30 days.
- **Arrival Message Separation:** `PlayerArrivalMessage` is a separate one-time player-record field used for the legacy lost-transmission dialog. It is not the source of News Since Last Login and is not changed by the Personal News archive.

---

## 24. Casino Gaming & Banking

```
┌────────────────────────────────────────────────────────────────────────────────────────┐
│                                CASINO ARCHITECTURE                                     │
│                                                                                        │
│  Player at Starport Casino ──► startcasinogame (Wager, GameKey)                        │
│                                     │                                                  │
│                                     ├─► Deduct Wager (if DeductInitialWager=true)       │
│                                     ├─► CasinoGame.GetStartGameData(wager)             │
│                                     │   Generates hidden server state                  │
│                                     ├─► Returns GetClientVisibleState (filtered)        │
│                                     │                                                  │
│                                     ▼                                                  │
│                          casinocommand (GameKey, arg1..5) [Interactive Games]           │
│                                     │                                                  │
│                                     ├─► CasinoGame.RunGameCommand(player, args)        │
│                                     │   Server validates, transitions phases            │
│                                     ├─► Returns only newly revealed information         │
│                                     │                                                  │
│                                     ▼                                                  │
│                          playerendscasinogame (Game, CreditsWon)                       │
│                                     │                                                  │
│                                     ├─► Verify CreditsWon ≥ 0                          │
│                                     ├─► CasinoGame.IsValidSettlement(data, creditsWon) │
│                                     ├─► Credit ship (if creditsWon > 0)                │
│                                     ├─► Log with GetEffectiveWager for net calculation  │
│                                     └─► Clear Active Game Data Atomically              │
└────────────────────────────────────────────────────────────────────────────────────────┘
```

### 24.1 Supported Casino Games & Server Verification

Casino games operate under server-enforced settlement contracts. All hidden state is stripped from the client via `GetClientVisibleState` and the `PrepareForSerialization` pipeline.

**Universal accounting contract:**
- **Start:** `credits -= wager` (exception: `DeductInitialWager = false` for Zetrona).
- **Settlement:** `creditsWon` must be ≥ 0. Loss = 0, Tie = wager (refund), Win = gross payout.

| Game | Key | Max Wager | Payout | Command Protocol |
|------|-----|-----------|--------|-----------------|
| **Procyon** | `procyon` | Temporarily disabled | Win: wager×2, Tie: 0, Loss: 0 | PLAY:{cardId}:{targetId}:{rev}:{requestId}/FORFEIT:{rev}:{requestId} |
| **Korva's Vault** | `korvasvault` | $250,000 | Streaks 1.5x–10x, CASHOUT or FORFEIT | HIGHER/LOWER/CASHOUT/FORFEIT |
| **Zygon's Gambit** | `zygonsgambit` | $250,000 | Multiplier grid, 5 mines | REVEAL:{index}/CASHOUT |
| **Drift Racer** | `driftracer` | $500,000 | Win/Place/Show odds (integer division) | SELECT:{racer}:{type}/STARTRACE |
| **Blork Flork Scimitars** | `blorkflorkscimitars` | $100,000 | Win: 2.5×, Tie: wager, Loss: 0 | PICK:BLORK/FLORK/SCIMITARS |
| **Zetrona Wheel** | `zetronawheel` | $500,000 total | Segment multiplier × bet + bet | BET:{seg}:{amt}/REMOVEBET:{seg}/SPIN |

**Game-specific rules:**
- **Procyon:** Server-authoritative 50-card strategic deck game vs House AI. New server-hosted sessions are temporarily disabled through `AllowsNewGameStart` while gameplay testing continues; existing sessions remain recoverable and settleable. Selecting Procyon in React starts its complete local no-wager practice match immediately, without using the casino API or mutating credits. The wagered implementation deducts the initial wager on start when re-enabled. It uses optimistic concurrency with explicit database reload reconciliation on failure. Active-game locking in `PlayerOps.StartCasinoGame` combined with atomic credit mutations (`OUTPUT INSERTED.Credits`) ensures zero credit desynchronization. Player commands use a normalized body request ID, canonical fingerprint, and revision fencing; identical retries replay the cached client DTO, changed fingerprints conflict, and stale revisions return `STALE`. No-target cards expose exactly `[0]`; the React table plays them on their own array, while capture cards must first be placed on their own array and then use a highlighted target array for the submitted capture. The internal Supernova holding stack (`-99`) is display-only and cannot be submitted. Playing a Commander or claiming the Commander stack transfers its badge; a changed owner draws one bonus card and the previous owner discards one random hand card. Scoring sums captured score-pile cards plus the Commander badge (+1); unclaimed board cards do not score, ties and losses pay 0, and wins pay 2× wager. The React player hand uses the authoritative blue card artwork, keyed face-specific deal animations, with the deck, exposed cards, and score placeholder sharing a consistent footprint; the House row separately shows its red-backed draw-pile count and hidden-hand backs without exposing card identities. Captured cards animate as complete stacks, the Commander advantage is shown in the telemetry panel and on the board, and third Supernova plays display an explosion while the holding pile travels to the active player's score. Practice uses separate shuffled decks, hidden House state, automatic House AI responses, replacement draws, and the same capture, Commander, Supernova, and game-over rules. Chromium-based browsers use click-to-select/click-to-place mode as a workaround for Chromium issue 547549661; Firefox retains drag-and-drop.
- **Korva's Vault:** Equal card = loss (not tie). Max 7 correct answers → auto-cashout at 10x.
- **Drift Racer:** Uses integer division (`/` in C#) for Win/Place/Show payout division, matching Flutter's `~/` operator.
- **Blork Flork Scimitars:** Blork > Scimitars > Flork > Blork. Tie refunds wager.
- **Zetrona Wheel:** `DeductInitialWager = false`. BET commands deduct per-segment from credits. SPIN determines outcome but does NOT credit winnings — settlement credits once. `GetEffectiveWager` returns sum of segment bets. Abandoning before spin, including an untouched zero-bet session, is a valid zero-payout settlement; placed bets are forfeited. Weighted segments: 1(50), 2(25), 5(20), 10(10), 20(5), 40a(2), 40b(2). Aggregate table limit: `MAXIMUM_TOTAL_BETS = 500000` — BET command calculates `proposedTotal = currentTotal - existingBet + newBet` and rejects with `FAILURE_TABLE_LIMIT` before any credit mutation if exceeded.

- **Loans & Repayment:** Outlaws can take loans from Lenny via `takeloan` (10% interest per day, 5-day repayment window).

---

## 25. Private Galaxy Hosting & Stripe Billing

### 25.1 Plan Registry (`PlanRegistry.cs`)

A static server-side registry defines all subscription plans. No client input can override plan definitions. Each plan specifies entitlement keys, a Stripe price property key (referencing a ServerProperties value), a display name, and a billing family.

| PlanKey | StripePricePropertyKey | EntitlementKeys | DisplayName | BillingFamily |
|---|---|---|---|---|
| `private_galaxy_basic` | `Stripe_PriceId_PrivateGalaxyBasic` | `[private_galaxy_basic]` | Sectorum Private Galaxy Hosting - Basic | `sectorum_subscription` |
| `swarm_access` | `Stripe_PriceId_SwarmAccess` | `[command_interface]` | Sectorum SWARM Access | `sectorum_subscription` |
| `sectorum_bundle` | `Stripe_PriceId_SectorumBundle` | `[private_galaxy_basic, command_interface]` | Sectorum Bundle | `sectorum_subscription` |
| `custom_corporation_logo` | `Stripe_PriceId_CustomCorporationLogo` | `[custom_corporation_logo]` | Custom Corporation Logo | `custom_corporation_logo` |
| `custom_player_picture` | `Stripe_PriceId_CustomPlayerPicture` | `[custom_player_picture]` | Custom Player Picture | `custom_player_picture` |
| `star_naming_1` | `Stripe_PriceId_StarNaming1` | `[star_naming_credit]` | 1 Star Naming Credit | `star_naming` |
| `star_naming_5` | `Stripe_PriceId_StarNaming5` | `[star_naming_credit]` | 5 Star Naming Credits | `star_naming` |

Plans within the same billing family cannot overlap — a user with an active subscription in `sectorum_subscription` is blocked from starting a second checkout until they cancel via the Stripe Billing Portal.

### 25.2 Stripe Checkout & Metadata

`PaymentService.StartStripeCheckout(userID, planKey, galaxyID, playerID, ...)` validates the plan key through `PlanRegistry`, resolves the Stripe Price ID from ServerProperties, and creates a Checkout Session with trusted server-generated metadata:
- `Metadata["userId"]` and `Metadata["planKey"]` on both the Session and `SubscriptionData` (or PaymentIntent for one-time payments).
- For galaxy cosmetics (`custom_corporation_logo`), Checkout Session mode is `payment` (one-time payment, not subscription), passing `Metadata["galaxyId"]` and `Metadata["playerId"]`.
- For star naming plans, Checkout Session mode is `payment`; metadata also carries the galaxy, player, `star_naming_credit` cosmetic key, and server-derived pack quantity. Purchases are serialized by user, galaxy, and the shared `star_naming` billing family.
- For account cosmetics (`custom_player_picture`), Checkout Session mode is `payment` (one-time payment, not subscription) with account-wide scope (`UserID`).
- The webhook reads `planKey` from Stripe session metadata as the **authoritative plan identity**.
- Backward-compatible fallback: pre-registry subscriptions without metadata default to `private_galaxy_basic`.
- Checkout starts are serialized across application instances with a SQL Server `sp_getapplock` keyed by `UserID + BillingFamily`.
- A short-lived `stripe_checkout_pending` row in `UserEntitlement` (or reservation lock for cosmetics) reserves the billing family until the Checkout Session completes or expires.

### 25.3 Bundle Behavior

The `sectorum_bundle` plan creates **two** `UserEntitlement` rows sharing the same `StripeSubscriptionID`:
- One with `EntitlementKey = "private_galaxy_basic"`
- One with `EntitlementKey = "command_interface"`

This means bundle entitlements are indistinguishable from standalone entitlements at the row level. The Stripe subscription metadata `planKey` is what disambiguates bundle vs. two standalone subscriptions.

### 25.4 Webhook Controller (`BillingWebhookController.cs`)

Listens at `/server/billing/stripewebhook`. Validates webhook signatures. Handles:
- **`checkout.session.completed`:** Resolves `planKey` from session metadata. For recurring plans, creates and syncs entitlements. Galaxy and account cosmetics use their fulfillment methods. Star naming plans validate the paid session and server-known pack key/quantity, create a purchase, and append a credit grant only if no prior refund or lost dispute exists for that Payment Intent.
- **`customer.subscription.created/updated/deleted`:** Syncs entitlements for the specific `StripeSubscriptionID` only.
- **`invoice.paid` / `invoice.payment_failed`:** Resolves subscription from invoice, syncs entitlements.
- **`payment_intent.succeeded`:** Records account cosmetic and star naming payment details (Charge ID, amount, currency, and Stripe event ID). Star naming events can be stored before a purchase exists and are linked during checkout fulfillment.
- **`charge.refunded`:** Records full and partial star naming refunds separately from the original charge amount. A full refund revokes the unused credits and funded stars; a partial refund blocks unused credits and leaves already named stars visible for admin review. Existing galaxy and account cosmetic refund handling remains as described below.
- **`charge.dispute.created`:** Audits open dispute. Does NOT revoke entitlement on creation alone.
- **`charge.dispute.closed`:** Checks final outcome; revokes entitlement (`Status = 'revoked'`) only if dispute is `lost`. Won disputes retain active entitlement.
- **Subscription Overrides on Revocation:** Standalone refunds do not revoke effective access if the user has an active qualifying subscription (`private_galaxy_basic` or `sectorum_bundle`). If no subscription, applied corporation logos are removed in that galaxy, player pictures halt public serving, and profile rows are scheduled for 30-day grace deletion. Admin-`Hidden` images remain strictly hidden regardless of any future repurchase or subscription events.

Events are logged to `BillingEventLog` for idempotent execution. The `ProcessingResult` column tracks success/failure; failed events are allowed to reprocess on retry, and processing failures return a non-2xx response so Stripe retries automatically.

### 25.5 Subscription-Specific Sync

`SyncSubscriptionEntitlements(userID, subscriptionId)` syncs only entitlement rows matching a specific `StripeSubscriptionID`. Lifecycle side effects are evaluated per-entitlement, not globally:
- **Hosting lapse** (`private_galaxy_basic`): Sets `LockedForBilling = 1` on owned galaxies, schedules logo and player picture expiration when no active account-picture cosmetic remains, and bumps picture revision. Hosting restoration clears the unexpired picture grace period and bumps revision.
- **SWARM lapse** (`command_interface`): No galaxy or logo side effects.
- **Bundle lapse**: Both entitlements lapse; hosting side effects apply.
- Manual (`Source = "manual"`) entitlements are never touched by Stripe sync.

Entitlement activity uses one shared rule: `active` and `trialing` are active while `CurrentPeriodEnd` is absent or in the future; `canceled` is active only while `CurrentPeriodEnd` is in the future; `past_due`, `unpaid`, `paused`, `incomplete`, and `incomplete_expired` are inactive. This period check applies to manual grants as well as Stripe-backed entitlements, so a stale provider status cannot extend access beyond the recorded end date.

### 25.6 Billing Lock Enforcement

`Galaxy.lockedForBilling` serializes to clients (no `[JsonIgnore]`). Billing lock is enforced at two gates:
- **`JoinGalaxy()`**: Returns `GALAXY_LOCKED_FOR_BILLING` before password check.
- **`PlayerLaunchedGalaxy()`**: Returns `GALAXY_LOCKED_FOR_BILLING` before player load.
- Privileged admins (`isSuperAdmin`) bypass both checks.

### 25.7 Commands

- **`getstarnamingstatus <galaxyID>`**: Returns the signed-in user's available credit balance and named stars in a galaxy where they have a character.
- **`getvisiblenamedstars <galaxyID>`**: Returns publicly visible approved stars to authenticated members of the requested galaxy.
- **`geteligiblestars <galaxyID>`**: Returns unclaimed decorative stars to authenticated members of the requested galaxy.
- **`nameastar <galaxyID> <decorativeStarID> <displayName>`**: Atomically spends one star naming credit and claims the selected galaxy star; the command requires an idempotent request ID.
- **`startcheckout <planKey> [galaxyID] [playerID]`**: Initiates Stripe Checkout. Validates against `PlanRegistry.IsValidPlanKey()`. Accepts optional galaxy and player IDs for galaxy-scoped purchases.
- **`billingportal`**: Creates Stripe Customer Portal session for subscription management.
- **`getuserbillingstatus`**: Returns legacy single-entitlement billing status (Flutter backward compatibility).
- **`getsubscriptions`**: Returns structured multi-subscription data grouped by `StripeSubscriptionID`, with `planKey`, `entitlementKeys[]`, `status`, `currentPeriodEnd`, and `stripeManaged` flag.
- **`getbillingplans`**: Returns the public billing plan catalog with server-provided prices using camelCase fields (`planKey`, `displayName`, `amount`, `currency`, `interval`, `entitlementKeys`, `available`, `isRecurring`, `isGalaxyScoped`). Supports one-time cosmetic prices alongside recurring plans.
- **`getaccountlogostatus [galaxyID] [playerID]`**: Returns logo moderation status, file status, current revision, and access fields. `isSubscriptionActive` reports a qualifying account subscription; `hasGalaxyCosmeticEntitlement` reports the one-time purchase for the requested galaxy; `hasAccess` is true when either grants access.
- **`deleteaccountlogo [galaxyID] [playerID]`**: Deletes commander-scoped logo with reference-counted physical file protection.
- **`getplayerpicturestatus`**: Returns account-wide custom player picture moderation status, file status, current revision, effective access, and active subscription / standalone cosmetic entitlement state.
- **`cancelpendingpicture`**: Cancels a pending player picture submission before administrator review.
- **`getthemestatus`**: Returns the user's authoritative `selectedTheme`, list of `ownedThemes`, privileged-admin flag, and sanitized Stripe theme catalog with display prices and availability.
- **`selecttheme <themeKey>`**: Selects an interface theme, validates active cosmetic entitlement on the backend for non-admins, updates stored preference, and returns `{ success, selectedTheme }` or `{ success, error, selectedTheme }`. Administrators can select premium themes without creating a cosmetic entitlement.
- **`getswarmaccessstatus`**: Authoritative SWARM access check (`user.isAdmin OR active command_interface entitlement`). Returns `{ authorized, isAdmin }`. The client never duplicates entitlement logic.

#### Billing Bootstrap Exception

Authenticated SWARM users without `command_interface` can call 5 billing commands: `getbillingplans`, `getswarmaccessstatus`, `startcheckout`, `getsubscriptions`, `billingportal`. They can also call `resumesession` so the preserved authenticated session survives a page reload. The global command gate allows these through for authenticated users (`user.userID > 0`) even when `CanUseSwarmInterface` returns false.

### 25.8 Admin Configuration

Admin Billing page (`/Admin/Billing`) configures Stripe Price IDs:
- `Stripe_PriceId_PrivateGalaxyBasic` — Private Galaxy Hosting
- `Stripe_PriceId_SwarmAccess` — S.W.A.R.M. Access
- `Stripe_PriceId_SectorumBundle` — Sectorum Bundle
- `Stripe_PriceId_CustomCorporationLogo` — Standalone $0.99 Custom Corporation Logo microtransaction
- `Stripe_PriceId_CustomPlayerPicture` — Standalone $1.00 Custom Player Picture account microtransaction
- `Stripe_PriceId_StarNaming1` — one-time $1.00 one-credit pack
- `Stripe_PriceId_StarNaming5` — one-time $4.00 five-credit pack
- `Stripe_PriceId_Theme_AmberTerminal` — one-time $1.00 target Amber Terminal theme
- `Stripe_PriceId_Theme_GreenPhosphor` — one-time $1.00 target Green Phosphor theme
- `Stripe_PriceId_Theme_FederationBlue` — one-time $1.00 target Federation Blue theme
- `Stripe_PriceId_Theme_NebulaPurple` — one-time $1.00 target Nebula Purple theme
- `Stripe_PriceId_Theme_CrimsonPirate` — one-time $1.00 target Crimson Pirate theme
- `Stripe_PriceId_Theme_RetroBbs` — one-time $1.00 target Retro BBS theme

Admin Subscriptions page (`/Admin/Subscriptions`) shows all entitlements with filter (ALL/HOSTING/SWARM/BUNDLE), supports editing and gifting any entitlement type.
Admin Named Stars page (`/Admin/NamedStars`) supports name edits, hiding/restoring hidden stars, revocation, and optional credit return when the source purchase remains paid.

### 25.9 React Client Billing Architecture

The React client's Private Galaxy Hosting implementation mirrors the Flutter client's behavior with the following structure:

**API Layer — `billingApi.ts`:**
Player-facing billing sub-API attached to `SectorumApi` as `api.billing`. All billing commands route through Sectorum backend — React never contacts Stripe directly. Exposes: `startCheckout(planKey)`, `openBillingPortal()`, `getUserBillingStatus()`, `getSubscriptions()`, `getPrivateGalaxyStatus()`, `createPrivateGalaxy()`, `updatePrivateGalaxyPassword()`, and `deleteHostedGalaxy()`. The `deleteHostedGalaxy` wrapper is deliberately separate from `AdminApi.deleteGalaxy` — same backend command, different client ownership boundary.

**Models — `billing.ts`:**
- `UserBillingStatus` — includes `hasPrivateGalaxyBasic: boolean` (entitlement-based, not plan-key-based)
- `HostedGalaxyStatus` — galaxy build/active/locked status
- `SubscriptionEntry` — includes `entitlementKeys: string[]` (plural, for bundles) and `stripeManaged: boolean`
- `SubscriptionsResponse` — wraps the subscription list

**Store — `useHostingStore.ts` (Zustand):**
Manages hosting state lifecycle with two polling loops:
- **Checkout poll:** 3s interval × 10 ticks (30s) — checks `getUserBillingStatus` for `hasPrivateGalaxyBasic === true`. On timeout: shows "Refresh Status" instead of dead end.
- **Generation poll:** 2s interval × 150 ticks (5 min) — checks `getPrivateGalaxyStatus` for `active` or `build_failed`. After 90 ticks (3 min), modal becomes closable.

Timers are module-scoped (not Zustand state) with stale-async generation counters. `reset()` cancels both timers and is called on session logout. Completed or failed generation state is cleared when the hosted galaxy is deleted so the create flow can be reused. The store uses `setSessionAccessor()` to receive the session GUID and session-expiry callback without importing `stores.ts` (breaking the circular dependency).

**UI Components:**
- `PrivateHostingPanel` — 5-state machine sidebar (no subscription → confirming payment → active/no galaxy → galaxy exists → billing locked)
- `PrivateGalaxyCreateModal` — form with preset selector + Big Bang generation view
- `PrivateGalaxyDashboardModal` — status display, password change, delete with confirmation

Access is entitlement-based: `billingStatus.hasPrivateGalaxyBasic` works for standalone hosting, bundle, and gifted subscriptions. Display price is now loaded from the server via `getbillingplans` (`hostingPlanPrice` in `useHostingStore`); the plan key `private_galaxy_basic` is what determines the checkout product.

**Protocol Codes:** `NOSTRIPECUSTOMER`, `GALAXY_LOCKED_FOR_BILLING`, `ACTIVE_SUBSCRIPTION_EXISTS`, `CHECKOUT_IN_PROGRESS`.

### 25.10 SWARM Client Billing Architecture

The SWARM client implements full subscription self-service with the following structure:

**API Layer — `billingApi.ts`:**
SWARM billing sub-API attached to `SectorumApi` as `api.billing`. Exposes: `getBillingPlans()`, `getSwarmAccessStatus()`, `startCheckout(planKey)`, `getSubscriptions()`, `openBillingPortal()`.

**Session Store — `useSessionStore.ts`:**
- Adds `'unauthorized'` status — authenticated but no `command_interface` entitlement
- After login/resume, calls `getswarmaccessstatus` to determine status
- `handleUnauthorized()` preserves user/session for billing bootstrap (does NOT clear session storage)
- `promoteToAuthorized()` transitions from `'unauthorized'` to `'authenticated-no-galaxy'` after subscription activation
- Logout/expire resets billing state via dynamic import

**Billing Store — `useBillingStore.ts` (Zustand):**
Manages billing state with plan-aware checkout polling:
- **Hosting checkout (`private_galaxy_basic`):** Polls `getsubscriptions` for active `private_galaxy_basic` entitlement (3s × 10 ticks). Does NOT poll `getswarmaccessstatus`.
- **SWARM/Bundle checkout:** Polls `getswarmaccessstatus` for `authorized: true` (3s × 10 ticks). On success, calls `promoteToAuthorized()` to auto-transition.
- Checkout never falsely reports activation until the entitlement is confirmed.
- Subscription status refreshes on cockpit entry and every five minutes, exposes loading/error state, and ignores stale responses from an older session or overlapping request. The authoritative primary subscription must be an active/trialing/canceled-with-paid-period `command_interface` record; expired and hosting-only records cannot make the toolbar claim S.W.A.R.M. access.
- Timer cleanup on `resetBillingState()`.

**UI Components:**
- `SwarmSubscriptionDialog` — shown when `status === 'unauthorized'`. Offers View Plans, Manage Billing, Back to Login.
- `PlanChooserDialog` — renders all plans from server data with dynamic pricing and bundle savings calculation.
- `SubscriptionManagementDialog` — in-client modal window displaying pilot account details, active plan, entitlements, billing type, expiration/renewal date, days remaining, 7-day expiration alert banner, direct Stripe Customer Portal launch with blocked popup fallback link, and plan selection transition.
- Cockpit Toolbar Status Indicator — recessed Win31 panel on the left of `.swarm-desktop-toolbar` displaying subscription status (`Sub: Active (<N>d)`, `👑 Sub: Admin`, `Sub: Active (Permanent)`, `Sub: Inactive`, or `Sub: Unavailable`), 7-day warning styling (`⚠️ Sub: Renews/Expires in <N>d`), and deduplicated session warning notices. Refresh failures are visible rather than silently rendered as inactive access.
- Cockpit `Billing...` button & console commands (`billing`, `sub`, `subscription`) — opens `SubscriptionManagementDialog` for authorized commanders.

---

## 26. Email System & Delivery

`EmailService.cs` provides transactional email delivery using standard SMTP:
- **Configuration Properties:** `SmtpServer`, `SmtpPort` (default 587), `SmtpUsername`, `SmtpPassword`, `SmtpFromEmail`, `SmtpFromName`, `BaseUrl`.
- **Templates:**
  - **Account Verification:** Sends verification links pointing to `{BaseUrl}/Admin/VerifyEmail?token={token}`.
  - **Password Reset:** Sends recovery links pointing to `{BaseUrl}/Admin/ResetPassword?token={token}`.
  - **Admin Feedback:** Routes in-game player feedback to the configured administrator inbox, adds a reply-to only for verified player email, and includes an HTML-encoded snapshot of account, character, typed location, and active-ship context.
  - **Contact Inquiries:** Routes web contact form submissions.

---

## 27. Authoritative Ownership Model

```
┌────────────────────────────────────────────────────────────────────────────────────────┐
│                                OWNERSHIP ENTITY GRAPH                                  │
│                                                                                        │
│  SectorumUser (Account / Billing Identity)                                             │
│       │                                                                                │
│       └──► Player (Galaxy-Scoped Character: Level, XP, Bank Credits, Turns)            │
│                 │                                                                      │
│                 ├──► Personal Ships (OwningPlayerID == PlayerID, CorporationID == 0)   │
│                 │                                                                      │
│                 ├──► Corporate Ships (OwningPlayerID == PlayerID, CorporationID > 0)   │
│                 │         │                                                            │
│                 │         └──► Shared fleet access across all Corporation members      │
│                 │                                                                      │
│                 ├──► Colonized Planets (OwningPlayerID, OwningCorporationID)           │
│                 │                                                                      │
│                 └──► Deployed Assets (Mines, Fighters, Beacons)                        │
└────────────────────────────────────────────────────────────────────────────────────────┘
```

1. **Effective Ownership vs Responsible Captain:** When a ship belongs to a corporation (`OwningCorporationID > 0`), the corporation holds effective ownership. `OwningPlayerID` identifies the individual pilot currently designated as the responsible captain.
2. **Captured Hulls:** When a ship is disabled in battle, ownership transfers immediately to the conquering pilot. Stale previous owner links and passwords are automatically purged.
3. **Corporate Planet Claims:** Planets colonized by corporate members grant equal landing and defense administration rights to all teammates.
4. **Direct Planet Ownership Transfer:** A landed owner can set either personal-only or corporation-only ownership through `saveplanetclaim`; the client does not require an abandon/reclaim cycle.

### 27.1 Galaxy-Scoped Character Reset

The authenticated `resetplayeringalaxy` command removes one real player's character from the supplied galaxy; it does not change the Sectorum account, billing/entitlement records, or that account's characters in other galaxies. `dbo.ResetPlayerInGalaxy` validates the `(GalaxyID, PlayerID, UserID)` relationship and performs all database cleanup in one SQL Server transaction. It starts, commits, and rolls back a transaction only when it owns that transaction, so a nested call cannot commit its caller's work. Reset is rejected when the character has a corporation membership or is still named as a corporation owner, and the server also rejects characters in battle or with a pending hostile encounter. After a successful reset, the ordinary `JoinGalaxy` path creates the next character and starter ship. A normal retry after that first join returns the same `PlayerID` without repeating starter inventory, map initialization, or player-count setup.

Personal ships and their inventory are deleted, including disabled and eliminated hulls. Personal sector deployments and player-only progress/state are removed; a personal planet remains in its sector but is neutralized with its colony resources, defenses, citadel access, trade agreement, and personal ownership state cleared. Player-owned ports are retained as neutral ports, with player profit cleared. Surviving ships are detached from deleted hulls and planets for towing and colony routes; tracking references to the player or deleted hulls are cleared. Corporate ships, planets, and sector assets are retained even when their old responsible-player reference names the reset character; that stale captain reference is cleared. Existing corporate red-matter devices keep their scheduled timer and can detonate without granting player kill credit to the deleted captain.

Pending personal requests, approvals, recovery escrow, active bounties/listings/payouts, and private player state are deleted or neutralized. Completed market/economic history, trade ledgers, audit rows, and non-personal galaxy history remain; records that need an author reference are detached or anonymized. Account-level data is outside the reset procedure. After commit, the server removes the player's galaxy cache entries, messages, interaction/cooldown state, affected sector caches, and personal timers. Authenticated mutating commands, character reset, and per-player Exturn settlement share `PlayerMutationScope` combining the in-process `(GalaxyID, UserID)` monitor with session application lock `Sectorum:PlayerMutation:{GalaxyID}:{PlayerID}` so stale cached character state cannot be saved after reset. Pure read commands remain lock-free.

The React client exposes this action in Profile with a typed `RESET` confirmation and returns to galaxy selection after success. This is an additive backend command; Flutter remains compatible and has no reset UI. The existing server-authoritative escape-pod pity ship is separate: React now shows the free Pulse Explorer claim at Stardock when the captain is in an escape pod and owns no other operational ships.

---

## 28. Live Real-Time Message Model

The server pushes asynchronous real-time events to active clients via the `Message` model and `getplayermessages` polling endpoint:
- **Message Types:** `Constants.MESSAGE_TYPE_GALAXY` (2), `MESSAGE_TYPE_SECTOR` (3), `MESSAGE_TYPE_PLAYER` (4), `MESSAGE_TYPE_EMAIL` (7), `MESSAGE_TYPE_CHAT` (8).
- `Message.PrepareForSerialization` strong-escapes message fields; React decodes the `hostileattack` `data` payload before splitting its `___TW___` report/telemetry boundary so both the transcript and `ShipActionResult` remain parseable.
- **Core Event Keys:**
  - `newhailmessage`: Real-time ship-to-ship hail or asynchronous AI NPC reply.
  - `newemail`: Subspace mail delivery notification; clients update the unread-mail indicator and show a notice.
  - `hostilewarning`: Authoritative notification that a co-located hostile NPC has locked weapons, initiating a 5-second flee/dock window.
  - `hostileattack`: Asynchronous combat attack initiated by roaming hostile NPCs upon player arrival.
  - `moveship`: Sector movement notification containing the source/destination sectors and a cleaned ship payload; React reloads the affected sector and announces visible arrivals/departures, with stealth arrivals delayed to match the classic client.
  - `planetownershipchanged`: Sector notification containing the planet and new owner data; React announces the capture/release and refreshes the affected sector.
  - `planetexplodes`: Galaxy-wide planet-destruction notification containing the affected sector, planet, and server-authored destruction text; React announces the result and refreshes commanders in that sector.
  - `planetmoved`: Notification that a planet jumped sectors via Citadel Worm Drive.
  - `exturncompleted`: Broadcast indicating that a scheduled Exturn has finished processing.
  - `turntickcompleted`: Broadcast indicating that a 30-minute turn tick has granted new turns.
  - `shipownershipapproval`: Player notification for a new corporate ship ownership request or its approved, rejected, cancelled, or expired result. The `data` field is `ApprovalID|Status`.
- **Synchronous Movement Defense Reports:** Ion-cannon and tractor-beam results are returned in the `moveship` command response rather than as separate queue keys. Clients surface those report lines as dedicated planetary-defense notices while preserving the authoritative movement result.

---

## 29. Client Architecture & Dual-Client Coexistence

```
┌────────────────────────────────────────────────────────────────────────────────────────┐
│                            DUAL-CLIENT COEXISTENCE ARCHITECTURE                        │
│                                                                                        │
│               game.sectorum.net/                       game.sectorum.net/old/          │
│             ┌─────────────────────┐                  ┌─────────────────────────┐       │
│             │     React Client    │                  │ Flutter Classic Client  │       │
│             │  (Production Live)  │                  │   (Legacy Fallback)     │       │
│             └──────────┬──────────┘                  └────────────┬────────────┘       │
│                        │                                          │                    │
│                        └───────────────────┬──────────────────────┘                    │
│                                            ▼                                           │
│                                   game.sectorum.net/api/                               │
│                               ┌─────────────────────────────┐                          │
│                               │   Shared ASP.NET Backend    │                          │
│                               │ (Same Protocol & DB Engine) │                          │
│                               └─────────────────────────────┘                          │
└────────────────────────────────────────────────────────────────────────────────────────┘
```

### 29.1 Flutter Classic Client (`sectorum/`)
- **Technology:** Flutter Web / Desktop.
- **State Management:** Monolithic central state managed in `SectorumGame` (`sectorum_game.dart`).
- **UI Architecture:** Screen routers driving modular widgets (`SectorDisplayWidget`, `PortDisplayWidget`, `PlanetDisplayWidget`, `StarmapDisplayWidget`).
- **Autopilot Protocol Compatibility:** Flutter sends `allowRedSectors` and `requestedDestinationSector` on shortest-path and movement commands, and preserves its existing local route behavior. The current Flutter client retains `autopilotUsingRed` internally but has no visible red-sector toggle in this React-scoped change.

### 29.2 React Modern Client (`react-client/`)
- **Technology:** React 18, TypeScript, Vite, Zustand, TailwindCSS / Vanilla CSS tokens.
- **Deployment URL:** Hosted at `/` via `Rebuild-React-Frontend.ps1`; Flutter remains available at `/old/`.
- **Galaxy Selection Metadata:** The `getgalaxynames` summary exposes `numberOfSectors` for React galaxy cards alongside the limited display properties. Keep this projection aligned with the fields parsed by `react-client/src/models/index.ts`.
- **Windows Desktop Client:** `src-tauri/` packages the shared React app into Tauri v2 and talks directly to the existing HTTPS API. Vite mode selects desktop behavior and the packaged API base URL; builds write to `dist-desktop/`, never IIS `dist/`. Supply Google desktop OAuth values through build-process environment variables. Browser Google sign-in is unchanged; desktop Google sign-in uses a system browser, PKCE, random state/nonce, and a time-limited loopback callback. Rust validates local token claims before the existing API performs signature and account validation; OAuth failures appear inline without displaying tokens. External URLs pass the React URL policy and Tauri opener scope. Keep the stable app identity `net.sectorum.desktop` and WebView origin `https://tauri.localhost` for session resume; desktop package version stays independent from `APP_VERSION`/`App-Source`.
- **Steam Desktop Build (Phase 3):** `desktop:steam:dev`, `desktop:steam:build`, and `desktop:steam:stage` use Vite's `desktop-steam` mode, Cargo's optional `steam` feature, and the pinned Rust `steamworks` 0.13.1 adapter. Set `SECTORUM_STEAM_APP_ID` and `STEAMWORKS_REDIST_DIR` on Windows x64; staging adds Valve's `steam_api64.dll` beside `Sectorum.exe`. Raw staging contains only those two files and excludes `steam_appid.txt`. The adapter pumps callbacks every 10 ms and drops the final Steam client on exit for one-time shutdown. It reports initialization and Steam user diagnostics through one Tauri command; the ID/name are not sent to the backend and do not link accounts. Steam init failure leaves ordinary login/gameplay available. `SteamAPI_RestartAppIfNecessary` is not used. Windows/Steam runtime tests and the separate Overlay compatibility spike remain pending. The browser and standalone desktop builds retain `P(REACT)` and need no Steam runtime.
- **Acquisition Analytics:** The React shell loads the shared GA4 measurement ID used by the public website. The client records registration starts, completed traditional registrations, and the first successful galaxy join through `src/analytics.ts`; events contain no account names, email addresses, session IDs, or gameplay secrets. Public SEO pages use `website/analytics.js` to record Play CTA clicks by source page and CTA location.
- **State Management:** Fine-grained, decoupled Zustand stores (`useSessionStore`, `usePlayerStore`, `useSectorStore`, `useShipStore`, `useNavigationStore`).
- **Planet/Inventory Parity:** Planet Advanced exposes start/stop trade-agreement controls with port-direction-aware export percentages and purchase-proceeds allocations. The Planet Production view uses the server/Flutter fig-factor model and explicitly keeps commodity inventories separate from fighter assembly. Planet stored inventory uses the shared ship-transfer grouping and sorting helpers. React's percentage allocations use the optional `PCT:` marker; legacy Flutter comma-separated relative weights remain valid.
- **React Starmap Parity:** The React starmap keeps the existing `getshortestpath`/`moveship` workflow and adds presentation-level navigation affordances: an upper-left glass control rail, visible sector-number route field, opaque inspector travel action, explicit solid zoom controls stacked directly above a solid LEGEND button away from the inspector, coordinate-aligned sector cards, reused map/port/planet assets, deterministic fan-out for overlapping cards, high-contrast source-card warp labels, and brighter route/warp rendering. Selecting a sector updates the inspector; clicking the map background dismisses it. Standard-port readouts use the serialized `VisitedSectorData.portClassification` value as the player-facing class/buy-sell code (for example `BSB`, `SBB`, `SSS`, and `BBS`), while retaining `portType` as the legacy facility/type value in the parsed model. No server protocol, database schema, or Flutter client change is required.
- **React Starmap Legend:** The legend follows the refreshed renderer and documents square visited/frontier cards, current and selected outlines, port classification codes, planet sprites, source-card warp labels, normal/wormhole/route links, map-note colors, and objective/danger badges. Retired circular-node and territory-overlay explanations are not shown.
- **React Starmap Note Removal:** The sector inspector provides an explicit `REMOVE NOTE` action that calls the existing `deletemapnote` protocol and clears the note text plus Safe/Warning/Danger flags from the map state.
- **React Starmap Context Menu Placement:** Sector right-click menus are measured against the starmap container and flip or clamp independently on the horizontal and vertical axes to remain visible at map edges.
- **React Starmap Danger Routing:** The React starmap keeps the `getshortestpath`/`moveship` workflow and adds route-level Danger-note avoidance alongside the refreshed glass control rail, visible sector-number route field, inspector travel action, explicit zoom controls, coordinate-aligned sector cards, reused map/port/planet assets, deterministic fan-out for overlapping cards, source-card warp labels, and brighter route/warp rendering. Standard-port readouts use the serialized `VisitedSectorData.portClassification` value as the player-facing class/buy-sell code (for example `BSB`, `SBB`, `SSS`, and `BBS`), while retaining `portType` as the legacy facility/type value in the parsed model. React carries the original selected destination through replotting, departure confirmations, entry prompts, stale-route halts, and explicit continuation. No database schema change is required; Flutter receives only the shared movement argument plumbing and keeps its current local routing/UI behavior.
- **React Dependency Security:** `react-client/package-lock.json` is authoritative for deployment installs. `Rebuild-React-Frontend.ps1` uses `npm ci`; Tauri CLI and opener bindings are exact-pinned for the desktop build. TypeScript ESLint is pinned at 8.71.0; its parser uses `tinyglobby`, removing the vulnerable `braces` dependency path through `fast-glob`. npm install scripts remain limited to the reviewed `esbuild@0.25.12` postinstall through `package.json`.
- **Scope & Documentation:** Detailed component hierarchy and migration tracking are documented in `General/DEV_DOC_REACT_CLIENT.md`.

### 29.3 S.W.A.R.M. Client & Automation Module (`swarm-client/`)
- **Technology:** React 19, TypeScript, Vite, Zustand, styled with retro Windows 3.1 CSS themes.
- **Deployment URL:** Hosted at `/swarm/` via `Rebuild-Swarm-Frontend.ps1`.
- **Command Parser & Automation:** Text-driven terminal interface using `CommandParser` (`src/parser/CommandParser.ts`). Phase 4 introduced linear macros via `MacroExecutor` (`src/automation/MacroExecutor.ts`). Phase 5 introduced a sandboxed domain-specific scripting language (`.swarm`) with AST interpreter (`src/scripting/ScriptRuntime.ts`), pre-flight AST validation (`src/scripting/ScriptValidator.ts`), and telemetry query built-ins (`src/scripting/Builtins.ts`). Phase 6 introduced reactive event-driven operations (`src/events/`) with `on <event>` handlers, `notify` statements, Event Monitor, Notification Center, 24-event policy matrix, deduplication/coalescing queue (`EventQueue.ts`), memory-only handler arming (`useEventStore.ts`), dispatcher anti-loop protections (`EventDispatcher.ts`), shared automation locking, and session-safe cancellation. Phase 7 adds the Workbench/Developer Studio (`src/views/Workbench/`) with source-aware debugging, modules, snapshots, diagnostics, simulation fixtures, and event simulation; live Workbench runs use the same automation coordinator and cancellation path as other automation. Phase 8 adds the package subsystem (`src/packages/`) with manifest and size validation, SHA-256 integrity verification, capability analysis, dependency traversal, quarantine results, conflict-safe installation, persisted package ownership/origins, retained package templates, and built-in package adoption.
- **Execution Source Model:** Internal commands specify `ExecutionSource` (`MANUAL`, `MACRO`, `SCRIPT`, or `EVENT`). State-diff events created during an event handler retain `EVENT` provenance so mutation handlers cannot recursively retrigger themselves. Dispatched commands pass through standard backend API endpoints; PvP combat commands (`attack`, `raid`) are strictly restricted to `MANUAL` execution. The Workbench registers a runtime canceller with the shared automation store, so console stop, galaxy leave, logout, session expiry, and Workbench close/unmount cancel live runs; simulation runs use fixture-scoped builtin overrides and never dispatch gameplay mutations.
- **Floating Cockpit Layout & Cross-Browser Sharing:** The six SWARM cockpit panes can be dragged by their title bars, resized from their lower-right corners, focused to the front, minimized/restored with the title-bar down-arrow, and managed via the Layout Manager (`LayoutManager.tsx`) or `layout` console command. Custom configurations can be exported/imported via 1-click shareable URLs (`#layout=...`), JSON files, raw text, named profile slots, and presets (Standard Grid 3x2, Wide Console, Compact 2-Column). Cockpit pane positions, dimensions, and stacking order persist in browser `localStorage` per commander; dialog positions are local to each open instance and do not affect server or database state.
- **Galaxy Selection Recovery:** The SWARM galaxy-selection view retries failed `getgalaxynames` requests through an explicit Refresh action. Protocol failure responses are rejected before JSON parsing so a backend failure is not presented as an empty assigned-galaxy list.
- **User Manual & Scope Documentation:** Interactive in-cockpit User Manual modal (`HelpManual.tsx`) and living reference guides in `General/SWARM_USER_MANUAL.md` and `General/DEV_DOC_SWARM.md`.

---

## 30. Deployment Architecture & Infrastructure

### 30.1 Production Site Structure (IIS)

- `https://game.sectorum.net/` $\rightarrow$ Root website hosting the React production build.
- `https://game.sectorum.net/old/` $\rightarrow$ Static subdirectory hosting the Flutter classic client.
- `https://game.sectorum.net/swarm/` $\rightarrow$ Static subdirectory hosting the S.W.A.R.M. automation client.
- `https://game.sectorum.net/api/` $\rightarrow$ ASP.NET Web API backend application (`/server/command`, `/Admin/`, `/server/billing/stripewebhook`).
- The ASP.NET application explicitly uses UTF-8 for source files, requests, and responses in both source and published `Web.config` files.
- IIS URL Rewrite permanently redirects only HTTP requests to the public HTTPS hosts, which emit a one-year HSTS policy (`Strict-Transport-Security: max-age=31536000`).

### 30.2 Deployment Scripts

- `Rebuild-Backend.ps1`: Rebuilds the ASP.NET backend and updates IIS binaries/configuration. The deployment step sets the API `Web.config` compilation mode to `debug=false`, which enables the configured ASP.NET request execution timeout.
- `Rebuild-Flutter-Frontend.ps1`: Builds Flutter with base href `/old/` and deploys the classic web bundle there.
- Flutter's root `Web.config` and the IIS installer register JSON, JavaScript, WebAssembly, TTF, OTF, and WOFF2 static-content MIME types. The deployed `assets/assets/fonts/` hierarchy must be copied recursively with the rest of `build/web`.
- `Rebuild-React-Frontend.ps1`: Installs the locked React dependencies with `npm ci`, builds React for `/`, and replaces root client files while preserving `/api/` and `/old/`.
- `Rebuild-Swarm-Frontend.ps1`: Builds SWARM for `/swarm/` and replaces SWARM client files while preserving other endpoints. It injects the production `GoogleClientId` and verifies that the exact client ID is embedded in the generated JavaScript bundle before deployment.
- `react-client` desktop commands: `npm run desktop:dev` and `npm run desktop:build` run the Steam-free Tauri workflow. Steam development/package/staging commands are documented in `General/DEV_DOC_REACT_CLIENT.md`; they require a local Valve x64 redistributable and an environment-supplied App ID. Direct standalone desktop development targets `https://localhost:44379`; root `RunDesktopDev.cmd` points its proxy at `https://game.sectorum.net`. Vite ignores `src-tauri/target/`; packaged assets use `dist-desktop/`, while IIS continues to use only `dist/`.
- `Update-Sectorum.ps1`: Master update orchestrator pulling git commits and rebuilding backend/frontend.
- `Check-Build.ps1`: Local build-only check for the ASP.NET solution and test-project compilation, Flutter web and Windows, React web, and SWARM web. It builds from the script's checkout without pulling source or deploying. Use `-SkipFlutter` to omit all Flutter builds (web and Windows desktop), `-SkipDesktop` to omit only the Flutter Windows desktop build, `-SkipReact` to omit the React web build, and `-SkipSwarm` to omit the SWARM web build. When NuGet CLI is found in Visual Studio or must be downloaded, the script saves `nuget.exe` in the ignored `SectorumApp/Sectorum` directory used by `Rebuild-Backend.ps1`. The test project is compiled but test suites are not run; React/Tauri desktop packaging is not part of this check.

For the initial client cutover, run `Rebuild-Flutter-Frontend.ps1` first and verify `/old/`, then run `Rebuild-React-Frontend.ps1`. The React deploy refuses to replace root client files unless `/old/index.html` is present.
The React deployment validates every hashed `/assets/` reference in both the build output and deployed root. It retains prior hashed assets for cached pages and publishes the new `index.html` last to avoid partial-deployment 404s. A small retirement worker plus React startup cleanup unregisters only the obsolete root-scoped Flutter service worker and deletes Flutter-named caches; the `/old/` Flutter worker retains its separate scope.

---

## 31. Security Architecture & Validation

1. **Parameter Sanitization:** `InputValidator.cs` validates command strings, limits argument lengths, and sanitizes dangerous characters before dispatching to service ops.
2. **Session Verification:** `GetUserForGUID` validates the `X-Sectorum-Session` value on every authenticated command. Command GETs and URL-token authentication are rejected; replay resistance for economic actions is provided by the durable economic-request ledger where implemented.
3. **S.W.A.R.M. Entitlement & Automation Policy:** If `App-Source` specifies the legacy automation client via `P(SWARM)`, ordinary commands require `user.isAdmin` or an active `command_interface` entitlement. Authenticated users without that entitlement may use only the billing bootstrap commands (`getbillingplans`, `getswarmaccessstatus`, `startcheckout`, `getsubscriptions`, `billingportal`) plus `resumesession` for session restoration. SWARM account creation and unknown Google identities are rejected before persistence. Unauthorized requests receive `ADVANCED_INTERFACE_UNAUTHORIZED`. In Phases 4 through 8 and post-phase automation, the SWARM client runtimes enforce strict bounds for official macros (`ExecutionSource = 'MACRO'`), scripts (`ExecutionSource = 'SCRIPT'`), event handlers (`ExecutionSource = 'EVENT'`), and economic trade jobs (`ExecutionSource = 'JOB'`): 50 macro commands, 500 script statements (100 in events), 100 loop iterations (20 in events), 50 mutations (5 in events, 100 per session budget), 10 nesting levels, a five-minute script deadline (30s in events), minimum 1000ms mutation pacing, and a five-minute/50-mutation job budget. Trade jobs are manually started so they cannot race a macro/script coordinator; route discovery remains read-only for those sources. Execution is session-bound and memory-only for armed handlers; manual gameplay mutations are locked while an automation or job runs; stop, disarm, galaxy exit, logout, and session expiry cancel execution and clear queued work; and all automation types strictly cannot execute PvP commands (`attack`, `raid`), with transitive blocking of mutations from notification-only handlers. All resulting gameplay mutations still pass through server-authoritative APIs; the server does not receive a separate automation source or execution program. The deployed `/swarm/` static bundle adds CSP, clickjacking, MIME-sniffing, referrer, permissions, and Google-popup opener protections.
4. **Stripe Webhook Signature Verification:** `BillingWebhookController` verifies Stripe webhook signatures (`Stripe-Signature` header) against `StripeWebhookSecret` before processing.
5. **SQL Injection Defense:** All database queries utilize parameterized `SqlParameter` collections or typed stored procedures via `DatabaseHelper`.
6. **Economic Input Authority:** Quantity inputs must be positive and bounded. Legacy alien trade-good prices are fixed server-side, and ship-to-ship transfers hold both ship and inventory rows in a serializable transaction before persisting debits and credits.
7. **Corporate Ship Administration:** `setshippassword` and non-empty `boardship.newPassword` values require the current CEO of the owning corporation. Non-CEO effective ownership changes cannot mutate a corporate ship without a durable approval decision that revalidates the ship, owning corporation, requester, requested mode, expiry, and current CEO inside a locked transaction.

---

## 32. Logging, Diagnostics & Telemetry

- **Operational Error Logging:** `ErrorLog` table records server-side exceptions, captured via `LogError()` in `ServerController`.
- **Exturn Diagnostics:** `ExturnLogger.cs` outputs comprehensive execution timings and phase logs to `C:\SectorumData\ExturnLogs\` with automatic 5-day log rotation.
- **Economic Ledger Tracking:** `PortTradeLedger` and `PortAgreementRun` record full audit trails for commercial trades and planetary trade agreements.

---

## 33. Current Known Limitations & Server Edge Cases

1. **Silent NPC Exturn / Turn-Tick Relocations:** When NPCs, Aliens, Pirates, and unique story characters (Karen, Scraps, Tom, Blorp) are moved during scheduled Exturns or 30-minute turn ticks, the server updates their database coordinates and cache entries directly. It does **not** push real-time live sector movement messages (`newplayermessage`) to players currently logged into those destination sectors.
2. **AI NPC Hail In-Memory State:** Conversation transcripts in `AiNpcChatService` are bounded in-memory dictionaries. An IIS application pool recycle clears recent AI hail history (gameplay state remains completely unaffected).
3. **(Resolved 1.10.13) Ship Inventory Cache Duplication:** `ShipOps.LoadInventoryForShip()` appended DB rows to `ship.inventory` without clearing the list first. When called on a cached Ship object (e.g. during `getsector` in `ServerController.DoSectorCommand`), the inventory list grew by a full copy on every request. Fixed by adding `ship.inventory.Clear()` before the load loop. The React client also adds client-side deduplication by `inventoryID` as a safety net.

---

## 34. Current Client Migration Status (React vs Flutter)

A concise summary of feature parity between the classic Flutter client and the production React client:

The React protocol layer normalizes the server's numeric and textual success/failure variants before feature stores interpret results. Actions returning deployed/recovered counts require a positive integer, while JSON-returning commands reject either `0` or `FAILURE` before parsing.

### React Implemented Features (Operational at `/`):
- Password & Google OAuth login, persistent session resumption, and logout.
- Galaxy listing, password-protected galaxy join, player registration, and origin story selection.
- Public recent-activity feed with React/Flutter-compatible galaxy arrival logging and active-presence cleanup on leave/logout.
- Responsive cockpit layout, vessel telemetry gauges, and live cargo hold displays.
- Sublight navigation, manual warp, Worm Drive jumping, Celestial Compass jumps from Ship Ops, Autopilot (standard and express mode), NavHaz display, and sector-cockpit warp conduits with large destination-number labels.
- Sector scanning: Gravity Scanner (density & anomaly calculations), complete Spectrographic Scanner results (hazard, port, planet, debris, and ship telemetry), and Subspace Probes.
- Sector entity cards expose visible ship state indicators for `DISABLED` (wrench), `TOWING`/`TOWED` (tow-truck), and `PILOTED` (person/silhouette), with accessible text labels and matching status metadata in scan results.
- Port operations: Standard commodity trading with visible idle Buy/Sell controls, dynamic quotes, remote Flutter-parity port reports for previously visited sectors, aggregate port-upgrade status, Stardock ship upgrades, Circuit Emporium hardware buy/sell at the server's 50% resale price with Flutter-equivalent inventory limits, port purchasing, construction, and upgrades (capacity, security, defense).
- Port combat & bounties: Rob credits, steal holds (alignment-gated), and full Police Panel bounty system (post, claim, withdraw).
- Planet operations: Claim/colonize, full colonist assignment (Fuel, Organics, Equipment), fig-factor fighter production with non-consuming commodity behavior, ship↔planet commodity/colonist transfers, grouped/sorted stored-inventory transfers, Citadel (upgrade, rush, password), defenses (Combat Computer, Ion Cannon modes), Trade Agreements, Worm Drive planetary relocation, and Red Matter deployment.
- Fleet management: Ship-to-ship inventory transfers between co-located vessels in either direction, Mass Transfer ("ALL CONTENTS"), towing, boarding, and access code management.
- Sector mine deployment enforces the galaxy's `maxMinesPerSector` property by summing sentry/tracking mine quantities, with Ring 1 restricted to 10% of the configured cap. Oversized requests are rejected atomically rather than silently truncated.
- Fighter toll demands equal the total applicable toll-fighter quantity multiplied by the galaxy's `tollFighterTollAmount` property. The React deployment preview applies this same formula to the projected post-deployment stack.
- Ship combat & raids: Manual attack (with fighter deployment selection), ship raids, hostile NPC ambush flow (server-initiated warnings and attacks), and a rich, dynamically parsed battle report modal (incorporating extracted attack strengths, power bars, and admin-only raw telemetry). The React report keeps its outcome banner separate from the scrollable transcript, opens the tactical readout for immediate review, dismisses on Continue by default (or invokes a supplied continuation handler), and uses explicit disabled-hull transcript text to label successful captures `CAPTURED · DISABLED` even when pilot telemetry reports `KILLED`; Close remains the explicit dismissal action. Automatic NPC reports are mounted at the persistent cockpit level and remain visible across view changes until dismissed; malformed telemetry also remains available in a fallback report. Manual targets stay associated with their report through dismissal so eligible disabled ships can proceed to boarding. It also features deep alien encounter parity, rendering correct alien proper names, dual-pane ship/portrait imagery, and full Alien Commerce capabilities (purchasing species trade goods via `buyshipinventoryitem` and `alientradegoodpurchased`, and selling sought commodities via `sellshipinventoryitem`). Flutter command and result protocols remain unchanged.
- Communications: Real-time ship-to-ship hails, asynchronous Gemini AI NPC dialogues, subspace mail, Subspace Radio (Global and Direct), News Feed (galaxy logbook), and Tavern Wall.
- Ship attack quantity entry: The React ship-attack dialog keeps a slider, exact fighter-count field, and calculator keypad synchronized while clamping input between 1 fighter and the legal maximum (the MIN button sets 1 fighter); ATTACK requires at least one fighter and RAID does not use that quantity.
- Quests: First Flight tutorial campaign tracking and reward claiming.
- Starmap: Interactive PixiJS sector map with fog-of-war visualization, coordinate-aligned square sector cards, deterministic overlap fan-out, visited port/planet/warp metadata, pathfinding, map notes, a visible sector-number route field, explicit zoom controls, and an inspector travel action. Standard-port inspector readouts show the server-provided class/buy-sell action code; the legacy port type remains available in the parsed model, and Flutter compatibility is preserved.
- Stardock Shipyard: Purchasing brand new ship hulls, upgrading equipment, trading in old hulls, and performing repairs. Purchases without a supplied name receive a random name from the shared legacy ship-name list. A purchase without trade-in keeps the former hull commanded and stores the new ship as an unmanned Stardock ship; only the explicit trade-in branch switches to the new hull and deletes the old one. React mirrors the legacy preflight for available credits and Imperial Sovereign commission status, reporting the exact balance/price shortfall or qualification requirement before submission while the server remains authoritative. Imperial Police HQ also provides the React commission application, bounties, and the PvE Contract Board when the galaxy's PvE threat level is enabled. Crew hiring is offered at **The Rebel Android** tavern via the Stardock daily merc roster (`Port.mercs` / `buyinventoryitem`); both Flutter and React now expose the roster, role details, portraits, confirmation, and authoritative one-hire-per-day refresh behavior.
- Sector assets: Deploy/recover fighters (defensive, toll, offensive), sentry mines, tracking mines, marker beacons, and Bloom/Photon missile deployment.
- Banking: Full deposit/withdraw operations via Beetleguse Savings Bank.
- Loans: Lenny's casino loan system (take and repay).
- Casino games: Korva's Vault, Zygon's Gambit, Drift Racer, Blork Flork Scimitars, Zetrona Wheel, and Procyon — wagered games are server-authoritative with hidden state; Procyon is temporarily practice-only and its practice match is local-only.
- Corporations: Formation, directory, roster, CEO management, invitations, logo rendering, and sector-grouped corporate planet, mine, and fighter registries.
- Personal command: Commander status and alien relationships alongside personally owned planets and deployed mine/fighter registries.
- Leaderboard: Galactic leaderboard with NPC filtering.
- Admin debug menu: Full debug command grid with double-gated security, assume player, and exturn log viewer.
- Account recovery: Forgot/reset password via email token, and security-question recovery.
- "Next Unexplored" navigation mode.
- PvE Contract Board: Browse, accept, progress, claim/cancel.
- Caprica / Adventure interactions, including one-shot NavHaz investigation flow with immediate turn/XP reconciliation and server-side repeat protection.
- Private Galaxy Hosting creation, Stripe Checkout subscription flow, checkout confirmation polling, galaxy creation with Big Bang generation, dashboard (status, password change, delete), and Billing Portal access. Entitlement-based access supports standalone, bundle, and gifted subscriptions.
### React Deferred Features (Currently Exclusive to Flutter):
- Corporate logo file upload and cropping interface.

*(For detailed component architecture and store interfaces, consult `General/DEV_DOC_REACT_CLIENT.md`.)*

---

## 35. Formulas Reference Guide

### 35.1 Movement & Fuel Formulas
$$\text{Warp Turns} = \text{TurnsPerWarp} - (\text{ChiefEngineer} ? 1 : 0) - (\text{NebularPrism} ? 1 : 0)$$
$$\text{Towing Warp Turns} = \text{TowingShip.TurnsPerWarp} + \text{TowedShip.TurnsPerWarp} - \text{Discounts}$$

### 35.2 Combat Odds & Rewards
$$\text{Ship Combat Odds} = \text{ShipClass.OffensiveOdds} + (\text{TacticalOfficer} ? 0.5 : 0.0)$$
$$\text{XP Gained} = \lfloor \text{VictimXP} \times (\text{experienceKillFactor} / 100) \rfloor \quad (\text{Default } 16\%)$$
$$\text{Alignment Shift} = \lfloor \text{VictimAlignment} \times (\text{alignmentKillFactor} / 100) \rfloor \quad (\text{Default } 33\%)$$

### 35.3 Port Commodity Pricing Formula
$$p_0 = \text{roundHalfUp}\left( \text{BasePrice} \times \left(1 + \frac{\text{DailyVariancePct}}{100}\right) \right)$$
$$\text{SellToPlayerUnitPrice} = \text{roundHalfUp}\left( p_0 \times (1.20 - 0.50 \times u) \right)$$
$$\text{BuyFromPlayerUnitPrice} = \text{roundHalfUp}\left( p_0 \times (1.30 - 0.50 \times u) \right)$$
*(Where $u$ is the midpoint inventory ratio: $\text{OnPort} / \text{MaxHolds}$. Total trade price equals $\text{UnitPrice} \times \text{Quantity}$.)*

---

## 36. Data Model & Persistence Relationships

### Primary Relational Entities (`dbcreate.txt`):

```
  ┌─────────────────┐       ┌─────────────────┐       ┌─────────────────┐
  │  SectorumUser   │◄─────►│     Player      │◄─────►│      Ship       │
  │ (Account/Auth)  │ 1   N │ (Galaxy State)  │ 1   N │ (Fleet Vessels) │
  └─────────────────┘       └────────┬────────┘       └────────┬────────┘
                                     │                         │
                                     ▼                         ▼
                            ┌─────────────────┐       ┌─────────────────┐
                            │     Planet      │       │    Inventory    │
                            │ (Colonization)  │       │ (Items & Cargo) │
                            └─────────────────┘       └─────────────────┘
                                     ▲                         ▲
                                     │                         │
  ┌─────────────────┐       ┌────────┴────────┐       ┌────────┴────────┐
  │     Galaxy      │◄─────►│     Sector      │◄─────►│      Port       │
  │ (Game Instance) │ 1   N │ (Grid Network)  │ 1   1 │ (Starport/Trade)│
  └─────────────────┘       └─────────────────┘       └─────────────────┘
```

- **`SectorumUser`**: Account identity, hashed passwords, `SessionGUID`, Google identity links.
- **`Player`**: Galaxy character, level, alignment, experience, bank credits, remaining turns.
- **`Ship`**: Fleet vessels, current sector/port/planet location, holds, shields, fighters, credits, towing pointers.
- **`Sector`**: Spatial coordinate network, navigational hazards, territory markers, safe zone flags.
- **`Port`**: Commodity inventories, robbable credits, owner profit credits, upgrade levels.
- **`Planet`**: Colonist assignments, production caps, citadels, ion cannons, planetary shields.
- **`SectorItem`**: Deployed fighters, sentry/tracking mines, marker beacons, PvE boss objectives.
- **`Inventory`**: Installed ship equipment, crew officers, artifacts, cargo items.
- **`Corporation`**: Corporate hierarchy, member rosters, custom logo profile links.
- **`ShipOwnershipApproval`**: Galaxy-scoped corporate ship ownership requests, requested ownership mode, 72-hour expiry, decision actor/status, and the ship/corporation/requester binding used for stale-request protection.
- **`UserEntitlement` & `BillingEventLog`**: Stripe customer subscriptions, plan keys, and webhook logs.
- **`PlayerAlienDebt`**: Per-species hostility debt tracking. Authoritative source for alien enemy status; `Player.EnemyAliens` is a derived cache. See §13.7.

---

## 37. Developer Guide: Adding Content

### 37.1 Adding a New Galaxy Property
1. Add property key and default value to `General/galaxydefaults.txt` under the appropriate section.
2. Register property metadata in `Galaxy.SetDefaultProperties()`.
3. Reference via `galaxy.GetIntProperty()`, `GetDoubleProperty()`, or `GetStringProperty()`.
4. Document the property in `DEV_DOCUMENT.MD` and `CHANGELOG.md`.

### 37.2 Adding a New Ship Class
1. Add definition to the ship data source in `General/shipdata_reworked.txt` and `CreateShipClassesForGalaxy`.
2. Add artwork assets to `sectorum/assets/images/ships/` and React public asset folders.
3. Configure `MaxHolds`, `MaxFighters`, `MaxShields`, `TurnsPerWarp`, `OffensiveOdds`, and capability flags.

### 37.3 Adding a New Quest
1. Register quest definition in `QuestManager.predefinedQuests`.
2. Implement evaluation and progress hooks in `QuestManager.EvaluateQuests()` and action handlers.
3. Configure structured reward string (`amount___TW___rewardType`).

---

## 38. Database Migrations & Maintenance

- **Authoritative Baseline:** `General/dbcreate.txt` contains the complete schema and stored procedure definitions for fresh database creation.
- **Incremental Migrations:** Apply engine-specific migration scripts in `Update SQL/` via SQL Server Management Studio (SSMS).
- **Galaxy Character Reset Deployment:** Apply `Update SQL/migration_reset_player_in_galaxy.sql` in SSMS for existing installations. The migration idempotently adds `Planet.ImportAllocationIsPercentage` and `Planet.MedicalBonusSuspended` before SQL Server compiles `dbo.JoinGalaxy` and `dbo.ResetPlayerInGalaxy`; `JoinGalaxy` names its `Player` insert columns explicitly and initializes the nullable connection timestamps. Fresh installations receive the Planet columns from the authoritative definition above. PostgreSQL and SQLite migrations are not applicable to the runtime.
- **Exturn Blocking Resolution Deployment:** Apply `Update SQL/migration_exturn_applock_and_towing_fix.sql` in SSMS for existing installations. It installs the Exturn lock and phase-ledger procedures, towing index/query changes, and the current `ResetPlayerInGalaxy` definition; the reset procedure's schema dependencies must already be present from the normal schema migrations.
- **Tow Repair Utility:** `Update SQL/diagnose_and_repair_towing.sql` provides a read-first diagnostic for orphaned `Ship.TowingShipID` / `Ship.BeingTowedByShipID` pointers and a transaction-protected repair of every stale, mismatched, or one-sided tow relationship in the selected galaxy. Recycle the IIS app pool after a direct SQL repair so cached ship objects cannot restore the stale pointer.
- **Deadlock Handling:** Ensure multi-table transactional writes follow consistent lock ordering and leverage `DatabaseHelper.ExecuteTransaction()` for automatic deadlock retries.
- **v1.11.0 — `PlayerAlienDebt`:** New table for alien hostility debt. Migration seeds existing `Player.EnemyAliens` entries with starting debt of 3, cleans up `TradeAllies`/`EnemyAliens` overlap, and rebuilds the `EnemyAliens` cache from the debt table. See §13.7 for details.
- **2.0.7 — `ShipOwnershipApproval`:** Apply `Update SQL/migration_ship_ownership_approval.sql` in SSMS for the runtime SQL Server schema. The portability DDL is in `migration_ship_ownership_approval_postgresql.sql` and `migration_ship_ownership_approval_sqlite.sql`. Fresh installations use the matching table and indexes in `General/dbcreate.txt`; reset/delete cleanup is included there and the deployed `GalaxyOps` fallback removes queue rows on existing procedure versions.
- **2.0.10 — Personal News retention:** Apply `Update SQL/migration_personal_news_retention.sql` in SSMS so existing installations purge `ShowAtLogin` GalaxyLog rows after 30 days. Fresh installations use the matching `PurgeOldGalaxyLogs` definition in `General/dbcreate.txt`. This is a SQL Server stored-procedure update only; PostgreSQL and SQLite are not runtime database engines for this application and require no migration.
- **2.2.0 — Custom Corporation Logo:** Apply `Update SQL/migration_custom_corporation_logo.sql` in SSMS. It adds the galaxy entitlement and player-scoped logo schema, clones legacy applied logos into galaxy-scoped records, installs the logo file-copy queue, and updates `SaveCorporation` and `ResetPlayerInGalaxy`. The application runtime uses SQL Server through `System.Data.SqlClient`; PostgreSQL and SQLite are not supported runtime engines and require no migration.
- **Core entity ID indexes:** For existing SQL Server databases, run the idempotent `Sectorum ID index migration` block at the end of `General/dbcreate.txt`. It creates and verifies unique indexes on `ShipID`, `PlayerID`, `PortID`, `PlanetID`, `SectorID`, and `CorporationID`. PostgreSQL and SQLite are not supported runtime engines and require no migration.

---

## 39. Testing & Quality Assurance

- **Unit & Integration Test Suites:**
  - Backend integration tests located in `SectorumApp/Sectorum.Tests/` (Port economy formulas, catch-up scaling, and ledger transactions). The explicit `PlayerMutationAppLockIntegrationTests` fixture uses `SECTORUM_SQLSERVER_TEST_CONNECTION` and the Exturn applock migration to verify same-player exclusion and unrelated-player concurrency across SQL sessions.
  - React client test suites executed via Vitest (`npm test` in `react-client/`).
- `Check-Build.ps1` compiles the server test project with the other build targets but does not execute any unit or integration tests.
- **Critical Regression Checkpoints:**
  - Verified gravity scan anomaly detection on hidden caches and cloaked vessels.
  - Verified First Flight tutorial stage transitions and repair hooks.
  - Verified Procyon wager settlement integrity and one-shot claim locking.
  - Verified Stripe webhook idempotency and galaxy billing lock states.
  - Verified corporate approval policy helpers, effective-ownership gating, approval-required protocol parsing, password-preservation behavior, and the landed `LEAVE PLANET` action label.

---

## Appendix A: Galaxy Property Quick Reference

| Property Key | Default | Category | Purpose |
|---|---|---|---|
| `turnsPerDay` | `2000` | Turn | Daily player turn grant allocation. |
| `turnRegenIntervalMinutes` | `30` | Turn | Frequency of turn regeneration ticks. |
| `maxTurnBank` | `4500` | Turn | Maximum accumulable turn capacity. |
| `pvpEnabled` | `1` | Primary | Toggles PvP combat vs PvE harm protection. |
| `pveThreatLevel` | `1` | Primary | PvE difficulty scaling (0 = Off, 1 = Standard, 2 = Extreme). |
| `exturnsPerDay` | `1` | Primary | Daily Exturn execution frequency (1, 2, or 4). |
| `portRobFactor` | `50` | Economy | Safe port robbery calculation denominator. |
| `portDailyVarianceRangePct` | `5` | Economy | Daily commodity price variance percentage ($\pm 5\%$). |
| `ownedPortTradeCommissionPct`| `5` | Economy | Commission percentage awarded to port owners. |
| `imperialTowingGracePeriodMinutes`| `60` | Navigation | Idle threshold before unmanned ships in Imperial Space are towed. |
| `fedspaceShipLimit` | `10` | Navigation | Maximum ships permitted in open space per Fedspace sector (1–10). |

---

## Appendix B: Key Source Code Map

| Functional Domain | Backend Implementation | Client Implementation |
|---|---|---|
| **Command Routing** | `Controllers/ServerController.cs` | `lib/galaxy_manager.dart` / `src/api/` |
| **Galaxy & Exturns** | `Services/GalaxyOps.cs` | `lib/models/galaxy.dart` / `src/state/` |
| **Ship Operations** | `Services/ShipOps.cs`, `ShipMovementService.cs` | `lib/widgets/mfd/` / `src/components/cockpit/` |
| **Corporate Ship Approval** | `Services/ShipOwnershipApprovalService.cs`, `Services/ShipOps.cs` | `src/components/game/corporation/ShipOwnershipApprovals.tsx`, `src/state/useCorporationStore.ts` |
| **Combat & Raids** | `Services/ShipCombatService.cs` | `lib/managers/combat_manager.dart` |
| **Ports & Trading** | `Services/PortOps.cs`, `PortEconomy.cs` | `lib/widgets/display/port_display_widget.dart` |
| **Planets & Colonies**| `Services/PlanetOps.cs` | `lib/widgets/display/planet_display_widget.dart` |
| **Quests & Tutorial** | `Services/QuestManager.cs` | `lib/widgets/quests/quest_widget.dart` |
| **AI NPC Chat** | `Services/AiNpcChatService.cs`, `NpcLoreCatalog.cs` | `lib/widgets/alien_communication_widget.dart` |
| **Stripe Billing** | `Services/PaymentService.cs`, `BillingWebhookController.cs` | `lib/widgets/private_galaxy_dashboard_widget.dart` |

---

## Appendix C: Related Documents

- [DEV_DOC_REACT_CLIENT.md](DEV_DOC_REACT_CLIENT.md) — React Modern Client Developer Reference & Store Architecture
- [CHANGELOG.md](CHANGELOG.md) — Chronological Repository Modification History
- [STRIPE_HOWTO.md](STRIPE_HOWTO.md) — Stripe Integration & Production Webhook Deployment Guide
- [dbcreate.txt](dbcreate.txt) — Authoritative Database Schema & Stored Procedure Definitions

---

*End of Sectorum Master Developer Documentation*
