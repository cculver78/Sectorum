import React, { useEffect, useState } from 'react';
import type { Player, Sector, Ship } from '../../models';
import { SectorumCard } from '../ui/SectorumCard';
import { SectorumBadge } from '../ui/SectorumBadge';
import { SectorumButton } from '../ui/SectorumButton';
import { SectorumProgress } from '../ui/SectorumProgress';
import { SectorumStat } from '../ui/SectorumStat';
import { formatShipClass } from '../../utils/formatters';
import { usePlayerStore } from '../../state/stores';
import { usePlanetStore } from '../../state/planetStore';
import { usePortStore } from '../../state/portStore';
import { useMapStore } from '../../state/mapStore';
import {
  CargoJettisonModal,
  type CargoHoldDefinition,
} from './CargoJettisonModal';
import { ShipStatsModal } from './ShipStatsModal';
import { QuickMoveModal } from './QuickMoveModal';

export interface ShipStatusPanelProps {
  player: Player;
  ship: Ship;
  sector: Sector;
  className?: string;
  onLocationActionComplete?: () => void;
  onOpenStarmap?: (targetSector: number) => void;
}

export function ShipStatusPanel({
  player,
  ship,
  sector,
  className = '',
  onLocationActionComplete,
  onOpenStarmap,
}: ShipStatusPanelProps) {
  const [selectedCargo, setSelectedCargo] = useState<CargoHoldDefinition | null>(null);
  const [shipDetailsOpen, setShipDetailsOpen] = useState(false);
  const [quickMoveTarget, setQuickMoveTarget] = useState('');
  const [quickMoveError, setQuickMoveError] = useState('');
  const [quickMoveOpen, setQuickMoveOpen] = useState(false);
  const jettisonCargo = usePlayerStore((state) => state.jettisonCargo);
  const jettisoning = usePlayerStore((state) => state.jettisonStatus === 'loading');
  const shipClass = usePlayerStore((state) => state.shipClasses[ship.shipClassKey.toLowerCase()] ?? null);
  const disembark = usePortStore((state) => state.disembark);
  const undocking = usePortStore((state) => state.undocking);
  const launchFromPlanet = usePlanetStore((state) => state.launch);
  const launching = usePlanetStore((state) => state.launching);
  const visitedSectors = useMapStore((state) => state.visitedSectors);
  const shipClassName = shipClass?.name || formatShipClass(ship.shipClassKey) || 'Standard Cruiser';
  const usedHolds = ship.fuelHolds + ship.organicsHolds + ship.equipmentHolds + ship.colonistHolds;
  const holdsPercent = ship.totalHolds > 0 ? (usedHolds / ship.totalHolds) * 100 : 0;
  const cargoHolds: CargoHoldDefinition[] = [
    { key: 'fuel', label: 'Fuel Ore', amount: ship.fuelHolds, imageUrl: '/assets/images/fuel.png' },
    { key: 'organics', label: 'Organics', amount: ship.organicsHolds, imageUrl: '/assets/images/organics.png' },
    { key: 'equipment', label: 'Equipment', amount: ship.equipmentHolds, imageUrl: '/assets/images/equipment.png' },
    { key: 'colonists', label: 'Colonists', amount: ship.colonistHolds, imageUrl: '/assets/images/colonists.png' },
  ];
  const canJettison = sector.territoryID !== 1 && !sector.safeZone;
  const isDocked = ship.currentPortID > 0;
  const isLanded = ship.currentPlanetID > 0;
  const locationName = isDocked
    ? sector.port?.portName || `PORT #${ship.currentPortID}`
    : sector.planets?.find((planet) => planet.planetID === ship.currentPlanetID)?.planetName
      || `PLANET #${ship.currentPlanetID}`;

  const handleLocationAction = async () => {
    const success = isDocked ? await disembark() : await launchFromPlanet();
    if (success) onLocationActionComplete?.();
  };

  useEffect(() => {
    setQuickMoveTarget('');
    setQuickMoveError('');
  }, [ship.currentSectorNumber]);

  const handleQuickMoveSubmit = (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const target = Number.parseInt(quickMoveTarget, 10);
    if (!Number.isInteger(target) || target <= 0) {
      setQuickMoveError('Enter a valid destination sector.');
      return;
    }
    if (target === ship.currentSectorNumber) {
      setQuickMoveError('Your ship is already in that sector.');
      return;
    }
    setQuickMoveError('');
    setQuickMoveTarget(String(target));
    setQuickMoveOpen(true);
  };

  return (
    <div className={`sectorum-ship-status-root ${className}`} data-tour-target="ship-status">
      {/* Ship identity header */}
      <SectorumCard
        variant="interactive"
        className="sectorum-ship-header-card"
        role="button"
        tabIndex={0}
        aria-haspopup="dialog"
        aria-label={`Open ${ship.shipName} ship details`}
        onClick={() => setShipDetailsOpen(true)}
        onKeyDown={(event) => {
          if (event.key === 'Enter' || event.key === ' ') {
            event.preventDefault();
            setShipDetailsOpen(true);
          }
        }}
      >
        <div className="sectorum-ship-identity">
          <div className="sectorum-ship-badge-row">
            <span className="sectorum-eyebrow">COMMANDED VESSEL</span>
            <SectorumBadge variant={ship.disabled ? 'danger' : 'success'} size="sm" dot>
              {ship.disabled ? 'DISABLED' : 'OPERATIONAL'}
            </SectorumBadge>
          </div>
          <h3 className="sectorum-ship-name">{ship.shipName}</h3>
          <div className="sectorum-ship-sub">
            <span className="sectorum-ship-class">{shipClassName}</span>
            <span className="sectorum-ship-id">HULL #{ship.shipID}</span>
          </div>
        </div>
      </SectorumCard>

      {(isDocked || isLanded) && (
        <SectorumCard className="sectorum-ship-location-card">
          <div className="sectorum-ship-location-copy">
            <span className="sectorum-eyebrow">LOCATION CONTROL</span>
            <strong className="sectorum-ship-location-title">
              {isDocked ? 'DOCKED AT PORT' : 'LANDED ON PLANET'}
            </strong>
            <span className="sectorum-ship-location-name">{locationName}</span>
          </div>
          <SectorumButton
            variant="primary"
            size="md"
            disabled={player.turnsLeft < 1 || (isDocked ? undocking : launching)}
            loading={isDocked ? undocking : launching}
            onClick={() => void handleLocationAction()}
            title={player.turnsLeft < 1 ? 'At least 1 turn is required to leave this location.' : undefined}
          >
            {isDocked ? 'DISENGAGE PORT' : 'LEAVE PLANET'}
          </SectorumButton>
        </SectorumCard>
      )}

      <SectorumCard className="sectorum-quick-move-card">
        <div className="sectorum-quick-move-header">
          <div>
            <span className="sectorum-eyebrow">FLIGHT COMPUTER</span>
            <strong className="sectorum-quick-move-title">QUICK MOVE</strong>
          </div>
        </div>
        <form className="sectorum-quick-move-form" onSubmit={handleQuickMoveSubmit}>
          <label htmlFor="quick-move-destination" className="sectorum-form-label">
            DESTINATION SECTOR
          </label>
          <div className="sectorum-quick-move-input-row">
            <input
              id="quick-move-destination"
              className="sectorum-input font-mono"
              type="text"
              inputMode="numeric"
              pattern="[0-9]*"
              value={quickMoveTarget}
              onChange={(event) => {
                setQuickMoveTarget(event.target.value);
                setQuickMoveError('');
              }}
              placeholder="Sector #"
              aria-describedby={quickMoveError ? 'quick-move-error' : undefined}
            />
            <SectorumButton
              type="submit"
              variant="primary"
              size="sm"
              disabled={player.turnsLeft < 1}
              title={player.turnsLeft < 1 ? 'At least 1 turn is required to move.' : undefined}
            >
              ROUTE
            </SectorumButton>
          </div>
          {quickMoveError && (
            <span id="quick-move-error" className="sectorum-quick-move-error" role="alert">
              {quickMoveError}
            </span>
          )}
        </form>
        <span className="sectorum-quick-move-description">
          Enter a destination to use a direct warp.
        </span>
      </SectorumCard>

      {/* Primary vital metrics */}
      <div className="sectorum-vital-metrics-grid">
        <SectorumStat
          label="Turns Remaining"
          value={player.turnsLeft.toLocaleString()}
          variant={player.turnsLeft < 20 ? 'danger' : player.turnsLeft < 100 ? 'warning' : 'highlight'}
          icon={
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
              <circle cx="12" cy="12" r="10" />
              <polyline points="12 6 12 12 16 14" />
            </svg>
          }
        />
        <SectorumStat
          label="Credits"
          value={ship.credits.toLocaleString()}
          variant="highlight"
          icon={
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
              <circle cx="12" cy="12" r="8" />
              <path d="M12 7v10M15 9.5c-.7-.7-1.6-1-3-1-1.5 0-2.5.7-2.5 1.7 0 2.7 5.5 1 5.5 3.8 0 1.1-1 1.8-2.7 1.8-1.2 0-2.3-.4-3-1.1" />
            </svg>
          }
        />
        <SectorumStat
          label="Shields"
          value={ship.shields.toLocaleString()}
          variant="highlight"
          icon={
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
              <path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z" />
            </svg>
          }
        />
        <SectorumStat
          label="Fighters"
          value={ship.fighters.toLocaleString()}
          variant="default"
          icon={
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
              <polygon points="12 2 19 21 12 17 5 21 12 2" />
            </svg>
          }
        />
      </div>

      {/* Cargo & Holds Breakdown */}
      <SectorumCard className="sectorum-cargo-card">
        <div className="sectorum-cargo-header">
          <span className="sectorum-cargo-title">CARGO HOLDS</span>
          <span className="sectorum-cargo-usage font-mono">
            {usedHolds.toLocaleString()} / {ship.totalHolds.toLocaleString()} Holds ({Math.round(holdsPercent)}%)
          </span>
        </div>

        <SectorumProgress
          value={usedHolds}
          max={ship.totalHolds || 1}
          variant={holdsPercent > 90 ? 'warning' : 'primary'}
          size="md"
        />

        <div className="sectorum-cargo-grid">
          {cargoHolds.map((cargo) => (
            <button
              key={cargo.key}
              type="button"
              className="sectorum-cargo-item sectorum-cargo-item-button"
              aria-label={`Open ${cargo.label} cargo details`}
              onClick={() => setSelectedCargo(cargo)}
            >
              <span className={`sectorum-cargo-dot dot-${cargo.key === 'colonists' ? 'colonists' : cargo.key}`} />
              <span className="sectorum-cargo-type">{cargo.label}</span>
              <strong className="sectorum-cargo-qty font-mono">{cargo.amount.toLocaleString()}</strong>
            </button>
          ))}
        </div>
      </SectorumCard>

      <CargoJettisonModal
        cargo={selectedCargo}
        canJettison={canJettison}
        jettisoning={jettisoning}
        onJettison={(amount) => selectedCargo ? jettisonCargo(selectedCargo.key, amount) : Promise.resolve(false)}
        onClose={() => setSelectedCargo(null)}
      />

      {shipDetailsOpen && (
        <ShipStatsModal
          ship={ship}
          shipClass={shipClass}
          onClose={() => setShipDetailsOpen(false)}
        />
      )}

      <QuickMoveModal
        isOpen={quickMoveOpen}
        targetSector={Number.parseInt(quickMoveTarget, 10)}
        ship={ship}
        sector={sector}
        visitedSectors={visitedSectors}
        onClose={() => setQuickMoveOpen(false)}
        onOpenStarmap={(targetSector) => {
          onOpenStarmap?.(targetSector);
        }}
        onMoveComplete={() => {
          setQuickMoveTarget('');
          setQuickMoveError('');
          onLocationActionComplete?.();
        }}
      />
    </div>
  );
}
