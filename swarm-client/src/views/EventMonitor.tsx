import { useState } from 'react';
import { DialogWindow } from '../components/DialogWindow';
import { useEventStore } from '../state/useEventStore';
import { useNotificationStore } from '../state/useNotificationStore';
import { EVENT_RUNTIME_LIMITS } from '../events/EventPolicy';
import { EventLogEntry } from '../events/EventTypes';

interface EventMonitorProps {
  onClose: () => void;
}

type TabType = 'events' | 'armed' | 'notifications' | 'limits';

export function EventMonitor({
  onClose,
}: EventMonitorProps) {
  const [activeTab, setActiveTab] = useState<TabType>('events');
  const [selectedEvent, setSelectedEvent] = useState<EventLogEntry | null>(null);
  const [filterText, setFilterText] = useState('');

  const eventLogs = useEventStore((state) => state.eventLogs);
  const armedHandlers = useEventStore((state) => state.armedHandlers);
  const armedScripts = useEventStore((state) => state.armedScripts);
  const isPaused = useEventStore((state) => state.isPaused);
  const sessionMutationCount = useEventStore((state) => state.sessionMutationCount);
  const isAutomationDisarmed = useEventStore((state) => state.isAutomationDisarmed);
  const setPaused = useEventStore((state) => state.setPaused);
  const clearEventLogs = useEventStore((state) => state.clearEventLogs);
  const disarmAll = useEventStore((state) => state.disarmAll);
  const disarmScript = useEventStore((state) => state.disarmScript);

  const notifications = useNotificationStore((state) => state.notifications);

  const filteredLogs = eventLogs.filter((log) => {
    if (!filterText) return true;
    const q = filterText.toLowerCase();
    return (
      log.type.toLowerCase().includes(q) ||
      log.source.toLowerCase().includes(q) ||
      (log.handler && log.handler.toLowerCase().includes(q)) ||
      (log.suppressionReason && log.suppressionReason.toLowerCase().includes(q)) ||
      log.status.toLowerCase().includes(q)
    );
  });

  const handlerList = Object.values(armedHandlers);

  return (
    <DialogWindow
      title="S.W.A.R.M. Event Monitor"
      onClose={onClose}
      initialWidth={680}
      initialHeight={480}
      minWidth={460}
      minHeight={320}
    >
      <div style={{ display: 'flex', flexDirection: 'column', height: '100%', gap: '8px' }}>
        {/* Tab Headers */}
        <div style={{ display: 'flex', gap: '4px', borderBottom: '2px solid #808080', paddingBottom: '4px' }}>
          <button
            type="button"
            className={`win31-button ${activeTab === 'events' ? 'active' : ''}`}
            onClick={() => setActiveTab('events')}
            style={{ fontWeight: activeTab === 'events' ? 'bold' : 'normal', padding: '2px 8px' }}
          >
            Live Events ({eventLogs.length})
          </button>
          <button
            type="button"
            className={`win31-button ${activeTab === 'armed' ? 'active' : ''}`}
            onClick={() => setActiveTab('armed')}
            style={{ fontWeight: activeTab === 'armed' ? 'bold' : 'normal', padding: '2px 8px' }}
          >
            Armed Scripts ({armedScripts.length})
          </button>
          <button
            type="button"
            className={`win31-button ${activeTab === 'notifications' ? 'active' : ''}`}
            onClick={() => setActiveTab('notifications')}
            style={{ fontWeight: activeTab === 'notifications' ? 'bold' : 'normal', padding: '2px 8px' }}
          >
            Notifications ({notifications.length})
          </button>
          <button
            type="button"
            className={`win31-button ${activeTab === 'limits' ? 'active' : ''}`}
            onClick={() => setActiveTab('limits')}
            style={{ fontWeight: activeTab === 'limits' ? 'bold' : 'normal', padding: '2px 8px' }}
          >
            Limits & Budgets
          </button>
        </div>

        {/* Tab Content */}
        <div style={{ flex: 1, overflow: 'hidden', display: 'flex', flexDirection: 'column' }}>
          {activeTab === 'events' && (
            <div style={{ display: 'flex', flexDirection: 'column', height: '100%', gap: '6px' }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                <input
                  type="text"
                  placeholder="Filter events..."
                  value={filterText}
                  onChange={(e) => setFilterText(e.target.value)}
                  style={{ width: '220px', padding: '2px 4px', fontSize: '12px' }}
                />
                <span style={{ fontSize: '11px', color: isPaused ? '#cc0000' : '#008000', fontWeight: 'bold' }}>
                  {isPaused ? '● PAUSED' : '● ACTIVE MONITORING'}
                </span>
              </div>

              <div
                style={{
                  flex: 1,
                  overflowY: 'auto',
                  background: '#fff',
                  border: '1px solid #808080',
                  fontSize: '11px',
                  fontFamily: 'monospace',
                }}
              >
                {filteredLogs.length === 0 ? (
                  <div style={{ padding: '12px', color: '#666', textAlign: 'center' }}>
                    No events recorded in current session.
                  </div>
                ) : (
                  <table style={{ width: '100%', borderCollapse: 'collapse' }}>
                    <thead>
                      <tr style={{ background: '#c0c0c0', borderBottom: '1px solid #808080', textAlign: 'left' }}>
                        <th style={{ padding: '2px 4px' }}>Time</th>
                        <th style={{ padding: '2px 4px' }}>Event</th>
                        <th style={{ padding: '2px 4px' }}>Source</th>
                        <th style={{ padding: '2px 4px' }}>Handler</th>
                        <th style={{ padding: '2px 4px' }}>Status</th>
                      </tr>
                    </thead>
                    <tbody>
                      {filteredLogs.map((log, index) => (
                        <tr
                          key={`${log.id}:${log.handler || 'event'}:${index}`}
                          onDoubleClick={() => setSelectedEvent(log)}
                          style={{
                            cursor: 'pointer',
                            borderBottom: '1px solid #eee',
                            backgroundColor:
                              log.status === 'FAILED'
                                ? '#ffe6e6'
                                : log.status === 'SUPPRESSED'
                                ? '#fff9e6'
                                : 'transparent',
                          }}
                          title="Double-click to inspect sanitized event context"
                        >
                          <td style={{ padding: '2px 4px', whiteSpace: 'nowrap' }}>
                            {new Date(log.timestamp).toLocaleTimeString()}
                          </td>
                          <td style={{ padding: '2px 4px', fontWeight: 'bold' }}>{log.type}</td>
                          <td style={{ padding: '2px 4px' }}>{log.source}</td>
                          <td style={{ padding: '2px 4px' }}>{log.handler || '-'}</td>
                          <td style={{ padding: '2px 4px' }}>
                            <span
                              style={{
                                color:
                                  log.status === 'EXECUTED'
                                    ? '#008000'
                                    : log.status === 'SUPPRESSED'
                                    ? '#b38600'
                                    : log.status === 'FAILED'
                                    ? '#cc0000'
                                    : '#666',
                              }}
                            >
                              {log.status}
                              {log.suppressionReason ? ` (${log.suppressionReason})` : ''}
                            </span>
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                )}
              </div>
              <div style={{ fontSize: '10px', color: '#666' }}>
                Tip: Double-click any event row to inspect its sanitized payload.
              </div>
            </div>
          )}

          {activeTab === 'armed' && (
            <div style={{ display: 'flex', flexDirection: 'column', height: '100%', gap: '6px' }}>
              <div
                style={{
                  flex: 1,
                  overflowY: 'auto',
                  background: '#fff',
                  border: '1px solid #808080',
                  fontSize: '11px',
                }}
              >
                {handlerList.length === 0 ? (
                  <div style={{ padding: '16px', textAlign: 'center', color: '#666' }}>
                    No event scripts are armed. Use <code>script arm &lt;name&gt;</code> or Script Manager to arm handlers.
                  </div>
                ) : (
                  <table style={{ width: '100%', borderCollapse: 'collapse' }}>
                    <thead>
                      <tr style={{ background: '#c0c0c0', borderBottom: '1px solid #808080', textAlign: 'left' }}>
                        <th style={{ padding: '3px 6px' }}>Script</th>
                        <th style={{ padding: '3px 6px' }}>Event</th>
                        <th style={{ padding: '3px 6px' }}>Capability</th>
                        <th style={{ padding: '3px 6px' }}>Cooldown</th>
                        <th style={{ padding: '3px 6px', textAlign: 'right' }}>Actions</th>
                      </tr>
                    </thead>
                    <tbody>
                      {handlerList.map((h) => (
                        <tr key={h.handlerId} style={{ borderBottom: '1px solid #eee' }}>
                          <td style={{ padding: '3px 6px', fontWeight: 'bold' }}>{h.scriptName}</td>
                          <td style={{ padding: '3px 6px', fontFamily: 'monospace' }}>{h.eventName}</td>
                          <td style={{ padding: '3px 6px' }}>
                            <span
                              style={{
                                padding: '1px 4px',
                                fontSize: '10px',
                                background: h.capability === 'AUTOMATION' ? '#e6f2ff' : '#e6ffe6',
                                color: h.capability === 'AUTOMATION' ? '#004080' : '#006600',
                                border: '1px solid',
                                borderRadius: '2px',
                              }}
                            >
                              {h.capability}
                            </span>
                          </td>
                          <td style={{ padding: '3px 6px' }}>{h.cooldownMs / 1000}s</td>
                          <td style={{ padding: '3px 6px', textAlign: 'right' }}>
                            <button
                              type="button"
                              className="win31-button"
                              style={{ fontSize: '10px', padding: '1px 6px' }}
                              onClick={() => disarmScript(h.scriptName)}
                            >
                              Disarm
                            </button>
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                )}
              </div>
            </div>
          )}

          {activeTab === 'notifications' && (
            <div style={{ display: 'flex', flexDirection: 'column', height: '100%', gap: '6px' }}>
              <div
                style={{
                  flex: 1,
                  overflowY: 'auto',
                  background: '#fff',
                  border: '1px solid #808080',
                  fontSize: '11px',
                }}
              >
                {notifications.length === 0 ? (
                  <div style={{ padding: '16px', textAlign: 'center', color: '#666' }}>
                    No notifications recorded.
                  </div>
                ) : (
                  <div style={{ display: 'flex', flexDirection: 'column', gap: '4px', padding: '4px' }}>
                    {notifications.slice(0, 50).map((n) => (
                      <div
                        key={n.id}
                        style={{
                          padding: '4px 6px',
                          border: '1px solid #ccc',
                          background:
                            n.severity === 'critical'
                              ? '#ffe6e6'
                              : n.severity === 'warning'
                              ? '#fff9e6'
                              : '#f9f9f9',
                          fontSize: '11px',
                        }}
                      >
                        <div style={{ display: 'flex', justifyContent: 'space-between', fontWeight: 'bold' }}>
                          <span style={{ textTransform: 'uppercase' }}>[{n.severity}] {n.source || 'SWARM'}</span>
                          <span style={{ fontSize: '10px', color: '#666' }}>
                            {new Date(n.timestamp).toLocaleTimeString()}
                          </span>
                        </div>
                        <div style={{ marginTop: '2px' }}>{n.message}</div>
                      </div>
                    ))}
                  </div>
                )}
              </div>
            </div>
          )}

          {activeTab === 'limits' && (
            <div
              style={{
                flex: 1,
                overflowY: 'auto',
                background: '#fff',
                border: '1px solid #808080',
                padding: '10px',
                fontSize: '12px',
              }}
            >
              <div style={{ fontWeight: 'bold', borderBottom: '1px solid #ccc', paddingBottom: '4px', marginBottom: '8px' }}>
                Session Mutation Budget
              </div>
              <div style={{ marginBottom: '6px' }}>
                Event Mutations Used: <strong>{sessionMutationCount}</strong> / {EVENT_RUNTIME_LIMITS.maxSessionMutations}
              </div>
              {isAutomationDisarmed && (
                <div
                  style={{
                    padding: '6px 8px',
                    background: '#ffe6e6',
                    border: '1px solid #cc0000',
                    color: '#cc0000',
                    fontWeight: 'bold',
                    marginBottom: '8px',
                  }}
                >
                  EVENT AUTOMATION DISARMED: Session mutation limit reached. Rearm scripts to reset budget.
                </div>
              )}

              <div style={{ fontWeight: 'bold', borderBottom: '1px solid #ccc', paddingBottom: '4px', margin: '12px 0 6px 0' }}>
                Event Runtime Limits (Per Handler Invocation)
              </div>
              <ul style={{ margin: '4px 0', paddingLeft: '20px', lineHeight: '18px' }}>
                <li>Maximum statements: {EVENT_RUNTIME_LIMITS.maxStatements}</li>
                <li>Maximum loop iterations: {EVENT_RUNTIME_LIMITS.maxLoopIterations}</li>
                <li>Maximum gameplay mutations: {EVENT_RUNTIME_LIMITS.maxMutations}</li>
                <li>Maximum runtime: {EVENT_RUNTIME_LIMITS.maxRuntimeMs / 1000}s</li>
                <li>Maximum sleep: {EVENT_RUNTIME_LIMITS.maxSleepMs / 1000}s</li>
                <li>Minimum mutation pacing: {EVENT_RUNTIME_LIMITS.minMutationPacingMs}ms</li>
                <li>Maximum nesting depth: {EVENT_RUNTIME_LIMITS.maxNestingDepth}</li>
                <li>Max handler invocations / min: {EVENT_RUNTIME_LIMITS.maxHandlerInvocationsPerMinute}</li>
                <li>Max automation invocations / min: {EVENT_RUNTIME_LIMITS.maxAutomationInvocationsPerMinute}</li>
              </ul>
            </div>
          )}
        </div>

        {/* Footer Actions */}
        <div style={{ display: 'flex', justifyContent: 'space-between', borderTop: '1px solid #808080', paddingTop: '6px' }}>
          <div style={{ display: 'flex', gap: '6px' }}>
            <button
              type="button"
              className="win31-button"
              onClick={() => setPaused(!isPaused)}
              style={{ minWidth: '80px' }}
            >
              {isPaused ? 'Resume' : 'Pause'}
            </button>
            <button
              type="button"
              className="win31-button"
              onClick={clearEventLogs}
            >
              Clear Logs
            </button>
            <button
              type="button"
              className="win31-button"
              onClick={disarmAll}
              disabled={armedScripts.length === 0}
            >
              Disarm All
            </button>
          </div>
          <button type="button" className="win31-button" onClick={onClose} style={{ minWidth: '60px' }}>
            Close
          </button>
        </div>
      </div>

      {/* Event Inspector Modal */}
      {selectedEvent && (
        <div
          style={{
            position: 'absolute',
            top: '30px',
            left: '30px',
            right: '30px',
            bottom: '30px',
            background: '#c0c0c0',
            border: '2px outset #ffffff',
            boxShadow: '4px 4px 10px rgba(0,0,0,0.5)',
            display: 'flex',
            flexDirection: 'column',
            padding: '8px',
            zIndex: 100,
          }}
        >
          <div style={{ fontWeight: 'bold', borderBottom: '1px solid #808080', paddingBottom: '4px', marginBottom: '6px' }}>
            Event Inspector: {selectedEvent.type}
          </div>
          <div
            style={{
              flex: 1,
              background: '#fff',
              border: '1px solid #808080',
              padding: '8px',
              fontFamily: 'monospace',
              fontSize: '11px',
              overflowY: 'auto',
              whiteSpace: 'pre-wrap',
            }}
          >
            {JSON.stringify(
              {
                id: selectedEvent.id,
                timestamp: new Date(selectedEvent.timestamp).toISOString(),
                type: selectedEvent.type,
                source: selectedEvent.source,
                status: selectedEvent.status,
                suppressionReason: selectedEvent.suppressionReason || null,
                handler: selectedEvent.handler || null,
                context: selectedEvent.contextDetails || {},
              },
              null,
              2
            )}
          </div>
          <div style={{ display: 'flex', justifyContent: 'flex-end', marginTop: '6px' }}>
            <button
              type="button"
              className="win31-button"
              onClick={() => setSelectedEvent(null)}
              style={{ minWidth: '60px' }}
            >
              Close
            </button>
          </div>
        </div>
      )}
    </DialogWindow>
  );
}
