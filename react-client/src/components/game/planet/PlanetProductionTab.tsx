import React, { useState } from 'react';
import { SectorumPanel } from '../../ui/SectorumPanel';
import { SectorumSectionHeader } from '../../ui/SectorumSectionHeader';
import { SectorumButton } from '../../ui/SectorumButton';
import { usePlanetStore } from '../../../state/planetStore';
import { usePlayerStore } from '../../../state/stores';
import { getEnabledFighterProduction, getFighterProductionBreakdown } from '../../../features/planet/planetProduction';
import { PlanetColonistTransfer } from './PlanetColonistTransfer';

interface ProductionRowProps {
  label: string;
  assignedKey: 'fuel' | 'organics' | 'equipment';
  assignedColonists: number;
  productionRate: number;
  unassignedColonists: number;
}

function ProductionRow({ label, assignedKey, assignedColonists, productionRate, unassignedColonists }: ProductionRowProps) {
  const { movingColonists, moveColonistsOnPlanet } = usePlanetStore();
  const [amount, setAmount] = useState<number>(0);

  const handleAssign = (isMax: boolean) => {
    const transferAmount = isMax ? unassignedColonists : amount;
    if (transferAmount > 0) {
      moveColonistsOnPlanet('unassigned', assignedKey, transferAmount);
      setAmount(0);
    }
  };

  const handleUnassign = (isMax: boolean) => {
    const transferAmount = isMax ? assignedColonists : amount;
    if (transferAmount > 0) {
      moveColonistsOnPlanet(assignedKey, 'unassigned', transferAmount);
      setAmount(0);
    }
  };

  return (
    <div className="sectorum-planet-resource-card" style={{ marginBottom: '1rem', display: 'flex', flexDirection: 'column', gap: '0.5rem' }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
        <div>
          <div className="font-mono text-muted text-sm">{label} COLONISTS</div>
          <div className="text-bright font-mono">{assignedColonists.toLocaleString()}</div>
        </div>
        <div style={{ textAlign: 'right' }}>
          <div className="font-mono text-muted text-sm">RATE</div>
          <div className="text-bright font-mono">~{productionRate.toLocaleString()}/day</div>
        </div>
      </div>

      <div style={{ display: 'flex', gap: '0.25rem', justifyContent: 'center', marginTop: '0.5rem' }}>
        <SectorumButton size="sm" variant="secondary" disabled={movingColonists || assignedColonists <= 0} onClick={() => handleUnassign(true)} title="Unassign All">
          &lt;&lt;
        </SectorumButton>
        <SectorumButton size="sm" variant="secondary" disabled={movingColonists || amount <= 0 || amount > assignedColonists} onClick={() => handleUnassign(false)} title="Unassign Amount">
          &lt;
        </SectorumButton>
        
        <input
          type="number"
          min={1}
          className="sectorum-input font-mono"
          style={{ width: '60px', textAlign: 'center', padding: '0.25rem', height: '32px', background: 'rgba(0, 0, 0, 0.5)', border: '1px solid rgba(0, 255, 255, 0.2)', color: '#0ff' }}
          value={amount || ''}
          onChange={e => setAmount(parseInt(e.target.value) || 0)}
          placeholder="Amount"
          aria-label={`${label} colonist transfer amount`}
        />

        <SectorumButton size="sm" variant="secondary" disabled={movingColonists || amount <= 0 || amount > unassignedColonists} onClick={() => handleAssign(false)} title="Assign Amount">
          &gt;
        </SectorumButton>
        <SectorumButton size="sm" variant="secondary" disabled={movingColonists || unassignedColonists <= 0} onClick={() => handleAssign(true)} title="Assign Max">
          &gt;&gt;
        </SectorumButton>
      </div>
    </div>
  );
}

export function PlanetProductionTab() {
  const { landedPlanet, togglingFighters, setFighterProductionEnabled } = usePlanetStore();
  const player = usePlayerStore(state => state.player);
  const planetClasses = usePlayerStore(state => state.planetClasses);

  if (!landedPlanet) return null;

  const planetClass = planetClasses[landedPlanet.planetClassKey]
    || planetClasses[landedPlanet.planetClassKey.toUpperCase()]
    || planetClasses[landedPlanet.planetClassKey.toLowerCase()];
  const fighterBreakdown = getFighterProductionBreakdown(landedPlanet, planetClass);
  const fighterEstimate = getEnabledFighterProduction(landedPlanet, planetClass);
  const canAssembleFighters = landedPlanet.citadelLevel >= 2 && Boolean(planetClass);
  const ship = player?.ships[String(player.currentShipID)];
  const emptyHolds = ship
    ? Math.max(0, ship.totalHolds - ship.fuelHolds - ship.organicsHolds - ship.equipmentHolds - ship.colonistHolds)
    : 0;
  const fighterRows = [
    { label: 'FUEL ORE', colonists: landedPlanet.colonistsOnFuel, factor: planetClass?.fuelToMakeFighter, contribution: fighterBreakdown.fuel },
    { label: 'ORGANICS', colonists: landedPlanet.colonistsOnOrganics, factor: planetClass?.organicsToMakeFighter, contribution: fighterBreakdown.organics },
    { label: 'EQUIPMENT', colonists: landedPlanet.colonistsOnEquipment, factor: planetClass?.equipmentToMakeFighter, contribution: fighterBreakdown.equipment },
  ];

  return (
    <div className="sectorum-planet-tab-content">
      <SectorumPanel className="sectorum-entity-section-panel" corners style={{ marginBottom: '1rem' }}>
        <SectorumSectionHeader
          eyebrow="SURFACE TELEMETRY // PRODUCTION"
          title="Colony Production Management"
          dot
          dotColor="amber"
        />
        <div style={{ padding: '1rem' }}>
          {ship && (
            <PlanetColonistTransfer
              ship={ship}
              planet={landedPlanet}
              emptyHolds={emptyHolds}
            />
          )}

          <div style={{ marginBottom: '2rem', textAlign: 'center' }}>
            <div className="sectorum-section-subheader" style={{ marginBottom: 'var(--sectorum-space-1)' }}>PLANET COLONISTS (UNASSIGNED)</div>
            <div className="text-bright text-xl font-mono">{landedPlanet.unassignedColonists.toLocaleString()}</div>
          </div>

          <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr 1fr', gap: '1rem' }}>
            <ProductionRow label="FUEL" assignedKey="fuel" assignedColonists={landedPlanet.colonistsOnFuel} productionRate={landedPlanet.fuelProduction ?? 0} unassignedColonists={landedPlanet.unassignedColonists} />
            <ProductionRow label="ORGANICS" assignedKey="organics" assignedColonists={landedPlanet.colonistsOnOrganics} productionRate={landedPlanet.organicsProduction ?? 0} unassignedColonists={landedPlanet.unassignedColonists} />
            <ProductionRow label="EQUIPMENT" assignedKey="equipment" assignedColonists={landedPlanet.colonistsOnEquipment} productionRate={landedPlanet.equipmentProduction ?? 0} unassignedColonists={landedPlanet.unassignedColonists} />
          </div>
        </div>
      </SectorumPanel>

      <SectorumPanel className="sectorum-entity-section-panel" corners>
        <SectorumSectionHeader
          eyebrow="MILITARY // PRODUCTION"
          title="Fighter Assembly"
          dot
          dotColor="danger"
        />
        <div style={{ padding: '1rem' }}>
          <div style={{ display: 'grid', gridTemplateColumns: 'minmax(0, 1.5fr) minmax(220px, 1fr)', gap: '1rem', alignItems: 'stretch' }}>
            <div className="sectorum-planet-resource-card">
              <div className="sectorum-section-subheader">FIG FACTORS // FIGHTER CONTRIBUTION</div>
              <div className="font-mono text-muted text-sm" style={{ margin: '0.5rem 0 0.75rem' }}>
                Assigned colonists contribute through the planet class&apos;s fig factors. Contributions are shown as potential output for the next Exturn.
              </div>
              {fighterRows.map(row => (
                <div key={row.label} style={{ display: 'grid', gridTemplateColumns: '1fr 1fr 1fr', gap: '0.5rem', borderBottom: '1px solid rgba(0,255,255,0.12)', padding: '0.45rem 0' }}>
                  <span className="font-mono text-muted text-sm">{row.label}</span>
                  <span className="font-mono text-sm" style={{ textAlign: 'right' }}>
                    {row.factor ? `${row.factor} / fighter` : 'UNAVAILABLE'}
                  </span>
                  <span className="font-mono text-bright text-sm" style={{ textAlign: 'right' }}>
                    {row.contribution.toLocaleString()}
                  </span>
                </div>
              ))}
            </div>

            <div className="sectorum-planet-resource-card" style={{ display: 'flex', flexDirection: 'column', justifyContent: 'space-between', gap: '1rem' }}>
              <div>
                <div className="sectorum-section-subheader">AUTONOMOUS FIGHTER ASSEMBLY</div>
                <div className="font-mono text-muted text-sm" style={{ margin: '0.5rem 0' }}>
                  {canAssembleFighters
                    ? 'Fighter production uses assigned colonists and fig factors. Fuel Ore, Organics, and Equipment are not consumed by fighter assembly.'
                    : 'Citadel Level 2 and class telemetry are required before fighter assembly can run.'}
                </div>
                <div className="font-mono text-xs" style={{ color: landedPlanet.fighterProductionEnabled ? 'var(--sectorum-success)' : 'var(--sectorum-text-muted)' }}>
                  STATUS: {landedPlanet.fighterProductionEnabled ? 'ENABLED' : 'PAUSED'}
                </div>
              </div>
              <div>
                <div className="font-mono text-muted text-sm">EST. FIGHTERS / EXTURN</div>
                <div className="text-bright text-xl font-mono">
                  {canAssembleFighters ? `${fighterEstimate.toLocaleString()} / ${fighterBreakdown.maximum.toLocaleString()}` : 'CITADEL LEVEL 2 REQUIRED'}
                </div>
                <div className="font-mono text-muted text-xs">CURRENT FIGHTERS: {landedPlanet.fighters.toLocaleString()}</div>
              </div>
              <SectorumButton
                variant={landedPlanet.fighterProductionEnabled ? 'primary' : 'secondary'}
                loading={togglingFighters}
                disabled={!canAssembleFighters}
                title={!canAssembleFighters ? 'Requires Citadel Level 2 and planet class telemetry.' : undefined}
                onClick={() => setFighterProductionEnabled(!landedPlanet.fighterProductionEnabled)}
              >
                {landedPlanet.fighterProductionEnabled ? 'PAUSE ASSEMBLY' : 'ENABLE ASSEMBLY'}
              </SectorumButton>
            </div>
          </div>
          {landedPlanet.fighterProductionEnabled && landedPlanet.tradeAgreementActive && (
            <div className="font-mono text-muted text-xs" style={{ marginTop: '0.75rem' }}>
              RESOURCE NOTE: an active planetary trade agreement may sell or purchase commodities separately; that is independent of fighter assembly.
            </div>
          )}
        </div>
      </SectorumPanel>
    </div>
  );
}
