import React from 'react';
import type { Planet, PlanetClassInfo } from '../../../models';
import { SectorumPanel } from '../../ui/SectorumPanel';
import { SectorumSectionHeader } from '../../ui/SectorumSectionHeader';
import { getFighterProductionBreakdown } from '../../../features/planet/planetProduction';

interface PlanetTelemetryPanelProps {
  planet: Planet;
  planetClass?: PlanetClassInfo;
  ownerDetails: boolean;
}

function formatNumber(value: number): string {
  return value.toLocaleString();
}

function DetailRow({ label, value }: { label: string; value: React.ReactNode }) {
  return (
    <div style={{ display: 'flex', justifyContent: 'space-between', gap: '1rem', borderBottom: '1px solid rgba(0,255,255,0.12)', padding: '0.45rem 0' }}>
      <span className="font-mono text-muted text-sm">{label}</span>
      <span className="font-mono text-bright text-sm" style={{ textAlign: 'right' }}>{value}</span>
    </div>
  );
}

function calculateCommodityProduction(
  colonists: number,
  colonistsNeeded: number | undefined,
  maximum: number | undefined,
  hasProductionBonus: boolean,
): number {
  if (!colonistsNeeded || colonistsNeeded <= 0) return 0;
  const base = Math.min(Math.floor(colonists / colonistsNeeded), maximum ?? Number.MAX_SAFE_INTEGER);
  return hasProductionBonus ? Math.floor(base * 1.1) : base;
}

export function PlanetTelemetryPanel({ planet, planetClass, ownerDetails }: PlanetTelemetryPanelProps) {
  const totalColonists = planet.colonistsOnFuel + planet.colonistsOnOrganics + planet.colonistsOnEquipment + planet.unassignedColonists;
  const fuelProduction = planet.fuelProduction ?? calculateCommodityProduction(
    planet.colonistsOnFuel,
    planetClass?.colonistsNeededForFuel,
    planetClass?.maxFuelProduction,
    planet.productionBonus,
  );
  const organicsProduction = planet.organicsProduction ?? calculateCommodityProduction(
    planet.colonistsOnOrganics,
    planetClass?.colonistsNeededForOrganics,
    planetClass?.maxOrganicsProduction,
    planet.productionBonus,
  );
  const equipmentProduction = planet.equipmentProduction ?? calculateCommodityProduction(
    planet.colonistsOnEquipment,
    planetClass?.colonistsNeededForEquipment,
    planetClass?.maxEquipmentProduction,
    planet.productionBonus,
  );

  const fighterProduction = getFighterProductionBreakdown(planet, planetClass).total;

  const populationRows = [
    ['Fuel production', planet.colonistsOnFuel, planetClass?.maxColonistsForFuel],
    ['Organics production', planet.colonistsOnOrganics, planetClass?.maxColonistsForOrganics],
    ['Equipment production', planet.colonistsOnEquipment, planetClass?.maxColonistsForEquipment],
    ['Unassigned', planet.unassignedColonists, undefined],
  ] as const;

  return (
    <SectorumPanel className="sectorum-entity-section-panel" corners style={{ marginTop: '1rem' }}>
      <SectorumSectionHeader
        eyebrow="ORBITAL TELEMETRY // PLANETARY SURFACE"
        title="Surface Intelligence Report"
        dot
        dotColor="info"
      />
      <div style={{ padding: '1rem' }}>
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))', gap: '1rem' }}>
          <div className="sectorum-planet-resource-card">
            <div className="sectorum-section-subheader">COLONIST POPULATION</div>
            <DetailRow label="TOTAL COLONISTS" value={formatNumber(totalColonists)} />
            {populationRows.map(([label, count, capacity]) => (
              <DetailRow
                key={label}
                label={label.toUpperCase()}
                value={capacity ? `${formatNumber(count)} / ${formatNumber(capacity)}` : formatNumber(count)}
              />
            ))}
          </div>

          <div className="sectorum-planet-resource-card">
            <div className="sectorum-section-subheader">RESOURCE INVENTORIES</div>
            <DetailRow label="FUEL ORE" value={formatNumber(planet.fuel)} />
            <DetailRow label="ORGANICS" value={formatNumber(planet.organics)} />
            <DetailRow label="EQUIPMENT" value={formatNumber(planet.equipment)} />
            <DetailRow label="DEFENSIVE FIGHTERS" value={formatNumber(planet.fighters)} />
          </div>
        </div>

        {ownerDetails && (
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))', gap: '1rem', marginTop: '1rem' }}>
            <div className="sectorum-planet-resource-card">
              <div className="sectorum-section-subheader">DEFENSE REACTION SETTINGS</div>
              <DetailRow label="FIGHTER SECTOR RESPONSE" value={`${planet.combatComputerPct}%`} />
              <DetailRow label="ION CANNON SECTOR RESPONSE" value={`${planet.ionCannonSectorPct}%`} />
              <DetailRow label="ION CANNON GROUND RESPONSE" value={`${planet.ionCannonGroundPct}%`} />
            </div>

            <div className="sectorum-planet-resource-card">
              <div className="sectorum-section-subheader">PRODUCTION RATES</div>
              <DetailRow label="FUEL ORE / DAY" value={formatNumber(fuelProduction)} />
              <DetailRow label="ORGANICS / DAY" value={formatNumber(organicsProduction)} />
              <DetailRow label="EQUIPMENT / DAY" value={formatNumber(equipmentProduction)} />
              <DetailRow
                label="FIGHTERS / DAY"
                value={planet.citadelLevel < 2 ? 'CITADEL LEVEL 2 REQUIRED' : `${formatNumber(fighterProduction)}${planetClass ? ` / ${formatNumber(planetClass.maxFighterProduction)}` : ''}`}
              />
              <DetailRow label="ASSEMBLY" value={planet.fighterProductionEnabled ? 'ENABLED' : 'DISABLED'} />
            </div>

            <div className="sectorum-planet-resource-card">
              <div className="sectorum-section-subheader">CITADEL STATUS</div>
              <DetailRow label="CURRENT LEVEL" value={formatNumber(planet.citadelLevel)} />
              <DetailRow label="UPGRADE" value={planet.citadelUpgrading ? `IN PROGRESS — ${planet.citadelUpgradeDaysRemaining.toFixed(1)} DAYS` : 'NOT UPGRADING'} />
              <DetailRow label="CITADEL VAULT" value={`${formatNumber(planet.treasury)} CREDITS`} />
            </div>

            <div className="sectorum-planet-resource-card">
              <div className="sectorum-section-subheader">PLANETARY BONUSES</div>
              <DetailRow
                label="MEDICAL OFFICER"
                value={!planet.medicalBonus ? 'INACTIVE' : planet.medicalBonusSuspended ? 'SUSPENDED' : 'ACTIVE'}
              />
              <DetailRow label="OPERATIONS EXPERT" value={planet.productionBonus ? 'ACTIVE' : 'INACTIVE'} />
              <div className="font-mono text-muted text-sm" style={{ marginTop: '0.75rem', lineHeight: 1.5 }}>
                Medical Officer modifies colonist growth and death rates. Population control can be suspended from the landed planet&apos;s Advanced tab. Operations Expert increases commodity production by 10% each Exturn.
              </div>
            </div>
          </div>
        )}
      </div>
    </SectorumPanel>
  );
}
