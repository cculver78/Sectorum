import { useState } from 'react';
import { DialogWindow } from '../../components/DialogWindow';

export interface TestFixtureData {
  turns: number;
  credits: number;
  cash: number;
  sector: number;
  fuel: number;
  freeHolds: number;
  eventName: string;
  attacker: string;
}

const DEFAULT_FIXTURE: TestFixtureData = {
  turns: 450,
  credits: 125000,
  cash: 7500,
  sector: 42,
  fuel: 30,
  freeHolds: 25,
  eventName: 'attacked',
  attacker: 'Pirate Scout Alpha',
};

interface TestHarnessDialogProps {
  onClose: () => void;
  onRunSimulation: (fixture: TestFixtureData) => void;
}

export function TestHarnessDialog({ onClose, onRunSimulation }: TestHarnessDialogProps) {
  const [fixture, setFixture] = useState<TestFixtureData>(DEFAULT_FIXTURE);

  const handleChange = (key: keyof TestFixtureData, val: any) => {
    setFixture((prev) => ({ ...prev, [key]: val }));
  };

  const handleStart = () => {
    onRunSimulation(fixture);
    onClose();
  };

  return (
    <DialogWindow
      title="S.W.A.R.M. Test Harness & Simulation Config"
      onClose={onClose}
      initialWidth={620}
      initialHeight={440}
      minWidth={460}
      minHeight={300}
    >
      <div style={{ display: 'flex', flexDirection: 'column', height: '100%', gap: '8px' }}>
        <div style={{ fontSize: '11px', color: '#444444' }}>
          Configure simulated environment variables and mock telemetry. Simulation mode intercepts all gameplay mutations and records intended commands without sending live requests to the Sectorum server.
        </div>

        {/* Fixture Editor Fields */}
        <div
          style={{
            flex: 1,
            backgroundColor: '#ffffff',
            border: '1px solid #808080',
            padding: '8px',
            display: 'grid',
            gridTemplateColumns: '1fr 1fr',
            gap: '8px',
            alignContent: 'start',
            fontSize: '12px',
          }}
        >
          <div>
            <label style={{ display: 'block', fontWeight: 'bold', marginBottom: '2px' }}>Simulated Turns:</label>
            <input
              type="number"
              className="win31-input"
              value={fixture.turns}
              onChange={(e) => handleChange('turns', parseInt(e.target.value, 10) || 0)}
              style={{ width: '100%' }}
            />
          </div>

          <div>
            <label style={{ display: 'block', fontWeight: 'bold', marginBottom: '2px' }}>Bank Credits:</label>
            <input
              type="number"
              className="win31-input"
              value={fixture.credits}
              onChange={(e) => handleChange('credits', parseInt(e.target.value, 10) || 0)}
              style={{ width: '100%' }}
            />
          </div>

          <div>
            <label style={{ display: 'block', fontWeight: 'bold', marginBottom: '2px' }}>Ship Cash:</label>
            <input
              type="number"
              className="win31-input"
              value={fixture.cash}
              onChange={(e) => handleChange('cash', parseInt(e.target.value, 10) || 0)}
              style={{ width: '100%' }}
            />
          </div>

          <div>
            <label style={{ display: 'block', fontWeight: 'bold', marginBottom: '2px' }}>Current Sector:</label>
            <input
              type="number"
              className="win31-input"
              value={fixture.sector}
              onChange={(e) => handleChange('sector', parseInt(e.target.value, 10) || 1)}
              style={{ width: '100%' }}
            />
          </div>

          <div>
            <label style={{ display: 'block', fontWeight: 'bold', marginBottom: '2px' }}>Fuel Cargo Units:</label>
            <input
              type="number"
              className="win31-input"
              value={fixture.fuel}
              onChange={(e) => handleChange('fuel', parseInt(e.target.value, 10) || 0)}
              style={{ width: '100%' }}
            />
          </div>

          <div>
            <label style={{ display: 'block', fontWeight: 'bold', marginBottom: '2px' }}>Available Free Holds:</label>
            <input
              type="number"
              className="win31-input"
              value={fixture.freeHolds}
              onChange={(e) => handleChange('freeHolds', parseInt(e.target.value, 10) || 0)}
              style={{ width: '100%' }}
            />
          </div>

          <div>
            <label style={{ display: 'block', fontWeight: 'bold', marginBottom: '2px' }}>Simulated Event Trigger:</label>
            <input
              type="text"
              className="win31-input"
              value={fixture.eventName}
              onChange={(e) => handleChange('eventName', e.target.value)}
              style={{ width: '100%' }}
            />
          </div>

          <div>
            <label style={{ display: 'block', fontWeight: 'bold', marginBottom: '2px' }}>Event Attacker Name:</label>
            <input
              type="text"
              className="win31-input"
              value={fixture.attacker}
              onChange={(e) => handleChange('attacker', e.target.value)}
              style={{ width: '100%' }}
            />
          </div>
        </div>

        {/* Footer Actions */}
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', borderTop: '1px solid #808080', paddingTop: '4px' }}>
          <button
            type="button"
            className="win31-button"
            onClick={() => setFixture(DEFAULT_FIXTURE)}
            style={{ fontSize: '11px' }}
          >
            Reset Fixtures
          </button>
          <div style={{ display: 'flex', gap: '4px' }}>
            <button
              type="button"
              className="win31-button"
              onClick={handleStart}
              style={{ fontWeight: 'bold' }}
            >
              Start Simulation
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
