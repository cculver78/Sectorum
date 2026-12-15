import React, { useState } from 'react';
import type { Planet, Ship } from '../../../models';
import { SectorumButton } from '../../ui/SectorumButton';
import { usePlanetStore } from '../../../state/planetStore';

interface PlanetColonistTransferProps {
  ship: Ship;
  planet: Planet;
  emptyHolds: number;
}

export function PlanetColonistTransfer({ ship, planet, emptyHolds }: PlanetColonistTransferProps) {
  const { movingColonists, moveColonistsOnPlanet } = usePlanetStore();
  const [transferAmount, setTransferAmount] = useState<number>(0);

  const move = (from: string, to: string, amount: number) => {
    void moveColonistsOnPlanet(from, to, amount);
    setTransferAmount(0);
  };

  return (
    <div className="sectorum-planet-resource-card" style={{ gridColumn: '1 / -1', marginBottom: '1rem' }}>
      <h4 className="sectorum-section-title">Unassigned Colonist Transfer</h4>

      <div style={{ display: 'grid', gridTemplateColumns: '120px 1fr 240px 1fr', gap: '1rem', alignItems: 'center', marginBottom: '1rem', paddingBottom: '0.5rem', borderBottom: '1px solid rgba(0,255,255,0.2)' }}>
        <div className="font-mono text-muted text-sm">RESOURCE</div>
        <div className="font-mono text-muted text-sm text-right">SHIP</div>
        <div className="font-mono text-muted text-sm text-center">TRANSFER AMOUNT</div>
        <div className="font-mono text-muted text-sm">PLANET</div>
      </div>

      <div style={{ display: 'grid', gridTemplateColumns: '120px 1fr 240px 1fr', gap: '1rem', alignItems: 'center', marginBottom: '0.5rem' }}>
        <div className="font-mono text-bright text-xs">UNASSIGNED<br />COLONISTS</div>
        <div className="text-bright text-right font-mono">{ship.colonistHolds.toLocaleString()}</div>

        <div style={{ display: 'flex', gap: '0.25rem', justifyContent: 'center' }}>
          <SectorumButton size="sm" variant="primary" disabled={movingColonists || Math.min(planet.unassignedColonists, emptyHolds) <= 0} onClick={() => move('unassigned', 'ship', Math.min(planet.unassignedColonists, emptyHolds))} title="Load Max">
            &lt;&lt;
          </SectorumButton>
          <SectorumButton size="sm" variant="primary" disabled={movingColonists || transferAmount <= 0 || transferAmount > Math.min(planet.unassignedColonists, emptyHolds)} onClick={() => move('unassigned', 'ship', transferAmount)} title="Load Amount">
            &lt;
          </SectorumButton>

          <input
            type="number"
            min={1}
            className="sectorum-input font-mono"
            style={{ width: '80px', textAlign: 'center', padding: '0.25rem', height: '32px', background: 'rgba(0, 0, 0, 0.5)', border: '1px solid rgba(0, 255, 255, 0.2)', color: '#0ff' }}
            value={transferAmount || ''}
            onChange={e => setTransferAmount(parseInt(e.target.value) || 0)}
            placeholder="Amount"
            aria-label="Unassigned colonist transfer amount"
          />

          <SectorumButton size="sm" variant="primary" disabled={movingColonists || transferAmount <= 0 || transferAmount > ship.colonistHolds} onClick={() => move('ship', 'unassigned', transferAmount)} title="Unload Amount">
            &gt;
          </SectorumButton>
          <SectorumButton size="sm" variant="primary" disabled={movingColonists || ship.colonistHolds <= 0} onClick={() => move('ship', 'unassigned', ship.colonistHolds)} title="Unload Max">
            &gt;&gt;
          </SectorumButton>
        </div>

        <div className="text-bright font-mono">{planet.unassignedColonists.toLocaleString()}</div>
      </div>
      <div className="sectorum-section-subheader text-center" style={{ marginTop: 'var(--sectorum-space-4)' }}>
        Available Empty Holds: {emptyHolds.toLocaleString()}
      </div>
    </div>
  );
}
