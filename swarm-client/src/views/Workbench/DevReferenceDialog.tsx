import { useState } from 'react';
import { DialogWindow } from '../../components/DialogWindow';
import { EVENT_POLICY_REGISTRY } from '../../events/EventPolicy';
import { COMMAND_DEFINITIONS } from '../../parser/commandRegistry';

interface DevReferenceDialogProps {
  onClose: () => void;
}

type RefTab = 'syntax' | 'builtins' | 'commands' | 'events' | 'limits';

export function DevReferenceDialog({ onClose }: DevReferenceDialogProps) {
  const [activeTab, setActiveTab] = useState<RefTab>('syntax');
  const [searchQuery, setSearchQuery] = useState('');

  const builtinsList = [
    { name: 'turns()', desc: 'Current commander turn count.', example: 'let t = turns()' },
    { name: 'credits()', desc: 'Commander bank credits balance.', example: 'let cr = credits()' },
    { name: 'bankCredits()', desc: 'Alias for credits().', example: 'let cr = bankCredits()' },
    { name: 'cash()', desc: 'Ship cash held on current vessel.', example: 'let shipCr = cash()' },
    { name: 'shipCash()', desc: 'Alias for cash().', example: 'let shipCr = shipCash()' },
    { name: 'sector()', desc: 'Current sector number.', example: 'let s = sector()' },
    { name: 'warps()', desc: 'List of adjacent sector numbers.', example: 'for s in warps() { print s }' },
    { name: 'freeHolds()', desc: 'Available empty cargo holds on vessel.', example: 'let empty = freeHolds()' },
    { name: 'totalHolds()', desc: 'Total cargo capacity of active vessel.', example: 'let cap = totalHolds()' },
    { name: 'cargo(commodity)', desc: 'Current quantity of commodity (fuel, organics, equipment).', example: 'let f = cargo("fuel")' },
    { name: 'port()', desc: 'Current sector port telemetry or null.', example: 'let p = port()' },
    { name: 'planet()', desc: 'Current sector planet telemetry or null.', example: 'let pl = planet()' },
    { name: 'ship()', desc: 'Active vessel status and loadout details.', example: 'let sh = ship()' },
    { name: 'ships()', desc: 'Array of all player-owned ships.', example: 'let fleet = ships()' },
    { name: 'shortestPath(dest)', desc: 'Calculates warp route array to target sector.', example: 'let path = shortestPath(42)' },
  ];

  const filteredBuiltins = builtinsList.filter((b) =>
    b.name.toLowerCase().includes(searchQuery.toLowerCase()) ||
    b.desc.toLowerCase().includes(searchQuery.toLowerCase()),
  );

  const filteredCommands = Object.values(COMMAND_DEFINITIONS).filter((cmd) =>
    cmd.name.toLowerCase().includes(searchQuery.toLowerCase()) ||
    cmd.description.toLowerCase().includes(searchQuery.toLowerCase()),
  );

  const filteredEvents = Object.values(EVENT_POLICY_REGISTRY).filter((ev) =>
    ev.name.toLowerCase().includes(searchQuery.toLowerCase()) ||
    ev.description.toLowerCase().includes(searchQuery.toLowerCase()),
  );

  return (
    <DialogWindow
      title="S.W.A.R.M. Developer Reference Manual"
      onClose={onClose}
      initialWidth={760}
      initialHeight={520}
      minWidth={520}
      minHeight={340}
    >
      <div style={{ display: 'flex', flexDirection: 'column', height: '100%', gap: '6px' }}>
        {/* Header Tabs & Search */}
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', borderBottom: '2px solid #808080', paddingBottom: '4px' }}>
          <div style={{ display: 'flex', gap: '2px' }}>
            <button
              type="button"
              className={`win31-button ${activeTab === 'syntax' ? 'active' : ''}`}
              onClick={() => setActiveTab('syntax')}
              style={{ fontWeight: activeTab === 'syntax' ? 'bold' : 'normal', padding: '2px 6px', fontSize: '11px' }}
            >
              Syntax & Scope
            </button>
            <button
              type="button"
              className={`win31-button ${activeTab === 'builtins' ? 'active' : ''}`}
              onClick={() => setActiveTab('builtins')}
              style={{ fontWeight: activeTab === 'builtins' ? 'bold' : 'normal', padding: '2px 6px', fontSize: '11px' }}
            >
              Built-ins ({builtinsList.length})
            </button>
            <button
              type="button"
              className={`win31-button ${activeTab === 'commands' ? 'active' : ''}`}
              onClick={() => setActiveTab('commands')}
              style={{ fontWeight: activeTab === 'commands' ? 'bold' : 'normal', padding: '2px 6px', fontSize: '11px' }}
            >
              Commands ({Object.keys(COMMAND_DEFINITIONS).length})
            </button>
            <button
              type="button"
              className={`win31-button ${activeTab === 'events' ? 'active' : ''}`}
              onClick={() => setActiveTab('events')}
              style={{ fontWeight: activeTab === 'events' ? 'bold' : 'normal', padding: '2px 6px', fontSize: '11px' }}
            >
              Events (24)
            </button>
            <button
              type="button"
              className={`win31-button ${activeTab === 'limits' ? 'active' : ''}`}
              onClick={() => setActiveTab('limits')}
              style={{ fontWeight: activeTab === 'limits' ? 'bold' : 'normal', padding: '2px 6px', fontSize: '11px' }}
            >
              Safety Limits
            </button>
          </div>

          <input
            type="text"
            className="win31-input"
            placeholder="Search reference..."
            value={searchQuery}
            onChange={(e) => setSearchQuery(e.target.value)}
            style={{ width: '160px', fontSize: '11px', padding: '1px 4px' }}
          />
        </div>

        {/* Content Pane */}
        <div style={{ flex: 1, overflowY: 'auto', backgroundColor: '#ffffff', border: '1px solid #808080', padding: '8px' }}>
          {activeTab === 'syntax' && (
            <div style={{ display: 'flex', flexDirection: 'column', gap: '8px', fontSize: '12px' }}>
              <div style={{ fontWeight: 'bold', color: '#000080', fontSize: '13px' }}>
                .swarm Language Syntax & Function Scoping Rules
              </div>
              <p style={{ margin: 0 }}>
                The <code>.swarm</code> DSL is safe, deterministic, and sandboxed with zero direct access to browser globals.
              </p>

              <div style={{ backgroundColor: '#f5f5f5', padding: '6px', border: '1px solid #d0d0d0' }}>
                <div style={{ fontWeight: 'bold' }}>1. Function Declarations & Local Scoping</div>
                <pre style={{ margin: '4px 0', fontFamily: 'Courier New', backgroundColor: '#000000', color: '#00ff66', padding: '4px' }}>
{`function calculateProfit(cost, price) {
  let margin = price - cost
  return margin
}`}
                </pre>
                <div style={{ fontSize: '11px', color: '#555555' }}>
                  • Variables assigned inside functions are function-local.<br />
                  • Recursion (direct or indirect cycle) is strictly prohibited and rejected during pre-flight validation.
                </div>
              </div>

              <div style={{ backgroundColor: '#f5f5f5', padding: '6px', border: '1px solid #d0d0d0' }}>
                <div style={{ fontWeight: 'bold' }}>2. Top-Level Module Imports</div>
                <pre style={{ margin: '4px 0', fontFamily: 'Courier New', backgroundColor: '#000000', color: '#00ff66', padding: '4px' }}>
{`import "trade-utils"
import "nav-utils"`}
                </pre>
                <div style={{ fontSize: '11px', color: '#555555' }}>
                  • <code>import</code> statements must be declared at the top level of scripts and modules.<br />
                  • Module functions inherit the execution context and permissions of their caller.
                </div>
              </div>
            </div>
          )}

          {activeTab === 'builtins' && (
            <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: '11px' }}>
              <thead>
                <tr style={{ backgroundColor: '#f0f0f0', textAlign: 'left', borderBottom: '1px solid #808080' }}>
                  <th style={{ padding: '4px 6px', width: '25%' }}>Function</th>
                  <th style={{ padding: '4px 6px', width: '45%' }}>Description</th>
                  <th style={{ padding: '4px 6px', width: '30%' }}>Example</th>
                </tr>
              </thead>
              <tbody>
                {filteredBuiltins.map((b) => (
                  <tr key={b.name} style={{ borderBottom: '1px dotted #e0e0e0' }}>
                    <td style={{ padding: '4px 6px', fontWeight: 'bold', color: '#000080', fontFamily: 'Courier New' }}>
                      {b.name}
                    </td>
                    <td style={{ padding: '4px 6px' }}>{b.desc}</td>
                    <td style={{ padding: '4px 6px', fontFamily: 'Courier New', color: '#006600' }}>
                      {b.example}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}

          {activeTab === 'commands' && (
            <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: '11px' }}>
              <thead>
                <tr style={{ backgroundColor: '#f0f0f0', textAlign: 'left', borderBottom: '1px solid #808080' }}>
                  <th style={{ padding: '4px 6px', width: '20%' }}>Command</th>
                  <th style={{ padding: '4px 6px', width: '20%' }}>Syntax</th>
                  <th style={{ padding: '4px 6px', width: '40%' }}>Description</th>
                  <th style={{ padding: '4px 6px', width: '20%' }}>Type</th>
                </tr>
              </thead>
              <tbody>
                {filteredCommands.map((cmd) => (
                  <tr key={cmd.name} style={{ borderBottom: '1px dotted #e0e0e0' }}>
                    <td style={{ padding: '4px 6px', fontWeight: 'bold', color: '#000080' }}>{cmd.name}</td>
                    <td style={{ padding: '4px 6px', fontFamily: 'Courier New' }}>{cmd.usage}</td>
                    <td style={{ padding: '4px 6px' }}>{cmd.description}</td>
                    <td style={{ padding: '4px 6px', color: cmd.changesGameState ? '#cc0000' : '#006600' }}>
                      {cmd.changesGameState ? 'MUTATION' : 'READ-ONLY'}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}

          {activeTab === 'events' && (
            <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: '11px' }}>
              <thead>
                <tr style={{ backgroundColor: '#f0f0f0', textAlign: 'left', borderBottom: '1px solid #808080' }}>
                  <th style={{ padding: '4px 6px', width: '25%' }}>Event Name</th>
                  <th style={{ padding: '4px 6px', width: '25%' }}>Capability</th>
                  <th style={{ padding: '4px 6px', width: '50%' }}>Description</th>
                </tr>
              </thead>
              <tbody>
                {filteredEvents.map((ev) => (
                  <tr key={ev.name} style={{ borderBottom: '1px dotted #e0e0e0' }}>
                    <td style={{ padding: '4px 6px', fontWeight: 'bold', color: '#000080', fontFamily: 'Courier New' }}>
                      on {ev.name}
                    </td>
                    <td style={{ padding: '4px 6px' }}>
                      <span
                        style={{
                          fontWeight: 'bold',
                          fontSize: '10px',
                          padding: '1px 4px',
                          backgroundColor: ev.capability === 'AUTOMATION' ? '#e6f7e6' : '#fff3e6',
                          color: ev.capability === 'AUTOMATION' ? '#2e7d32' : '#e65100',
                          border: `1px solid ${ev.capability === 'AUTOMATION' ? '#2e7d32' : '#e65100'}`,
                        }}
                      >
                        {ev.capability}
                      </span>
                    </td>
                    <td style={{ padding: '4px 6px' }}>{ev.description}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}

          {activeTab === 'limits' && (
            <div style={{ display: 'flex', flexDirection: 'column', gap: '6px', fontSize: '12px' }}>
              <div style={{ fontWeight: 'bold', color: '#000080' }}>S.W.A.R.M. Safety Budgets & Limits</div>
              <ul style={{ margin: '4px 0', paddingLeft: '20px', lineHeight: '20px' }}>
                <li><strong>Maximum Statements:</strong> 500 statements per linear execution.</li>
                <li><strong>Maximum Loop Iterations:</strong> 100 iterations across all loops.</li>
                <li><strong>Maximum Gameplay Mutations:</strong> 50 state-changing mutations per script run.</li>
                <li><strong>Maximum Call Stack Depth:</strong> 15 call frames.</li>
                <li><strong>Maximum Functions:</strong> 50 user-defined functions per script/module.</li>
                <li><strong>Maximum Parameters:</strong> 10 parameters per function declaration.</li>
                <li><strong>Maximum Execution Runtime:</strong> 5 minutes (300,000 ms).</li>
                <li><strong>Minimum Mutation Pacing:</strong> 1,000 ms between server mutations.</li>
                <li><strong>PvP Command Ban:</strong> <code>attack</code> and <code>raid</code> commands are strictly rejected.</li>
              </ul>
            </div>
          )}
        </div>

        {/* Footer Actions */}
        <div style={{ display: 'flex', justifyContent: 'flex-end', borderTop: '1px solid #808080', paddingTop: '4px' }}>
          <button type="button" className="win31-button" onClick={onClose} style={{ minWidth: '60px' }}>
            Close
          </button>
        </div>
      </div>
    </DialogWindow>
  );
}
