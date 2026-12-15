import { useState } from 'react';
import { DialogWindow } from '../../components/DialogWindow';

interface TemplateItem {
  id: string;
  name: string;
  category: 'script' | 'module' | 'event';
  description: string;
  code: string;
}

const STARTER_TEMPLATES: TemplateItem[] = [
  {
    id: 'tpl_empty',
    name: 'Empty Script',
    category: 'script',
    description: 'Minimal starter script skeleton with comments.',
    code: `# S.W.A.R.M. Automation Routine
# Author: Commander

let current = sector()
print "Starting routine from sector: " + current
`,
  },
  {
    id: 'tpl_functions',
    name: 'Function Library',
    category: 'module',
    description: 'Demonstrates user-defined functions, parameters, and return values.',
    code: `# S.W.A.R.M. Function Library

function calculateProfit(cost, price, qty) {
  let margin = price - cost
  return margin * qty
}

function shouldRefuel(currentFuel, threshold) {
  return currentFuel < threshold
}
`,
  },
  {
    id: 'tpl_route',
    name: 'Route Navigation Utility',
    category: 'script',
    description: 'Pathfinding and step-by-step sector navigation routine.',
    code: `# Route Navigation Routine
let targetSector = 42
let path = shortestPath(targetSector)

if path == null {
  notify warning "No path found to sector " + targetSector
  stop
}

print "Path found with " + len(path) + " hops"
for hop in path {
  print "Warping to sector: " + hop
  warp hop
  sleep 1000
}
`,
  },
  {
    id: 'tpl_refuel',
    name: 'Auto Refuel Routine',
    category: 'script',
    description: 'Safe port docking and fuel replenishment routine.',
    code: `# Auto Refuel Routine
let currentFuel = cargo("fuel")
let minFuel = 25

if currentFuel < minFuel {
  print "Fuel low (" + currentFuel + "), docking..."
  dock
  sleep 1000
  buy fuel max
  sleep 1000
  undock
  print "Refueled successfully."
} else {
  print "Fuel level adequate: " + currentFuel
}
`,
  },
  {
    id: 'tpl_trade',
    name: 'Commodity Trading Routine',
    category: 'script',
    description: 'Evaluates port pricing, buys commodities, and records profit.',
    code: `# Commodity Trading Routine
import "trade-utils"

let portData = port()
if portData != null {
  let holds = freeHolds()
  if holds > 0 {
    print "Buying available commodity with " + holds + " holds"
    dock
    buy organics holds
    undock
  }
}
`,
  },
  {
    id: 'tpl_event_notify',
    name: 'Event Notification Script',
    category: 'event',
    description: 'Observational event handlers for combat and hostile alerts.',
    code: `# Tactical Threat Notifications

on attacked {
  notify critical "Under attack in sector " + event.sector + " by " + event.attacker
}

on hostileDetected {
  notify warning "Hostile contact detected: " + event.shipName
}

on shipEnteredSector {
  notify info "Vessel " + event.shipName + " entered sector " + event.sector
}
`,
  },
  {
    id: 'tpl_event_automation',
    name: 'Safe Automation Event',
    category: 'event',
    description: 'Automation-capable event responding to sector arrival and docking.',
    code: `# Reactive Sector Navigation

on sectorEntered cooldown 2000 {
  let s = event.sector
  print "Entered sector " + s
  let p = port()
  if p != null {
    notify info "Port located in sector " + s
  }
}
`,
  },
  {
    id: 'tpl_context_demo',
    name: 'Event Context Inspector Demo',
    category: 'event',
    description: 'Demonstrates reading event payload properties safely.',
    code: `# Event Context Inspector

on portUpdated {
  notify info "Port pricing updated in sector " + event.sector
}
`,
  },
];

interface TemplatesDialogProps {
  onClose: () => void;
  onApplyTemplate: (template: TemplateItem, createAsNew: boolean) => void;
}

export function TemplatesDialog({ onClose, onApplyTemplate }: TemplatesDialogProps) {
  const [selectedId, setSelectedId] = useState<string>(STARTER_TEMPLATES[0].id);

  const selectedTemplate = STARTER_TEMPLATES.find((t) => t.id === selectedId) || STARTER_TEMPLATES[0];

  return (
    <DialogWindow
      title="S.W.A.R.M. Starter Templates"
      onClose={onClose}
      initialWidth={720}
      initialHeight={480}
      minWidth={520}
      minHeight={320}
    >
      <div style={{ display: 'flex', flexDirection: 'column', height: '100%', gap: '6px' }}>
        <div style={{ flex: 1, display: 'flex', gap: '8px', overflow: 'hidden' }}>
          {/* Template List */}
          <div
            style={{
              width: '240px',
              border: '2px solid #808080',
              backgroundColor: '#ffffff',
              display: 'flex',
              flexDirection: 'column',
              flexShrink: 0,
            }}
          >
            <div style={{ padding: '4px', backgroundColor: '#f0f0f0', borderBottom: '1px solid #808080', fontWeight: 'bold', fontSize: '11px' }}>
              Templates ({STARTER_TEMPLATES.length})
            </div>
            <div style={{ flex: 1, overflowY: 'auto', padding: '2px' }}>
              {STARTER_TEMPLATES.map((tpl) => {
                const isSelected = tpl.id === selectedId;
                return (
                  <div
                    key={tpl.id}
                    onClick={() => setSelectedId(tpl.id)}
                    style={{
                      padding: '4px 6px',
                      cursor: 'pointer',
                      fontSize: '11px',
                      backgroundColor: isSelected ? '#000080' : 'transparent',
                      color: isSelected ? '#ffffff' : '#000000',
                      borderBottom: '1px dotted #cccccc',
                    }}
                  >
                    <div style={{ fontWeight: 'bold' }}>{tpl.name}</div>
                    <div style={{ fontSize: '10px', opacity: 0.8 }}>{tpl.description}</div>
                  </div>
                );
              })}
            </div>
          </div>

          {/* Template Code Preview */}
          <div style={{ flex: 1, display: 'flex', flexDirection: 'column', overflow: 'hidden' }}>
            <div style={{ padding: '4px', backgroundColor: '#ebebeb', border: '1px solid #808080', borderBottom: 'none', fontSize: '11px', fontWeight: 'bold' }}>
              Preview: {selectedTemplate.name}
            </div>
            <pre
              style={{
                flex: 1,
                margin: 0,
                padding: '6px',
                backgroundColor: '#000000',
                color: '#00ff66',
                fontFamily: '"Courier New", monospace',
                fontSize: '12px',
                overflow: 'auto',
                border: '1px solid #808080',
              }}
            >
              {selectedTemplate.code}
            </pre>
          </div>
        </div>

        {/* Footer Actions */}
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', borderTop: '1px solid #808080', paddingTop: '4px' }}>
          <span style={{ fontSize: '11px', color: '#555555' }}>
            {selectedTemplate.category === 'module' ? 'Module template' : 'Script template'}
          </span>
          <div style={{ display: 'flex', gap: '4px' }}>
            <button
              type="button"
              className="win31-button"
              onClick={() => {
                onApplyTemplate(selectedTemplate, true);
                onClose();
              }}
            >
              Create as New File
            </button>
            <button
              type="button"
              className="win31-button"
              onClick={() => {
                onApplyTemplate(selectedTemplate, false);
                onClose();
              }}
              style={{ fontWeight: 'bold' }}
            >
              Insert into Current
            </button>
            <button type="button" className="win31-button" onClick={onClose}>
              Cancel
            </button>
          </div>
        </div>
      </div>
    </DialogWindow>
  );
}
