# S.W.A.R.M. Commander's User Manual & Reference Guide

**Sectorum Wide Automation & Routing Module (S.W.A.R.M.)**  
**Version:** 2.4.1

---

## 1. Introduction & Access

S.W.A.R.M. is an advanced, text-driven commanding interface for Sectorum, styled after classic 16-bit windowing environments. It allows commanders to interact with Sectorum's live galaxy state through a low-latency command console, customizable multi-pane desktop, linear automation macros, and the full-featured **S.W.A.R.M. Workbench Developer Studio**.

### Access & Entitlement
- Access to S.W.A.R.M. requires an active **S.W.A.R.M. Access** or **Sectorum Bundle** subscription, or administrator status.
- Subscription access ends when its entitlement period expires, even if a stale provider status still says `active` or `trialing`.
- Authorized commanders access the module via `/swarm` or the advanced interface launcher.
- The React login screen also provides a direct **SWARM** link in its top navigation.
- Google sign-in should be opened from the canonical `https://game.sectorum.net/swarm/` address; the browser uses the compatible Google sign-in flow automatically.
- If you log in without an active subscription, you will see the **S.W.A.R.M. ACCESS REQUIRED** screen where you can view available plans, subscribe, or manage an existing subscription through the Stripe Billing Portal.
- All actions communicate securely with Sectorum's server-authoritative backend via `SectorumApi`.

### Billing & Subscription Management
- The plan chooser displays current plan names, recurring prices, and availability supplied by the Sectorum billing server.
- Standalone hosting does not include S.W.A.R.M. access, and standalone S.W.A.R.M. access does not include private galaxy hosting. The bundle includes both.
- **Top Status Bar Indicator:** The left side of the top desktop toolbar continuously displays your active subscription status (e.g. `Sub: Active (24d)`, `👑 Sub: Admin`, or `Sub: Active (Permanent)`). When 7 or fewer days remain before renewal or expiration, the indicator turns into a prominent warning (e.g. `⚠️ Sub: Renews in 5d` / `⚠️ Sub: Expires in 3d`) and posts a system notice to the Notification Center.
- **Subscription Management Window:** Click the subscription status indicator on the left or the **Billing...** button on the right (or type `billing` / `sub` in the console) to open the Subscription Management dialog. This window displays your active plan, entitlements, billing type, renewal/expiration date, days remaining, and direct actions to manage through the Stripe Customer Portal, change plans, or refresh status.
- If your access was granted manually by an administrator, the dialog clearly indicates manual access and notes that it does not renew through Stripe.

---

## 2. Cockpit Layout & Telemetry Windows

The S.W.A.R.M. cockpit is arranged across 6 interactive, movable, and resizable Windows 3.1 styled panes:

1. **Sector Telemetry (Top-Left):**
   - Live sector number, name, and outbound warp destinations.
   - Navigational hazards (`NavHaz%`) and territory affiliations.
   - Deployed defenses and sector items (sentry mines, tracking mines, marker beacons, disruptors, fighters).
2. **Command Console (Top-Center):**
   - High-contrast retro CRT terminal with colored log severity output.
   - Real-time command entry with history cycling (Up/Down arrows) and alias expansion.
   - Active automation status indicators and quick-abort stop buttons.
3. **Ship Status (Top-Right):**
   - Active vessel hull name, class, ship cash, fighters, shields, hold breakdown (Fuel, Organics, Equipment, Colonists).
   - Total bank credits and remaining turns.
   - Direct shortcuts for **Manual**, **Workbench**, **Macros**, and **Leave Galaxy**.
4. **Port & Planets (Bottom-Left):**
   - Detailed port commodity stock and trade directions (B/S).
   - Inhabited and uninhabited planet summaries, citadel levels, and planetary ownership.
5. **Event Log (Bottom-Center):**
   - Live synchronized event feed of subspace communications, combat reports, and sector movements.
   - To browse current galaxy-wide developments or review activity since your previous connection, use **Galaxy Pulse** and the return summary in the standard Sectorum cockpit.
6. **Contacts & Comms (Bottom-Right):**
   - Non-cloaked vessels and contacts present in the current sector.

### Toolbar Controls
- **Subscription Status (Left):** Displays active subscription plan and time remaining (`Sub: Active (24d)`, `👑 Sub: Admin`, or `Sub: Active (Permanent)`). If 7 or fewer days remain, changes to a bold warning (`⚠️ Sub: Renews in 5d` / `⚠️ Sub: Expires in 3d`). Clicking opens the Subscription Management window.
- **Manual...**: Opens the interactive in-game User Manual and Reference Guide.
- **Workbench...**: Opens the complete S.W.A.R.M. Workbench / Developer Studio.
- **Macros...**: Opens the Macro Manager and sequential command builder.
- **Events...**: Opens the Event Monitor window (Live stream, Armed scripts, Limits & Budgets).
- **Notices...**: Opens the Notification Center window with desktop-style notices.
- **Layout...**: Opens the Window Layout Manager for cross-browser URL sharing, JSON export/import, presets, and named profiles.
- **Reset Layout**: Restores default window arrangement and positions.
- **Packages...**: Opens the S.W.A.R.M. Package Manager.
- **Billing...**: Opens the Subscription Management window (or type `billing` / `sub` in the console).

The manual's search field filters topics by feature and command keywords; clear it to restore the complete topic list.

The **Manual**, **Workbench**, **Event Monitor**, **Notification Center**, **Layout Manager**, **Macro Manager**, **Subscription Management**, and their sub-dialogs are movable and resizable windows. Drag a title bar to reposition a window, drag its lower-right corner to change its size, and click the down-arrow button in the title bar to minimize or restore it. Minimized window title bars can be dragged cleanly all the way to the bottom edge of the desktop.

---

## 3. Console Command Reference

| Command | Usage / Example | Description | Turns |
| :--- | :--- | :--- | :--- |
| `status` (or `refresh`) | `status` | Displays full player status, credits, active ship, and turns. | 0 |
| `sector` | `sector` | Displays current sector telemetry, warps, port, and planets. | 0 |
| `warps` | `warps` | Lists adjacent warp conduits from current sector. | 0 |
| `billing` (or `sub`) | `billing` | Opens the Subscription Management window. | 0 |
| `warp` | `warp <sectorNumber>` | Warps vessel to an adjacent connected sector. Non-adjacent targets are rejected locally with the available warp list. | 1 |
| `port` | `port [report] [sector]` | Displays commodity pricing and stock for current sector, or fetches fresh report. | 0 |
| `dock` | `dock` | Docks ship at sector port. | 1 |
| `undock` | `undock` | Undocks ship from port back into open sector. Rejected locally if not docked (or if landed — use `launch`). | 1 |
| `buy` (or `b`) | `buy <fuel\|organics\|equipment> <qty\|max>` | Purchases commodity units from docked port. | 0 |
| `sell` (or `s`) | `sell <fuel\|organics\|equipment> <qty\|max>` | Sells commodity units to docked port. | 0 |
| `find` (or `search`) | `find <ports\|routes\|best> [options]` | Discovers ports or ranks profitable trade pairs in known space. | 0 |
| `trade` | `trade <route\|path\|stop> [options]` | Starts a discovered/direct loop or a linear one-way trade path, or stops active trading. | Var |
| `jobs` | `jobs` | Lists active and recent in-memory trade jobs. | 0 |
| `job` | `job <status\|stop> [id]` | Displays real-time trade job telemetry or halts execution. | 0 |
| `planets` (or `planet`) | `planets` | Lists planets in current sector. | 0 |
| `items` (or `defenses`, `mines`) | `items` | Lists sector defenses, beacons, and items in the current sector. | 0 |
| `launch` | `launch` | Launches vessel from planet surface into sector. | 1 |
| `scan` | `scan` | Scans the sector for other ships. | 0 |
| `inventory` (or `inv`) | `inventory` | Displays cargo holds, commodities, and ship cash. | 0 |
| `ships` | `ships` | Lists all owned vessels across the galaxy. | 0 |
| `map` | `map <sectorId>` | Retrieves map data for a target sector without traveling there. | 0 |
| `attack` (or `att`) | `attack <shipId>` | Engages in combat against a ship. (**MANUAL ONLY**). | 1 |
| `raid` | `raid <shipId>` | Raids a target ship. (**MANUAL ONLY**). | 1 |
| `macro` (or `macros`) | `macro <list\|show\|run\|delete\|create\|stop>` | Manages linear command sequences. | 0 |
| `script` (or `scripts`) | `script <list\|show\|run\|stop\|arm\|disarm\|armed\|validate\|delete>` | Manages `.swarm` automation scripts. | 0 |
| `events` (or `event`) | `events <list\|monitor\|pause\|resume\|clear\|disarm>` | Manages event automation, history, and monitoring. | 0 |
| `layout` (or `layouts`) | `layout <export\|import\|preset\|reset\|share\|link>` | Opens the Window Layout Manager. | 0 |
| `package` (or `pkg`) | `package <list\|inspect\|export\|deps>` | Manages SWARM packages. | 0 |
| `run` | `run <macroName\|scriptName>` | Executes a saved macro or `.swarm` script. | 0 |
| `stop` | `stop` | Immediately cancels any active trade job, macro, script, or event execution. | 0 |
| `alias` | `alias [name command]` | Creates or lists command aliases. | 0 |
| `history` | `history` | Displays recently executed commands. | 0 |
| `help` (or `?`, `manual`) | `help [manual]` | Displays available commands and opens the user manual. | 0 |
| `clear` (or `cls`) | `clear` | Clears console history. | 0 |

Turn banks regenerate on timed ticks. If a player's state remains busy after the turn tick's lock wait, that player's update is skipped for that tick and a galaxy notice reports that one or more updates were skipped.

---

## 4. Macro Automation

Macros are linear, step-by-step command sequences without variables, loops, or branching.

- **Creating Macros:** Open the **Macros...** window, enter a unique name and commands (one per line).
- **Execution:** Run via `run <macroName>` or the GUI Run button.
- **Pacing Delay:** Configurable from 500 ms to 5,000 ms (default 1,000 ms) between steps.
- **Safety Halt:** Execution halts immediately on the first error or if `stop` is issued.

---

## 5. Scripting Language & Sandboxed Runtime (.swarm)

The `.swarm` domain-specific language allows advanced automation with variables, arithmetic, conditional branching, loops, functions, and modules.

### Language Constructs

1. **Variables & Assignments:**
   ```swarm
   let targetSector = 42
   let minFuel = 15
   let isSafe = true
   ```

2. **User-Defined Functions & Local Scoping:**
   ```swarm
   function calculateMargin(cost, price) {
       let margin = price - cost
       return margin
   }

   let netMargin = calculateMargin(20, 50)
   print "Margin: " + netMargin
   ```
   *Note: Variables declared inside functions are function-local and do not overwrite global constants.*

3. **Top-Level Module Imports:**
   ```swarm
   import "trade-utils"
   import "nav-utils"
   import "cargo-utils"

   if isProfitable(50, 100) {
       print "Profitable trade opportunity detected."
   }
   ```

4. **Conditionals & Branching:**
   ```swarm
   if cargo("fuel") < 20 and not docked() {
       dock
       buy fuel max
       undock
   } else {
       print "Fuel reserves adequate."
   }
   ```

5. **Bounded Loops:**
   ```swarm
   for dest in warps() {
       print "Outbound conduit -> Sector " + dest
   }

   let count = 0
   while count < 3 {
       count = count + 1
       print "Loop step " + count
   }
   ```

6. **Direct Command Invocation:**
   ```swarm
   let targetSector = 42
   warp targetSector
   dock
   buy fuel max
   undock
   ```

7. **Stopping Scripts:**
   ```swarm
   if turns() < 50 {
       print "Emergency: Insufficient turns remaining."
       stop
   }
   ```

### Built-in Query Functions

- `turns()`: Returns remaining turns.
- `credits()` / `bankCredits()`: Returns player's bank credits.
- `cash()` / `shipCash()`: Returns ship cash carried on active vessel.
- `sectorNumber()`: Returns current sector number.
- `sector()`: Returns sanitized sector telemetry record.
- `warps()`: Returns array of adjacent sector numbers.
- `docked()`: Returns `true` if ship is currently docked at port.
- `landed()`: Returns `true` if ship is currently landed on planet surface.
- `ship()`: Returns active ship record.
- `ships()`: Returns array of all owned ships.
- `cargo(commodity)`: Returns hold count for fuel, organics, equipment, or colonists.
- `freeHolds()`: Returns empty hold count.
- `totalHolds()`: Returns total vessel cargo capacity.
- `inventory()`: Returns credit/cash balance and hold breakdown.
- `port()`: Returns current port details or `null`.
- `planets()`: Returns array of planets in current sector.
- `contacts()`: Returns array of other ships in sector.
- `shortestPath(targetSector)`: Computes server-authoritative route steps to target sector.

### Built-in Standard Modules

- `trade-utils`: Profit and margin evaluation helpers (`calculateMargin`, `estimateProfit`, `isProfitable`).
- `nav-utils`: Route calculations and turn verification (`turnsNeeded`, `canReach`, `isDirectWarp`).
- `cargo-utils`: Inventory capacity checks (`hasFreeHolds`). Sectorum movement is turn-based; S.W.A.R.M. does not implement refueling or a movement-fuel reserve.

### Script Runtime Limits & Guards

- **Max Statements:** 500 statements per run (100 for event handlers).
- **Max Loop Iterations:** 100 iterations per run (20 for event handlers).
- **Max Gameplay Mutations:** 50 state-changing actions (`warp`, `dock`, `buy`, etc.) per run (5 for event handlers).
- **Max Call Stack Depth:** 15 call frames.
- **Max Functions:** 50 functions per script/module.
- **Max Execution Timeout:** 5 minutes (30 seconds for event handlers).
- **Mutation Pacing:** Minimum 1,000 ms delay between gameplay mutations.
- **Recursion Prohibition:** Direct and indirect recursion cycles are strictly rejected by pre-flight validation.

---

## 6. S.W.A.R.M. Workbench & Package Manager

The **Workbench** is an integrated development, debugging, and simulation environment for authoring `.swarm` programs without leaving the client.

### Workbench Features
1. **File Navigator (Left Sidebar):** Browse, filter, create, duplicate, and delete `.swarm` scripts and reusable modules. Files owned by packages display a distinct icon and origin.
2. **Code Editor (Top Right):**
   - Gutter with line numbers and red statement breakpoints (`●`).
   - Active execution yellow pointer (`▶`) in debug mode.
   - Package-owned files have a unique header allowing you to **Save as Local Copy** or **Revert to Baseline**.
   - Autocomplete popup for keywords, builtins, commands, events, and module names.
   - Keyboard Shortcuts: `Ctrl+S` (Save), `Ctrl+F` (Find/Replace), `Ctrl+/` (Toggle Comment), `Tab` (2-space indent).
3. **Tabbed Inspection Suite (Bottom Right):**
   - **Output:** Live execution log, print statements, and notifications.
   - **Variables:** Scoped variable inspector displaying names, types, and values for current scope.
   - **Call Stack:** Interactive stack frame explorer.
   - **Execution Trace:** Sanitized, bounded audit log (up to 1,000 records) with filter categories (`COMMAND`, `FUNCTION`, `STATEMENT`, `NOTIFY`, `ERROR`).
   - **Diagnostics:** Real-time semantic analysis showing errors, warnings, and typo suggestions (`Did you mean ...?`).
   - **Event Policy:** Event capability inspector showing badge status (`AUTOMATION` vs `NOTIFICATION_ONLY`) and payload fields.
4. **Interactive Debugger:**
   - Set statement breakpoints by clicking the line gutter.
   - Debug toolbar controls: **Continue**, **Step Over**, **Step Into**, **Step Out**, and **Stop**.
5. **Simulation Mode & Test Harness:**
   - Execute scripts in simulation mode without sending live mutation commands to the server.
   - Customize test fixtures (simulated turns, credits, cash, fuel, sector, and event triggers); telemetry built-ins read the configured fixture values.
   - Event scripts use the configured event name and attacker to run their matching handler through the same safe simulation path, including user-defined functions and imported modules.
6. **Version History & Unified Diff:**
   - Automatic snapshot recording on save whenever source code changes (up to 20 snapshots per file).
   - Unified diff viewer comparing selected snapshots with the current editor buffer.
   - 1-click version restore.
7. **Starter Templates & Reference Guide:**
   - Browse starter templates (empty routine, function library, route utility, cargo logistics, trading, event handlers).
   - Searchable reference guide for syntax, builtins, commands, and policy limits.

---

## 7. Event-Driven Automation, Notifications & Reactive Operations

Event-driven scripts react autonomously to Sectorum server and game state events while maintaining strict safety boundaries.

### Event Handler Syntax

```swarm
# Event script: top-level declarations and event handlers only
let minimumFuelCargo = 25

on sectorEntered {
    print "Entered sector " + sectorNumber()
    if cargo("fuel") < minimumFuelCargo {
        notify warning "Fuel Ore cargo level below the configured threshold."
    }
}

on cargoChanged when event.commodity == "fuel" and event.current < 10 cooldown 30s {
    notify critical "Fuel Ore cargo is low; movement still uses turns, not fuel."
}
```

### Event Capabilities: AUTOMATION vs. NOTIFICATION_ONLY

Events are strictly partitioned into two categories:
- **AUTOMATION (9 events):** Commander-initiated or self-contained state changes that may trigger gameplay mutations (e.g. `sectorEntered`, `docked`, `undocked`, `landed`, `launched`, `cargoChanged`, `creditsChanged`, `shipChanged`, `portUpdated`).
- **NOTIFICATION_ONLY (15 events):** External contacts, PvP, combat, and communications (e.g. `shipEnteredSector`, `shipLeftSector`, `hostileDetected`, `attackStarted`, `attacked`, `raidAttempted`, `battleReport`, `shipDestroyed`, `planetDestroyed`, `mailReceived`, `commReceived`, `newsReceived`, `corporationMessage`, `turnTick`, `serverTick`). Handlers for these events may calculate, log, and `notify`, but may NEVER execute gameplay mutations (including indirectly through function or module calls).

### Notification Center & `notify` Statement

Commanders can raise desktop-style notices with severity levels (`info`, `warning`, `critical`):
```swarm
notify info "Routine message received."
notify warning "Approaching hazard perimeter."
notify critical "Hostile ship entered sector!"
```

---

## 8. Safety & Anti-PvP Policy

- **No Automated PvP:** Official S.W.A.R.M. macros and scripts cannot execute combat commands (`attack`, `raid`). Any automation containing combat commands is rejected during pre-flight validation.
- **Single Automation Concurrency Lock:** Only one macro, script, or event handler mutation may execute at any given time. If an automation event triggers while another automation is running, the new mutation is suppressed.
- **Manual Command Safety:** Manual read-only queries (`status`, `sector`, `inventory`) and cancellation (`stop`) remain active during automation, while conflicting manual mutations are blocked.
- **Session-Bound Execution:** Script execution terminates immediately if the commander logs out, leaves the galaxy, or the session token expires. No unattended background bots exist.

---

## 9. Package Management

S.W.A.R.M. includes a robust Package Manager to distribute, install, and manage automation routines and their dependencies.

### Console Commands
- `package list`: View all installed packages and their versions.
- `package inspect <name>`: View package manifest, author, capabilities, and dependencies.
- `package deps`: View the installed package dependency tree.
- `package export <name>`: Generate a JSON distribution payload for an installed package.

### Package Manager UI
- Access the Package Manager through the main menu (e.g. from the Workbench).
- **Import/Install:** Load a package JSON file. The system parses the manifest, verifies capabilities, checks dependencies, and isolates any PvP or unauthorized capabilities before granting approval.
- **Create Package:** Bundle your local `.swarm` scripts and modules into a new distributable package.
- **Conflict Resolution:** When updating an existing package with locally modified files, the Package Update Conflict Dialog displays current and incoming source side by side. For each file, choose to Fork (Save as Local Copy) or Overwrite with the update.
- **Dependencies:** The Package Manager automatically blocks uninstallation if other installed packages depend on it, displaying the blocking chain clearly.

---

## 10. Economic & Logistics Automation

S.W.A.R.M. provides unattended economic route discovery, pricing intelligence, and autonomous port-pair trade loops designed around Sectorum's turn-based mechanics.

### 10.1 Port & Route Discovery
- **`port report [sector]`**: Fetches real-time commodity pricing and stock for the current sector or a previously visited sector. This costs **0 turns** and caches the report with an exact timestamp; unknown sectors are rejected.
- Temporary Galaxy Director market advisories can change an eligible commodity's port price by up to 30% for 4–24 hours. The advisory announcement states its duration. Reports, route calculations, and trade settlement use the same server pricing; automated jobs refresh prices before trading, so an older cached report is informational only.
- **`find ports [selling|buying] [commodity] [within N]`**: Searches known visited sectors for ports dealing in specific commodities. Examples:
  - `find ports selling organics within 6`
  - `find ports fuel`
- **`find routes [within N] [commodity C] [min-profit P] [min-margin M%] [sort ppt|profit|margin] [limit L]`**: Discovers complementary direct pairs and eligible three-port opportunities across known space.
  - **Confidence Tiers:**
    - `Candidate`: Ports are structurally complementary by classification (e.g. SBB paired with BSS), but current prices are unvisited.
    - `Estimated`: Both ports have cached reports with known ages and calculated net profit.
    - `Validated`: A trade job has performed the required live refresh for both endpoints in the current session.
  - **Cycle Profit Per Turn (PPT):** Ranks routes by total net profit divided by full steady-state discrete action cost. Warp, dock, and undock costs come from the active ship class and galaxy properties; they are not hard-coded to one turn.
- **`find best`**: Evaluates the best currently known opportunity from the commander's current sector, including direct pairs and discovered multi-port loops when their constraints are met. Results include estimated startup turns when available.

### 10.2 Automated Route Execution (`trade route` / `trade path`)
Initiate an unattended loop between two known ports, or a linear one-way path using known-sector look-ahead trading:
```
trade route|path <sectorA> <sectorB> [repeat N] [max-turns N] [reserve-turns N] [keep-cash N] [target-credits N] [min-profit N] [min-margin N] [on-change stop|skip|replan] [step-delay MS]
```
**Example:**
```
trade route 144 151 repeat 10 reserve-turns 40 keep-cash 50000 on-change stop
```

`route` repeats a two-port loop. `path` travels one way and evaluates the next profitable trade as it moves through the known universe. `find routes` and `find best` may also show a discovered three-port loop (`A→B→C→A`) when each leg is within the five-hop limit; discovery represents that opportunity as a multi-leg route for the runner.

**Execution Lifecycle:**
1. **Pacing & Navigation:** Vessel travels safely between sectors using shortest known paths.
2. **Mandatory Live Pre-Trade Refresh:** Upon arrival at a port sector, S.W.A.R.M. queries `getsector` at 0 turn cost to validate stock and price quotes before committing turns.
3. **Execution Steps:** Docking (server-configured turns) $\rightarrow$ Selling cargo (0 turns) $\rightarrow$ Buying return cargo (0 turns) $\rightarrow$ Undocking (server-configured turns). Warps use the active ship class's configured turn cost.
4. **Safety & Guardrails:**
   - **Frozen Turn Reserve (`reserve-turns`):** Evaluated at launch as `reserveTurns ?? max(20, ceil(startingTurns * 0.10))`. This safety floor is **frozen** and never shrinks as turns are spent. Turns are validated before every warp, dock, and undock.
   - **Active Cash Floor (`keep-cash`):** The runner will never spend active ship credits below this floor. If funds are insufficient to buy full holds without breaching `keep-cash`, purchase volume is automatically scaled down.
   - **Targeted Threat Aborts:** Execution halts if actual travel blockers occur (toll demands, entry failures, defensive sentry attack, or combat alerts), while passive neutral contacts do not disrupt trade.
   - **Market Invalidation Policy (`on-change`):** If prices change such that the trade is unprofitable, `stop` safeguards capital, `skip` advances where possible, and `replan` searches for a profitable replacement before stopping if none is found.
   - **Execution Budget:** Jobs are manually started, capped at five minutes and 50 state-changing requests, and enforce a 1,000–5,000 ms step delay (values below 1,000 ms are clamped). A job with no `repeat` or `max-turns` uses a 50-turn ceiling.
   - **Automation Source:** Route execution is intentionally manual-only. Macros and scripts may run read-only discovery commands, but cannot hand a background job the shared automation lock.

### 10.3 Job Monitoring & Control
- **`jobs`**: Displays the active job and the last 10 in-memory completed session jobs.
- **`job status [id]`**: Shows real-time telemetry (cycles completed, turns used, net profit, running time).
- **`job stop [id]`** or **`trade stop`** or **`stop`**: Immediately cancels active economic automation and returns ship control to manual mode. The Cockpit interface also displays a dedicated **STOP TRADE** button whenever an economic loop is running.

### 10.4 Navigation Compatibility
The S.W.A.R.M. cockpit keeps its existing command-driven navigation and does not add the React starmap's `USE RED SECTORS` checkbox or Danger confirmation modal. Its `warp`, `route`, and `path` commands continue to use the shared server movement protocol; the React client additionally supplies route-level Danger permission and the original requested destination for its autopilot safety flow. No new S.W.A.R.M. UI control is implied by the shared protocol fields.
