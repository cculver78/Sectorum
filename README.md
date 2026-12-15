# Sectorum

**Explore. Trade. Build. Conquer.**

Sectorum is a persistent multiplayer space strategy game inspired by classic BBS door games, particularly TradeWars 2002. It combines the turn-based trading and exploration of those games with a modern graphical interface, a dynamic economy, planetary development, corporate warfare, AI-powered characters, and an integrated scripting and automation environment.

Originally created and developed by **Chuck Culver and Mike Jacobs**, Sectorum represents years of independent game development. This source release is intended to preserve that work and give the community an opportunity to carry it forward.

![License: Sectorum Community License](https://img.shields.io/badge/license-Sectorum%20Community%20License-blue)
![Game protocol: 2.4.0](https://img.shields.io/badge/game%20protocol-2.4.0-informational)
![Status: Legacy source release](https://img.shields.io/badge/status-legacy%20source%20release-lightgrey)

## Project status

Sectorum is being released as **source-available software**. This is a legacy source release, not a relaunch of the original game or a commitment to ongoing development, hosting, maintenance, or technical support by its original creators.

The community is welcome to explore the code, modernize the technology stack, fix bugs, develop new features, and operate noncommercial servers, subject to the [Sectorum Community License](LICENSE.md).

This repository starts with a cleaned snapshot of the codebase rather than the original development history. Operators must supply their own infrastructure, configuration, credentials, and external service accounts.

## Gameplay

Command your own starship in a persistent galaxy. Build an empire through commerce, exploration, diplomacy, colonization, or combat. Join a corporation, establish territory, or strike out on your own as a trader, explorer, or outlaw.

| System | Features |
| --- | --- |
| Galaxy generation | Seeded procedural generation, configurable galaxy sizes and rules, alien territories, warp networks, wormholes, and independent public or private galaxies. |
| Exploration | Interactive fog-of-war starmap, sector scanners, map notes, route plotting, standard and express autopilot, Worm Drive and Celestial Compass travel. |
| Economy | Dynamic commodity prices and inventories, port ownership and upgrades, trade agreements, banking, loans, black markets, and artifact trading. |
| Ships and fleets | Multiple ship classes, equipment upgrades, crew officers, alien artifacts, boarding, towing, cargo transfers, and personal or corporate ownership. |
| Combat | PvP and PvE encounters, ship and port raids, defensive and offensive fighters, toll fighters, sentry and tracking mines, cloaking, and destruction recovery. |
| Planets | Colonization, population management, commodity production, fighter assembly, Citadel upgrades, planetary defenses, trade agreements, and planetary relocation. |
| Progression | Experience, 23 progression levels, alignment, rookie protection, multi-stage quests, the First Flight tutorial, bounties, and PvE contracts. |
| Corporations | Player organizations, shared assets, leadership, invitations, corporate territory, and ship ownership approvals. |
| Communications | Subspace mail, direct and global radio, ship hails, Tavern Wall, personal news, and galaxy activity feeds. |
| Special locations | Stardock, Class 0 starports, the Void Market, Lenny's Repo Depot, Artifact Exchange, shipyards, and The Rebel Android tavern. |
| AI and discovery | Gemini-powered NPC conversations, character lore, AI Galaxy Director events, temporary Outer Rim regions, sector surveys, research progression, and Galaxy Pulse. |

### A persistent universe

Turns regenerate on scheduled ticks, while the server's **Exturn** engine handles ongoing economic activity, planetary production, NPC behavior, taxes, interest, and world maintenance. Each galaxy has its own configuration, characters, assets, and progression.

## Clients

Sectorum provides several ways to interact with the same authoritative game server.

### Modern React client

The primary graphical client features a responsive sci-fi cockpit, live ship and sector telemetry, an interactive PixiJS starmap, modular gameplay panels, and real-time message polling.

- React 18, TypeScript, Vite, and Zustand
- Hardware-accelerated starmap rendering with PixiJS
- Browser and Windows desktop experiences sharing the same React codebase
- Tauri v2 desktop packaging, with an optional Steamworks integration build

### Classic Flutter client

The original graphical client is retained for historical compatibility and continued development. It shares the same backend and gameplay protocol as the modern client. Some features differ between the two interfaces.

### S.W.A.R.M.

**Sectorum Wide Automation & Routing Module** is an alternate text-driven client inspired by classic terminal interfaces and Windows 3.1. Designed for advanced commanders, it includes considerably more than a traditional command console:

- Movable, resizable cockpit windows and shareable layouts
- Command aliases, history, and linear macros
- A custom sandboxed `.swarm` scripting language with variables, conditions, loops, functions, and reusable modules
- Event-driven automation and notifications
- Integrated Workbench with autocomplete, breakpoints, stepping, variable inspection, execution traces, diagnostics, simulation, and version history
- Package management with dependency resolution and integrity checks
- Trade route discovery, profit-per-turn ranking, and bounded automated economic jobs

Automation is session-bound, subject to execution budgets and server validation, and designed to prohibit automated PvP. The original implementation includes entitlement-based access controls.

## Architecture and technology stack

All clients communicate with the same ASP.NET backend. The server is authoritative for gameplay, movement, combat, prices, inventory, progression, and persistence. Clients dispatch commands and display results rather than determining gameplay outcomes themselves.

```mermaid
flowchart TD
    R[React web client] --> A[ASP.NET Web API]
    D[Tauri Windows client] --> A
    F[Flutter classic client] --> A
    S[S.W.A.R.M. client] --> A
    A --> G[Gameplay services and galaxy simulation]
    G --> DB[(Microsoft SQL Server)]
    T[Scheduled turn ticks and Exturns] --> A
    A --> X[External service integrations]
```

| Component | Technology |
| --- | --- |
| Backend | C#, ASP.NET Web API 2, ASP.NET MVC 5, .NET Framework 4.8 |
| Database | Microsoft SQL Server, stored procedures, transaction ledgers and concurrency controls |
| Modern web client | React 18, TypeScript, Vite, Zustand, PixiJS |
| Classic client | Flutter / Dart |
| Desktop client | Tauri v2, Rust, Windows WebView2; optional Steamworks bridge |
| S.W.A.R.M. | React 19, TypeScript, Vite, Zustand, custom CSS and scripting runtime |
| AI integration | Google Gemini API |
| Authentication | Local accounts and Google OAuth |
| Billing | Stripe Checkout, Customer Portal, and webhooks |
| Email | SMTP via System.Net.Mail |
| Hosting and operations | Windows, IIS, PowerShell, Windows Task Scheduler |

## Repository structure

Key paths from the developer documentation:

```text
Sectorum/
├── SectorumApp/
│   ├── Sectorum/          # ASP.NET backend and admin interface
│   └── Sectorum.Tests/    # Backend tests
├── react-client/          # Modern React client
│   └── src-tauri/         # Windows desktop packaging
├── sectorum/              # Classic Flutter client
├── swarm-client/          # S.W.A.R.M. terminal and automation client
├── General/               # Developer docs, SQL schema, configuration and operations
├── Update SQL/            # Database migrations and maintenance scripts
├── BaseInstallers/        # Server bootstrap and IIS installation scripts
├── website/               # Marketing website and Captain's Manual
├── LICENSE.md             # Sectorum Community License
└── README.md              # This document
```

## Getting started

Sectorum's original backend is a Windows/IIS application targeting .NET Framework 4.8 and Microsoft SQL Server. Running the entire game requires more than building the frontend. The original deployment scripts are provided as a starting point for operators to review and adapt to their own environment.

### Backend and database

1. Prepare a Windows development or hosting environment with the .NET Framework 4.8 development tools, IIS (including URL Rewrite for the documented production layout), and SQL Server.
2. Review `General/dbcreate.txt`, the authoritative fresh-install SQL schema and stored procedures. Review `Update SQL/` for migrations applicable to existing databases.
3. Configure a new local runtime configuration (`C:\SectorumData\sectorum.config` in the documented setup), using your own database credentials, scheduler secret, and any required external service settings. Never commit populated configuration or secrets.
4. Build and configure the ASP.NET application in `SectorumApp/Sectorum/`. Review `BaseInstallers/` and `Rebuild-Backend.ps1` before executing any deployment automation.
5. Configure the scheduled turn ticks and Exturn jobs. Create and initialize a galaxy using the administrative tools and Big Bang world generator.

Google OAuth, Gemini, SMTP, Stripe, and Steam-related functionality require their respective configuration where used. Review or disable original billing and entitlement workflows as appropriate for a noncommercial deployment. The presence of billing code does not grant commercial-use permission.

### Modern web client

The React developer documentation specifies Node.js 24 and npm 10 or later (within the project's declared engine constraints). From the repository root:

```bash
cd react-client
npm ci
npm run dev
```

The documented default development API target is `https://localhost:44379`, proxied through Vite. Configure `VITE_API_TARGET` or `VITE_API_BASE_URL` as appropriate for your own backend. Review configuration before starting any client to avoid unintentionally connecting to a historical production endpoint.

Useful development commands from `react-client/`:

```bash
npm run typecheck
npm run lint
npm test -- --run
npm run build
```

### S.W.A.R.M. client

From the repository root:

```bash
cd swarm-client
npm ci
npm run dev
```

The development interface is served under `/swarm/`. Consult the module's package configuration for toolchain requirements and the developer reference for API proxy, access controls, and deployment configuration. Use `npm run build` for a production bundle and `npm test -- --run` to run its tests.

### Desktop and classic clients

The standalone Tauri desktop workflow uses `npm run desktop:dev` and `npm run desktop:build` from `react-client/`. Windows desktop development requires the appropriate Rust and Tauri prerequisites. Steam-specific workflows are documented separately in the React developer reference and require authorized Steamworks configuration.

The classic Flutter client resides in `sectorum/`; the original IIS deployment hosted it under `/old/`. Consult the project configuration and deployment scripts for its build requirements.

### Deployment and verification

The original IIS arrangement serves React at `/`, Flutter at `/old/`, S.W.A.R.M. at `/swarm/`, and the backend at `/api/`. The repository's documented PowerShell build scripts support these separate deployment targets.

`Check-Build.ps1` provides a build-only verification workflow. It does not execute the test suites or package the Tauri desktop client. Review the backend integration tests and each frontend's test runner separately.

These instructions are an orientation guide, not a verified turnkey installation procedure for the cleaned release. Expect to adapt configuration and deployment scripts to your environment.

## Documentation

The project includes extensive technical documentation. Locate the following documents in the repository (the master documentation identifies `General/` as its documentation directory):

| Document | Contents |
| --- | --- |
| `DEV_DOCUMENT.MD` | Master developer reference: architecture, gameplay mechanics, protocol, database, AI, infrastructure, security, and testing. |
| `DEV_DOC_REACT_CLIENT.md` | React client architecture, gameplay systems, state stores, API integration, builds, and desktop packaging. |
| `DEV_DOC_SWARM.md` | S.W.A.R.M. architecture, command parser, scripting runtime, event automation, Workbench, packages, and economic automation. |
| `SWARM_USER_MANUAL.md` | Commander's guide to the console, scripting language, macros, Workbench, packages, and trade automation. |

Additional documented resources include `General/dbcreate.txt`, `General/galaxydefaults.txt`, and the Captain's Manual in `website/`.

## Community development

Sectorum is available for preservation, experimentation, and community-led development. Potential directions include modernizing the backend, improving deployment portability, expanding gameplay, maintaining the existing clients, and creating new interfaces or tools.

Please preserve creator attribution, comply with the license, and respect third-party notices. Do not submit credentials, private player information, production databases, or other sensitive data in issues or contributions. There is no guarantee that the original creators will review pull requests or provide support.

## License

Sectorum is released under the **Sectorum Community License (SCL)**. See [LICENSE.md](LICENSE.md) for the complete governing terms.

In summary, the intended community licensing model permits noncommercial use, modification, forking, redistribution, and hosting, subject to the license conditions. Derivative versions must preserve attribution to the original creators, including renamed versions. Distributed or publicly hosted derivatives must make the corresponding covered source code available as required by the license. Commercial use and monetization require a separate written licensing agreement, except as expressly permitted by the license.

This is **source-available**, not OSI-approved open-source software. This summary is informational; the actual license controls. Third-party components remain subject to their respective terms.

For commercial licensing, use the contact information specified in `LICENSE.md`.

## Credits

**Original creators and developers: Chuck Culver and Mike Jacobs.**

Sectorum was inspired by the classic BBS space trading games that helped establish the genre, especially TradeWars 2002. Sectorum is an independent project; references to those games acknowledge their inspiration and do not imply endorsement or affiliation.

Thank you to everyone who played, tested, reported bugs, offered feedback, and helped shape Sectorum over the years.

---

*We would rather see someone breathe new life into Sectorum than let years of work go to waste. The next chapter belongs to the community.*
