import { EVENT_POLICY_REGISTRY, EventDefinition } from '../../events/EventPolicy';

interface EventContextPaneProps {
  eventName?: string;
  simulatedPayload?: Record<string, any>;
}

export function EventContextPane({ eventName, simulatedPayload }: EventContextPaneProps) {
  const eventDef: EventDefinition | undefined = eventName ? EVENT_POLICY_REGISTRY[eventName] : undefined;

  return (
    <div
      style={{
        height: '100%',
        overflowY: 'auto',
        fontFamily: '"MS Sans Serif", monospace',
        fontSize: '11px',
        backgroundColor: '#ffffff',
        color: '#000000',
        padding: '4px',
      }}
    >
      <div style={{ paddingBottom: '4px', borderBottom: '1px solid #c0c0c0', color: '#666666' }}>
        Event Context & Policy Policy Banner
      </div>

      {!eventName ? (
        <div style={{ padding: '12px', color: '#808080', textAlign: 'center', fontStyle: 'italic' }}>
          No event handler active. Select an event script or execute an event simulation to inspect payload.
        </div>
      ) : (
        <div style={{ display: 'flex', flexDirection: 'column', gap: '6px', marginTop: '6px' }}>
          {/* Policy Banner */}
          <div
            style={{
              padding: '6px 8px',
              backgroundColor: eventDef?.capability === 'AUTOMATION' ? '#e6f7e6' : '#fff3e6',
              border: `1px solid ${eventDef?.capability === 'AUTOMATION' ? '#2e7d32' : '#e65100'}`,
              borderRadius: '2px',
            }}
          >
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
              <span style={{ fontWeight: 'bold', fontSize: '12px' }}>⚡ on {eventName}</span>
              <span
                style={{
                  fontWeight: 'bold',
                  fontSize: '10px',
                  padding: '1px 6px',
                  backgroundColor: eventDef?.capability === 'AUTOMATION' ? '#2e7d32' : '#e65100',
                  color: '#ffffff',
                  borderRadius: '2px',
                }}
              >
                {eventDef?.capability ?? 'UNKNOWN'}
              </span>
            </div>
            <div style={{ fontSize: '11px', color: '#444444', marginTop: '2px' }}>
              {eventDef?.description}
            </div>
            <div style={{ fontSize: '10px', color: '#666666', marginTop: '4px' }}>
              Min Cooldown: {eventDef?.minimumCooldownMs ?? 1000}ms | Stale After: {eventDef?.staleAfterMs ?? 15000}ms
            </div>
          </div>

          {/* Payload Fields */}
          <div>
            <span style={{ fontWeight: 'bold', fontSize: '11px' }}>Available Event Context Properties:</span>
            {simulatedPayload && Object.keys(simulatedPayload).length > 0 ? (
              <table style={{ width: '100%', borderCollapse: 'collapse', marginTop: '4px' }}>
                <thead>
                  <tr style={{ backgroundColor: '#f0f0f0', textAlign: 'left', borderBottom: '1px solid #808080' }}>
                    <th style={{ padding: '2px 6px' }}>Property (`event.&lt;prop&gt;`)</th>
                    <th style={{ padding: '2px 6px' }}>Value</th>
                  </tr>
                </thead>
                <tbody>
                  {Object.entries(simulatedPayload).map(([k, v]) => (
                    <tr key={k} style={{ borderBottom: '1px dotted #e0e0e0' }}>
                      <td style={{ padding: '2px 6px', fontWeight: 'bold', color: '#000080' }}>event.{k}</td>
                      <td style={{ padding: '2px 6px' }}>{JSON.stringify(v)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            ) : (
              <div style={{ padding: '6px', color: '#666666', fontStyle: 'italic', fontSize: '10px' }}>
                Standard event context properties (e.g. event.sector, event.ship, event.attacker, event.message).
              </div>
            )}
          </div>
        </div>
      )}
    </div>
  );
}
