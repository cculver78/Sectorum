import React, { useState, useEffect, useRef, useCallback } from 'react';
import { Win31Button } from '../components/Win31Button';
import { FloatingWindow } from '../components/FloatingWindow';
import { useGameStore } from '../state/useGameStore';
import { useSessionStore } from '../state/useSessionStore';
import { useMessageStore } from '../state/useMessageStore';
import { useAutomationStore } from '../state/useAutomationStore';
import { useEventStore } from '../state/useEventStore';
import { useNotificationStore } from '../state/useNotificationStore';
import { CommandParser } from '../parser/CommandParser';
import { MacroExecutor } from '../automation/MacroExecutor';
import { ScriptExecutor } from '../automation/ScriptExecutor';
import { EconomicJobRunner } from '../trade/EconomicJobRunner';
import { MacroManager } from './MacroManager';
const ScriptManager = React.lazy(() => import('./ScriptManager').then(m => ({ default: m.ScriptManager })));
const PackageManager = React.lazy(() => import('../components/packages/PackageManager'));
import { HelpManual } from './HelpManual';
import { EventMonitor } from './EventMonitor';
import { NotificationCenter } from './NotificationCenter';
import { LayoutManager } from './LayoutManager';
import { SubscriptionManagementDialog } from '../components/billing/SubscriptionManagementDialog';
import { PlanChooserDialog } from '../components/billing/PlanChooserDialog';
import { useBillingStore } from '../state/useBillingStore';
import {
  getSubscriptionDisplayName,
  getSubscriptionDaysRemaining,
  getPrimarySwarmSubscription,
  formatPeriodEndDate,
} from '../utils/formatBilling';
import { LogEntry, LogSeverity } from '../parser/commandTypes';
import { useWindowLayout, type SwarmWindowId } from '../state/useWindowLayout';

import { SectorItem } from '../models';

function formatSectorItem(item: SectorItem): string {
  const k = item.itemKey.toLowerCase();
  let label = item.itemKey.replace(/^ITEM/i, '');
  if (k.includes('sentrymine')) label = 'Sentry Mines';
  else if (k.includes('trackingmine')) label = 'Tracking Mines';
  else if (k.includes('fighter')) label = 'Fighters';
  else if (k.includes('markerbeacon')) label = 'Marker Beacon';
  else if (k.includes('minedisruptor')) label = 'Mine Disruptor';
  else if (k.includes('debris')) label = 'Debris';
  else if (k.includes('artifact')) label = 'Artifact';

  const countStr = item.itemCount > 0 ? item.itemCount.toLocaleString() : '';
  const dataStr = item.itemData ? `"${item.itemData}"` : '';
  const val = countStr || dataStr;

  const owner = item.owningCorporationName
    ? `(Corp: ${item.owningCorporationName})`
    : item.owningPlayerName
    ? `(${item.owningPlayerName})`
    : '';

  return [label + (val ? `: ${val}` : ''), owner].filter(Boolean).join(' ');
}

function severityColor(severity: LogSeverity): { color: string; fontWeight?: 'normal' | 'bold' } {
  switch (severity) {
    case 'INPUT':
      return { color: '#ffffff', fontWeight: 'bold' };
    case 'MACRO':
      return { color: '#ffff55', fontWeight: 'bold' }; // Classic high-visibility yellow
    case 'SCRIPT':
      return { color: '#00ffff', fontWeight: 'bold' }; // Classic cyan
    case 'SCRIPT_OUTPUT':
      return { color: '#aaffff' }; // Light cyan
    case 'SUCCESS':
      return { color: '#55ff55', fontWeight: 'bold' }; // Retro green
    case 'ERROR':
      return { color: '#ff5555', fontWeight: 'bold' }; // Retro red
    case 'WARNING':
      return { color: '#ffaa00' };
    case 'SYSTEM':
      return { color: '#00ffff' };
    case 'INFO':
    default:
      return { color: '#c0c0c0' };
  }
}

export function MainInterface() {
  const { player, sector, error, hydrate, reset } = useGameStore();
  const user = useSessionStore((state) => state.user);
  const leaveGalaxy = useSessionStore((state) => state.leaveGalaxy);
  const { startPolling, stopPolling, events } = useMessageStore();
  const { activeType, activeName } = useAutomationStore();
  const armedScripts = useEventStore((state) => state.armedScripts);
  const disarmAll = useEventStore((state) => state.disarmAll);
  const notifications = useNotificationStore((state) => state.notifications);

  const isMacroRunning = activeType === 'MACRO';
  const isScriptRunning = activeType === 'SCRIPT';
  const isEventRunning = activeType === 'EVENT';
  const isJobRunning = activeType === 'JOB';
  const isRunning = isMacroRunning || isScriptRunning || isEventRunning || isJobRunning;

  const unreadNoticesCount = notifications.filter((n) => !n.acknowledged).length;

  const [command, setCommand] = useState('');
  const [log, setLog] = useState<LogEntry[]>([]);
  const [showMacroManager, setShowMacroManager] = useState(false);
  const [showScriptManager, setShowScriptManager] = useState(false);
  const [showHelpManual, setShowHelpManual] = useState(false);
  const [showEventMonitor, setShowEventMonitor] = useState(false);
  const [showNotificationCenter, setShowNotificationCenter] = useState(false);
  const [showLayoutManager, setShowLayoutManager] = useState(false);
  const [showPackageManager, setShowPackageManager] = useState(false);
  const [showSubscriptionManager, setShowSubscriptionManager] = useState(false);
  const [showPlanChooserModal, setShowPlanChooserModal] = useState(false);
  const [activeWindow, setActiveWindow] = useState<SwarmWindowId>('console');
  const logEndRef = useRef<HTMLDivElement>(null);
  const { layouts, updateWindow, focusWindow, resetLayout } = useWindowLayout(user?.userID);

  const subscriptions = useBillingStore((state) => state.subscriptions);
  const isLoadingSubscriptions = useBillingStore((state) => state.isLoadingSubscriptions);
  const billingError = useBillingStore((state) => state.billingError);
  const loadSubscriptions = useBillingStore((state) => state.loadSubscriptions);
  const sessionGuid = useSessionStore((state) => state.sessionGuid);

  useEffect(() => {
    void loadSubscriptions();
    const timer = window.setInterval(() => { void loadSubscriptions(); }, 5 * 60 * 1000);
    return () => window.clearInterval(timer);
  }, [loadSubscriptions]);

  const notifiedSubWarningRef = useRef<string | null>(null);

  useEffect(() => {
    // A new login must not inherit the previous pilot's warning de-dup key.
    notifiedSubWarningRef.current = null;
  }, [sessionGuid]);

  useEffect(() => {
    if (user?.isAdmin) return;
    const primarySub = getPrimarySwarmSubscription(subscriptions);
    if (!primarySub || !primarySub.currentPeriodEnd) return;

    const days = getSubscriptionDaysRemaining(primarySub);
    if (days !== null && days <= 7 && days >= 0) {
      const warningKey = `${primarySub.planKey}_${primarySub.currentPeriodEnd}_${days}`;
      if (notifiedSubWarningRef.current !== warningKey) {
        notifiedSubWarningRef.current = warningKey;
        const verb = primarySub.status.toLowerCase() === 'canceled' ? 'expires' : 'renews';
        const dateStr = formatPeriodEndDate(primarySub.currentPeriodEnd);
        useNotificationStore.getState().addNotification(
          'warning',
          `Your S.W.A.R.M. subscription ${verb} in ${days} day(s) on ${dateStr}. Click Billing to manage.`,
          'BILLING'
        );
      }
    }
  }, [subscriptions, user?.isAdmin, sessionGuid]);

  const isAdmin = Boolean(user?.isAdmin);
  const primarySub = getPrimarySwarmSubscription(subscriptions);
  const daysRemaining = getSubscriptionDaysRemaining(primarySub);
  const isExpiringSoon = !isAdmin && daysRemaining !== null && daysRemaining <= 7;

  let subStatusText = isLoadingSubscriptions ? 'Sub: Checking...' : 'Sub: Unavailable';
  let subTooltip = billingError || 'Subscription status is not currently available.';

  if (isAdmin) {
    subStatusText = '👑 Sub: Admin';
    subTooltip = 'Administrator Account - Full access. Click to view subscription details.';
  } else if (primarySub) {
    const planName = getSubscriptionDisplayName(primarySub.planKey);
    const isCanceled = primarySub.status.toLowerCase() === 'canceled';
    if (daysRemaining !== null) {
      if (daysRemaining <= 7) {
        subStatusText = `⚠️ Sub: ${isCanceled ? 'Expires' : 'Renews'} in ${daysRemaining}d`;
        subTooltip = `Warning: S.W.A.R.M. subscription ${isCanceled ? 'expires' : 'renews'} in ${daysRemaining} day(s) on ${formatPeriodEndDate(primarySub.currentPeriodEnd)}. Click to manage.`;
      } else {
        subStatusText = `Sub: Active (${daysRemaining}d)`;
        subTooltip = `${planName} (Active) - Renews on ${formatPeriodEndDate(primarySub.currentPeriodEnd)} (${daysRemaining} days remaining). Click to manage.`;
      }
    } else {
      subStatusText = 'Sub: Active (Permanent)';
      subTooltip = `${planName} (Permanent / Manual Grant). Click to manage.`;
    }
  } else if (!isLoadingSubscriptions && !billingError) {
    subStatusText = 'Sub: Inactive';
    subTooltip = 'No active subscription found. Click to view plans.';
  }

  const handleWindowFocus = useCallback((id: SwarmWindowId) => {
    setActiveWindow(id);
    focusWindow(id);
  }, [focusWindow]);

  const handleResetLayout = () => {
    resetLayout();
    setActiveWindow('console');
  };

  const appendCommandResponse = (response: string) => {
    if (!response) return;
    if (response === '__CLEAR__') {
      setLog([]);
      return;
    }

    const trimmed = response.trim();
    const isError =
      trimmed.startsWith('ERROR:') ||
      trimmed.startsWith('COMMAND FAILED:') ||
      trimmed.includes('MACRO HALTED') ||
      trimmed.includes('SCRIPT HALTED') ||
      trimmed.startsWith('UNKNOWN COMMAND:') ||
      trimmed.startsWith('Unable to run') ||
      trimmed.startsWith('A macro is already running') ||
      trimmed.startsWith('A script is already running') ||
      / failed:/i.test(trimmed);
    const isSuccess =
      trimmed.startsWith('STATUS:') ||
      trimmed.startsWith('WARP:') ||
      trimmed.startsWith('DOCK:') ||
      trimmed.startsWith('UNDOCK:') ||
      trimmed.startsWith('LAUNCH:');

    let severity: LogSeverity = 'INFO';
    if (isError) severity = 'ERROR';
    else if (isSuccess) severity = 'SUCCESS';

    setLog((prev) => {
      const last = prev[prev.length - 1];
      const isAutomationTranscript = response.includes('[SWARM MACRO]') || response.includes('[SWARM SCRIPT]');
      if (last && (last.text === response || (isAutomationTranscript && response.includes(last.text)))) {
        return prev;
      }
      return [...prev, { text: response, severity }];
    });
  };

  const [history, setHistory] = useState<string[]>(() => {
    try {
      const s = localStorage.getItem('swarm_cmd_history');
      return s ? JSON.parse(s) : [];
    } catch {
      return [];
    }
  });
  const [historyIndex, setHistoryIndex] = useState(-1);

  // Initial load
  useEffect(() => {
    void hydrate();
    startPolling();

    // Connect streaming output handlers
    MacroExecutor.setOutputHandler((entry) => {
      setLog((prev) => [...prev, entry]);
    });
    ScriptExecutor.setOutputHandler((entry) => {
      setLog((prev) => [...prev, entry]);
    });

    return () => {
      MacroExecutor.setOutputHandler(null);
      ScriptExecutor.setOutputHandler(null);
      stopPolling();
      reset();
    };
  }, [hydrate, reset, startPolling, stopPolling]);

  // Auto-scroll log
  useEffect(() => {
    logEndRef.current?.scrollIntoView({ behavior: 'smooth' });
  }, [log]);

  const handleCommand = async () => {
    if (!command.trim()) return;
    const cmdStr = command.trim();
    setCommand('');

    const newHistory = [cmdStr, ...history.filter((h) => h !== cmdStr)].slice(0, 50);
    setHistory(newHistory);
    setHistoryIndex(-1);
    try {
      localStorage.setItem('swarm_cmd_history', JSON.stringify(newHistory));
    } catch {
      // ignore
    }

    setLog((prev) => [...prev, { text: `> ${cmdStr}`, severity: 'INPUT' }]);

    const lowerCmd = cmdStr.toLowerCase();
    if (lowerCmd === 'macro' || lowerCmd === 'macro manager' || lowerCmd === 'macros') {
      setShowMacroManager(true);
      setLog((prev) => [...prev, { text: 'Opened Macro Manager window.', severity: 'SYSTEM' }]);
      return;
    }

    if (lowerCmd === 'script' || lowerCmd === 'script manager' || lowerCmd === 'scripts') {
      setShowScriptManager(true);
      setLog((prev) => [...prev, { text: 'Opened S.W.A.R.M. Workbench Developer Studio.', severity: 'SYSTEM' }]);
      return;
    }

    if (lowerCmd === 'manual' || lowerCmd === 'help') {
      setShowHelpManual(true);
      setLog((prev) => [...prev, { text: 'Opened User Manual & Reference window.', severity: 'SYSTEM' }]);
      return;
    }

    if (lowerCmd === 'workbench' || lowerCmd === 'dev' || lowerCmd === 'ide') {
      setShowScriptManager(true);
      setLog((prev) => [...prev, { text: 'Opened S.W.A.R.M. Workbench Developer Studio.', severity: 'SYSTEM' }]);
      return;
    }

    if (lowerCmd === 'events' || lowerCmd === 'events monitor' || lowerCmd === 'event monitor') {
      setShowEventMonitor(true);
      setLog((prev) => [...prev, { text: 'Opened Event Monitor window.', severity: 'SYSTEM' }]);
      return;
    }

    if (lowerCmd === 'notices' || lowerCmd === 'notifications' || lowerCmd === 'notification center') {
      setShowNotificationCenter(true);
      setLog((prev) => [...prev, { text: 'Opened Notification Center window.', severity: 'SYSTEM' }]);
      return;
    }

    if (lowerCmd === 'layout' || lowerCmd === 'layouts' || lowerCmd === 'layout manager') {
      setShowLayoutManager(true);
      setLog((prev) => [...prev, { text: 'Opened Window Layout Manager.', severity: 'SYSTEM' }]);
      return;
    }

    if (lowerCmd === 'package' || lowerCmd === 'pkg' || lowerCmd === 'packages') {
      setShowPackageManager(true);
      setLog((prev) => [...prev, { text: 'Opened Package Manager.', severity: 'SYSTEM' }]);
      return;
    }

    if (lowerCmd === 'billing' || lowerCmd === 'subscription' || lowerCmd === 'sub') {
      setShowSubscriptionManager(true);
      setLog((prev) => [...prev, { text: 'Opened Subscription Management window.', severity: 'SYSTEM' }]);
      return;
    }

    const response = await CommandParser.execute(cmdStr);
    appendCommandResponse(response);
  };

  const handleKeyDown = (e: React.KeyboardEvent<HTMLInputElement>) => {
    if (e.key === 'Enter') {
      handleCommand();
    } else if (e.key === 'ArrowUp') {
      e.preventDefault();
      if (history.length > 0 && historyIndex < history.length - 1) {
        const nextIndex = historyIndex + 1;
        setHistoryIndex(nextIndex);
        setCommand(history[nextIndex]);
      }
    } else if (e.key === 'ArrowDown') {
      e.preventDefault();
      if (historyIndex > 0) {
        const prevIndex = historyIndex - 1;
        setHistoryIndex(prevIndex);
        setCommand(history[prevIndex]);
      } else if (historyIndex === 0) {
        setHistoryIndex(-1);
        setCommand('');
      }
    }
  };

  const handleLeaveGalaxy = async () => {
    if (isMacroRunning) MacroExecutor.stop('Left galaxy.');
    if (isScriptRunning) ScriptExecutor.stop('Left galaxy.');
    if (isJobRunning) EconomicJobRunner.stop('Left galaxy.');
    useAutomationStore.getState().cancelActiveExecution('Left galaxy.');
    useEventStore.getState().cancelActiveExecution('Left galaxy.');
    disarmAll();
    reset();
    await leaveGalaxy();
  };

  const consoleTitle = isRunning
    ? `Command Console [${activeType}: ${activeName}]`
    : armedScripts.length > 0
    ? `Command Console [EVENTS: ${armedScripts.length} ARMED]`
    : 'Command Console';

  return (
    <div className="swarm-desktop">
      <div className="swarm-desktop-toolbar">
        <div className="swarm-toolbar-left">
          <button
            type="button"
            className={`swarm-toolbar-sub-status ${isExpiringSoon ? 'warning' : ''}`}
            onClick={() => setShowSubscriptionManager(true)}
            title={subTooltip}
          >
            {subStatusText}
          </button>
        </div>
        <div className="swarm-toolbar-actions">
          <Win31Button type="button" onClick={() => setShowHelpManual(true)} title="Open user manual and command guide">
            Manual...
          </Win31Button>
          <Win31Button type="button" onClick={() => setShowScriptManager(true)} title="Open S.W.A.R.M. Workbench / Script Studio">
            Workbench...
          </Win31Button>
          <Win31Button type="button" onClick={() => setShowMacroManager(true)} title="Open Macro Manager">
            Macros...
          </Win31Button>
          <Win31Button
            type="button"
            onClick={() => setShowEventMonitor(true)}
            title="Open Event Monitor"
            style={{ fontWeight: armedScripts.length > 0 ? 'bold' : 'normal' }}
          >
            Events ({armedScripts.length})...
          </Win31Button>
          <Win31Button
            type="button"
            onClick={() => setShowNotificationCenter(true)}
            title="Open Notification Center"
            style={{
              fontWeight: unreadNoticesCount > 0 ? 'bold' : 'normal',
              color: unreadNoticesCount > 0 ? '#800000' : 'inherit',
            }}
          >
            Notices ({unreadNoticesCount})...
          </Win31Button>
          <Win31Button
            type="button"
            onClick={() => setShowLayoutManager(true)}
            title="Open Window Layout Manager to save, share, or import custom layouts"
          >
            Layout...
          </Win31Button>
          <Win31Button type="button" onClick={handleResetLayout} title="Restore the default window arrangement">
            Reset Layout
          </Win31Button>
          <Win31Button type="button" onClick={() => setShowPackageManager(true)} title="Open S.W.A.R.M. Package Manager">
            Packages...
          </Win31Button>
          <Win31Button
            type="button"
            onClick={() => setShowSubscriptionManager(true)}
            title="Manage S.W.A.R.M. subscription and billing"
            style={{
              fontWeight: isExpiringSoon ? 'bold' : 'normal',
              color: isExpiringSoon ? '#800000' : 'inherit',
            }}
          >
            Billing...
          </Win31Button>
        </div>
      </div>

      {/* USER MANUAL & HELP MODAL */}
      {showHelpManual && <HelpManual onClose={() => setShowHelpManual(false)} />}

      {/* SCRIPT MANAGER MODAL */}
      {showScriptManager && (
        <React.Suspense fallback={<div className="win31-loading">Loading Developer Studio...</div>}>
          <ScriptManager
            onClose={() => setShowScriptManager(false)}
            onOpenPackages={() => setShowPackageManager(true)}
            onRunScript={(name) => {
              setShowScriptManager(false);
              void CommandParser.execute(`script run ${name}`)
                .then(appendCommandResponse)
                .catch((error) => appendCommandResponse(`COMMAND FAILED: ${error instanceof Error ? error.message : String(error)}`));
            }}
          />
        </React.Suspense>
      )}

      {/* PACKAGE MANAGER MODAL */}
      {showPackageManager && (
        <React.Suspense fallback={<div className="win31-loading">Loading Package Manager...</div>}>
          <PackageManager onClose={() => setShowPackageManager(false)} />
        </React.Suspense>
      )}

      {/* MACRO MANAGER MODAL */}
      {showMacroManager && (
        <MacroManager
          onClose={() => setShowMacroManager(false)}
          onRunMacro={(name) => {
            setShowMacroManager(false);
            void CommandParser.execute(`run ${name}`)
              .then(appendCommandResponse)
              .catch((error) => appendCommandResponse(`COMMAND FAILED: ${error instanceof Error ? error.message : String(error)}`));
          }}
        />
      )}

      {/* EVENT MONITOR MODAL */}
      {showEventMonitor && <EventMonitor onClose={() => setShowEventMonitor(false)} />}

      {/* NOTIFICATION CENTER MODAL */}
      {showNotificationCenter && <NotificationCenter onClose={() => setShowNotificationCenter(false)} />}

      {/* LAYOUT MANAGER MODAL */}
      {showLayoutManager && (
        <LayoutManager
          layouts={layouts}
          userId={user?.userID}
          onClose={() => setShowLayoutManager(false)}
        />
      )}

      {/* SUBSCRIPTION MANAGEMENT MODAL */}
      {showSubscriptionManager && (
        <SubscriptionManagementDialog
          onClose={() => setShowSubscriptionManager(false)}
          onOpenPlanChooser={() => setShowPlanChooserModal(true)}
        />
      )}

      {/* PLAN CHOOSER MODAL */}
      {showPlanChooserModal && (
        <PlanChooserDialog
          onBack={() => setShowPlanChooserModal(false)}
        />
      )}

      {/* TOP-LEFT: SECTOR TELEMETRY */}
      <FloatingWindow
        id="sector"
        title="Sector Telemetry"
        layout={layouts.sector}
        active={activeWindow === 'sector'}
        onFocus={handleWindowFocus}
        onChange={updateWindow}
      >
        <div>
          <h3 style={{ margin: '0 0 8px 0' }}>Sector {sector?.sectorNumber ?? '???'} - {sector?.sectorName || ''}</h3>
          {error && <p role="alert" style={{ color: '#800000', fontWeight: 'bold', margin: '4px 0' }}>{error}</p>}
          <p style={{ margin: '4px 0' }}><strong>Warps:</strong> {sector?.warps?.map(w => w.sectorNumberTo).join(', ') || 'None'}</p>
          {sector?.navHaz ? (
            <p style={{ margin: '4px 0', color: '#800000' }}><strong>NavHaz:</strong> {sector.navHaz}%</p>
          ) : null}
          {sector?.territoryID ? (
            <p style={{ margin: '4px 0' }}><strong>Territory:</strong> #{sector.territoryID}</p>
          ) : null}

          {sector?.sectorItems && sector.sectorItems.length > 0 ? (
            <div style={{ marginTop: '8px' }}>
              <strong>Defenses & Items ({sector.sectorItems.length}):</strong>
              <ul style={{ margin: '4px 0', paddingLeft: '20px' }}>
                {sector.sectorItems.map((item, idx) => (
                  <li key={idx} style={{ margin: '2px 0' }}>
                    {formatSectorItem(item)}
                  </li>
                ))}
              </ul>
            </div>
          ) : (
            <p style={{ margin: '4px 0' }}><strong>Items:</strong> None</p>
          )}
        </div>
      </FloatingWindow>

      {/* TOP-CENTER: COMMAND CONSOLE */}
      <FloatingWindow
        id="console"
        title={consoleTitle}
        layout={layouts.console}
        active={activeWindow === 'console'}
        onFocus={handleWindowFocus}
        onChange={updateWindow}
      >
        <div className="win31-log" style={{ marginBottom: '8px' }}>
          {log.map((entry, i) => {
            const style = severityColor(entry.severity);
            return (
              <div key={i} style={{ whiteSpace: 'pre-wrap', color: style.color, fontWeight: style.fontWeight }}>
                {entry.text}
              </div>
            );
          })}
          <div ref={logEndRef} />
        </div>
        
        <div style={{ display: 'flex', gap: '5px', flexShrink: 0 }}>
          <input 
            className="win31-input" 
            value={command}
            onChange={e => setCommand(e.target.value)}
            onKeyDown={handleKeyDown}
            placeholder={isRunning ? `${activeType} running... (type 'stop' to cancel)` : "Enter command..."}
            style={{ flexGrow: 1 }}
            autoFocus
          />
          <Win31Button type="button" onClick={handleCommand}>Execute</Win31Button>
          {isScriptRunning && (
            <Win31Button
              type="button"
              onClick={() => {
                if (ScriptExecutor.isRunning()) {
                  ScriptExecutor.stop('User clicked stop.');
                } else {
                  useAutomationStore.getState().cancelActiveExecution('User clicked stop.');
                }
              }}
              style={{ backgroundColor: '#ffdddd', color: '#800000', fontWeight: 'bold' }}
            >
              STOP SCRIPT
            </Win31Button>
          )}
          {isMacroRunning && (
            <Win31Button
              type="button"
              onClick={() => MacroExecutor.stop('User clicked stop.')}
              style={{ backgroundColor: '#ffdddd', color: '#800000', fontWeight: 'bold' }}
            >
              STOP MACRO
            </Win31Button>
          )}
          {isEventRunning && (
            <Win31Button
              type="button"
              onClick={() => useEventStore.getState().cancelActiveExecution('User clicked stop.')}
              style={{ backgroundColor: '#ffdddd', color: '#800000', fontWeight: 'bold' }}
            >
              STOP EVENT
            </Win31Button>
          )}
          {isJobRunning && (
            <Win31Button
              type="button"
              onClick={() => {
                EconomicJobRunner.stop('User clicked stop.');
                useAutomationStore.getState().cancelActiveExecution('User clicked stop.');
              }}
              style={{ backgroundColor: '#ffdddd', color: '#800000', fontWeight: 'bold' }}
            >
              STOP TRADE
            </Win31Button>
          )}
          {armedScripts.length > 0 && (
            <Win31Button
              type="button"
              onClick={disarmAll}
              style={{ backgroundColor: '#ffeeee', color: '#800000' }}
              title="Disarm all active event scripts"
            >
              DISARM ALL
            </Win31Button>
          )}
          <Win31Button type="button" onClick={() => setShowEventMonitor(true)}>
            Events...
          </Win31Button>
          <Win31Button type="button" onClick={() => setShowScriptManager(true)}>
            Scripts...
          </Win31Button>
          <Win31Button type="button" onClick={() => setShowMacroManager(true)}>
            Macros...
          </Win31Button>
        </div>
      </FloatingWindow>

      {/* TOP-RIGHT: SHIP STATUS */}
      <FloatingWindow
        id="ship"
        title="Ship Status"
        layout={layouts.ship}
        active={activeWindow === 'ship'}
        onFocus={handleWindowFocus}
        onChange={updateWindow}
      >
        <p style={{ margin: '2px 0' }}><strong>Commander:</strong> {player?.playerName}</p>
        <p style={{ margin: '2px 0' }}><strong>Bank:</strong> {player?.bankCredits?.toLocaleString() ?? 0}</p>
        <p style={{ margin: '2px 0' }}><strong>Turns:</strong> {player?.turnsLeft?.toLocaleString() ?? 0}</p>
        <hr style={{ margin: '8px 0' }}/>
        {player?.ships && player.currentShipID && player.ships[player.currentShipID] ? (
          <div>
            <p style={{ margin: '2px 0' }}><strong>Ship:</strong> {player.ships[player.currentShipID].shipName}</p>
            <p style={{ margin: '2px 0' }}><strong>Cash:</strong> {player.ships[player.currentShipID].credits?.toLocaleString() ?? 0}</p>
            <p style={{ margin: '2px 0' }}>F: {player.ships[player.currentShipID].fighters?.toLocaleString() ?? 0} | S: {player.ships[player.currentShipID].shields?.toLocaleString() ?? 0}</p>
            <p style={{ margin: '2px 0' }}>Cargo: F:{player.ships[player.currentShipID].fuelHolds?.toLocaleString() ?? 0} O:{player.ships[player.currentShipID].organicsHolds?.toLocaleString() ?? 0} E:{player.ships[player.currentShipID].equipmentHolds?.toLocaleString() ?? 0}</p>
          </div>
        ) : <p style={{ margin: '2px 0' }}>No active ship.</p>}
        
        <div style={{ marginTop: 'auto', paddingTop: '8px', display: 'flex', gap: '6px', flexWrap: 'wrap' }}>
          <Win31Button type="button" onClick={() => setShowHelpManual(true)}>Manual</Win31Button>
          <Win31Button type="button" onClick={() => setShowScriptManager(true)}>Scripts</Win31Button>
          <Win31Button type="button" onClick={() => setShowMacroManager(true)}>Macros</Win31Button>
          <Win31Button type="button" onClick={() => { void handleLeaveGalaxy(); }}>Leave Galaxy</Win31Button>
        </div>
      </FloatingWindow>

      {/* BOTTOM-LEFT: PORT & PLANETS */}
      <FloatingWindow
        id="port"
        title="Port & Planets"
        layout={layouts.port}
        active={activeWindow === 'port'}
        onFocus={handleWindowFocus}
        onChange={updateWindow}
      >
        {sector?.port ? (
          <div>
            <strong>Port: Class {sector.port.portClassification} — {sector.port.portName}</strong>
            {sector.port.owningPlayerName ? (
              <div style={{ fontSize: '11px', color: '#444' }}>Owner: {sector.port.owningPlayerName}</div>
            ) : null}
            <p style={{ margin: '4px 0 0 0' }}>F: {sector.port.fuelOnPort?.toLocaleString() ?? 0} / O: {sector.port.organicsOnPort?.toLocaleString() ?? 0} / E: {sector.port.equipmentOnPort?.toLocaleString() ?? 0}</p>
          </div>
        ) : <p style={{ margin: 0 }}>No port.</p>}
        <hr style={{ margin: '8px 0' }}/>
        {sector?.planets && sector.planets.length > 0 ? (
          <div>
            <strong>Planets ({sector.planets.length}):</strong>
            <ul style={{ margin: '5px 0', paddingLeft: '20px' }}>
              {sector.planets.map(p => {
                const owner = p.owningCorporationName ? `(Corp: ${p.owningCorporationName})` : p.owningPlayerName ? `(${p.owningPlayerName})` : '';
                return (
                  <li key={p.planetID} style={{ margin: '2px 0' }}>
                    {p.planetName} (Class {p.planetClassKey || 'M'}) {owner}
                  </li>
                );
              })}
            </ul>
          </div>
        ) : <p style={{ margin: 0 }}>No planets.</p>}
      </FloatingWindow>

      {/* BOTTOM-CENTER: EVENT LOG */}
      <FloatingWindow
        id="events"
        title="Event Log"
        layout={layouts.events}
        active={activeWindow === 'events'}
        onFocus={handleWindowFocus}
        onChange={updateWindow}
      >
        <div className="win31-log" style={{ height: '100%', margin: 0 }}>
          {events.map((e) => (
            <div key={e.id}>
              <span style={{ color: '#00ffff' }}>[{e.time}]</span>{' '}
              <span style={{ color: '#ffffff' }}>{e.message}</span>
            </div>
          ))}
          {events.length === 0 && <div style={{ color: '#808080', fontStyle: 'italic' }}>Listening for signals...</div>}
        </div>
      </FloatingWindow>

      {/* BOTTOM-RIGHT: CONTACTS & COMMS */}
      <FloatingWindow
        id="contacts"
        title="Contacts & Comms"
        layout={layouts.contacts}
        active={activeWindow === 'contacts'}
        onFocus={handleWindowFocus}
        onChange={updateWindow}
      >
        <strong>Ships in Sector:</strong>
        {sector?.ships && sector.ships.length > 0 ? (
          <ul style={{ margin: '5px 0', paddingLeft: '20px' }}>
            {sector.ships.map(s => <li key={s.shipID}>{s.shipName}</li>)}
          </ul>
        ) : <p style={{ margin: '4px 0' }}>None.</p>}
        <hr style={{ margin: '8px 0' }}/>
        <p style={{ margin: 0 }}><strong>Mail:</strong> 0 unread (placeholder)</p>
      </FloatingWindow>
    </div>
  );
}
