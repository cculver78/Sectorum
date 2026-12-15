import React, { useState } from 'react';
import { usePlanetStore } from '../../../state/planetStore';
import { SectorumButton } from '../../ui/SectorumButton';
import type { Ship, Planet } from '../../../models';

interface CommodityRowProps {
  label: string;
  shipAmount: number;
  planetAmount: number;
  commodityKey: 'fuel' | 'organics' | 'equipment' | 'fighters' | 'shields';
  step?: number;
  emptyHolds: number;
}

function CommodityRow({ label, shipAmount, planetAmount, commodityKey, step = 1, emptyHolds }: CommodityRowProps) {
  const { movingGoods, moveGoodsOnPlanet } = usePlanetStore();
  const [amount, setAmount] = useState<number>(0);

  const isHoldItem = commodityKey === 'fuel' || commodityKey === 'organics' || commodityKey === 'equipment';
  const maxLoad = isHoldItem ? Math.min(planetAmount, emptyHolds) : planetAmount;
  const maxUnload = shipAmount;

  const handleTransfer = (fromShip: boolean, isMax: boolean) => {
    const from = fromShip ? `ship${commodityKey}` : `planet${commodityKey}`;
    const to = fromShip ? `planet${commodityKey}` : `ship${commodityKey}`;
    
    let transferAmount = amount;
    if (isMax) {
      transferAmount = fromShip ? maxUnload : maxLoad;
    }
    
    if (transferAmount > 0) {
      moveGoodsOnPlanet(from, to, transferAmount);
      setAmount(0);
    }
  };

  return (
    <div style={{ display: 'grid', gridTemplateColumns: '120px 1fr 240px 1fr', gap: '1rem', alignItems: 'center', marginBottom: '0.5rem' }}>
      <div className="font-mono text-bright">{label}</div>
      <div className="text-bright text-right font-mono">{shipAmount.toLocaleString()}</div>
      
      <div style={{ display: 'flex', gap: '0.25rem', justifyContent: 'center' }}>
        <SectorumButton size="sm" variant="primary" disabled={movingGoods || maxLoad <= 0} onClick={() => handleTransfer(false, true)} title="Load Max">
          &lt;&lt;
        </SectorumButton>
        <SectorumButton size="sm" variant="primary" disabled={movingGoods || amount <= 0 || amount > planetAmount || (step > 1 && amount % step !== 0)} onClick={() => handleTransfer(false, false)} title="Load Amount">
          &lt;
        </SectorumButton>

        <input
          type="number"
          min={step}
          step={step}
          className="sectorum-input font-mono"
          style={{ width: '80px', textAlign: 'center', padding: '0.25rem', height: '32px', background: 'rgba(0, 0, 0, 0.5)', border: '1px solid rgba(0, 255, 255, 0.2)', color: '#0ff' }}
          value={amount || ''}
          onChange={e => setAmount(parseInt(e.target.value) || 0)}
          placeholder="Amount"
          aria-label={`${label} transfer amount`}
        />

        <SectorumButton size="sm" variant="primary" disabled={movingGoods || amount <= 0 || amount > shipAmount || (step > 1 && amount % step !== 0)} onClick={() => handleTransfer(true, false)} title="Unload Amount">
          &gt;
        </SectorumButton>
        <SectorumButton size="sm" variant="primary" disabled={movingGoods || maxUnload <= 0} onClick={() => handleTransfer(true, true)} title="Unload Max">
          &gt;&gt;
        </SectorumButton>
      </div>

      <div className="text-bright font-mono">{planetAmount.toLocaleString()}</div>
    </div>
  );
}

export function PlanetCommoditiesTransfer({ ship, planet }: { ship: Ship; planet: Planet }) {
  const emptyHolds = ship.totalHolds - (ship.fuelHolds + ship.organicsHolds + ship.equipmentHolds + ship.colonistHolds);

  return (
    <div className="sectorum-planet-resource-card" style={{ gridColumn: '1 / -1', marginBottom: '1rem' }}>
      <h4 className="sectorum-section-title">Commodity Transfer</h4>
      
      <div style={{ display: 'grid', gridTemplateColumns: '120px 1fr 240px 1fr', gap: '1rem', alignItems: 'center', marginBottom: '1rem', paddingBottom: '0.5rem', borderBottom: '1px solid rgba(0,255,255,0.2)' }}>
        <div className="font-mono text-muted text-sm">RESOURCE</div>
        <div className="font-mono text-muted text-sm text-right">SHIP</div>
        <div className="font-mono text-muted text-sm text-center">TRANSFER AMOUNT</div>
        <div className="font-mono text-muted text-sm">PLANET</div>
      </div>

      <CommodityRow label="FUEL" shipAmount={ship.fuelHolds} planetAmount={planet.fuel} commodityKey="fuel" emptyHolds={emptyHolds} />
      <CommodityRow label="ORGANICS" shipAmount={ship.organicsHolds} planetAmount={planet.organics} commodityKey="organics" emptyHolds={emptyHolds} />
      <CommodityRow label="EQUIPMENT" shipAmount={ship.equipmentHolds} planetAmount={planet.equipment} commodityKey="equipment" emptyHolds={emptyHolds} />
      {planet.citadelLevel >= 2 && (
        <CommodityRow label="FIGHTERS" shipAmount={ship.fighters} planetAmount={planet.fighters} commodityKey="fighters" emptyHolds={emptyHolds} />
      )}
      {planet.citadelLevel >= 3 && (
        <CommodityRow label="SHIELDS" shipAmount={ship.shields} planetAmount={planet.planetaryShields} commodityKey="shields" step={10} emptyHolds={emptyHolds} />
      )}
    </div>
  );
}
