import React, { useState } from 'react';
import type { Sector, Ship, VisitedSectorData } from '../../models';
import { hasInventory } from '../../models';
import { SectorumModal } from '../ui/SectorumModal';
import { SectorumButton } from '../ui/SectorumButton';
import { useMapStore } from '../../state/mapStore';
import { useMovementStore } from '../../state/movementStore';

export interface QuickMoveModalProps {
  isOpen: boolean;
  targetSector: number;
  ship: Ship;
  sector: Sector;
  visitedSectors: VisitedSectorData[];
  onClose: () => void;
  onOpenStarmap: (targetSector: number) => void;
  onMoveComplete?: () => void;
}

export function hasDirectWarpToTarget(sector: Sector, targetSector: number): boolean {
  return (sector.warps ?? []).some((warp) => warp.sectorNumberTo === targetSector);
}

export function isKnownCompassTarget(
  ship: Ship,
  targetSector: number,
  visitedSectors: readonly VisitedSectorData[],
): boolean {
  return (
    targetSector > 0
    && targetSector !== ship.currentSectorNumber
    && hasInventory(ship, 'artifactCelestialCompass')
    && visitedSectors.some((visitedSector) => visitedSector.sectorNumber === targetSector)
  );
}

function getWarpDescription(directWarpAvailable: boolean, isLanded: boolean, isDocked: boolean): string {
  if (!directWarpAvailable) {
    return 'No direct warp conduit reaches this destination.';
  }
  if (isLanded) {
    return 'A direct warp conduit is available. Warping will prompt to leave the planet first.';
  }
  if (isDocked) {
    return 'A direct warp conduit is available. Warping will prompt to disembark first.';
  }
  return 'A direct warp conduit is available from your current sector.';
}

function getCompassDescription(
  hasCompass: boolean,
  compassAvailable: boolean,
  compassBlockedByTowing: boolean,
  isLanded: boolean,
  isDocked: boolean,
): string {
  if (!hasCompass) {
    return 'Requires a Celestial Compass in ship inventory.';
  }
  if (compassBlockedByTowing) {
    return 'Cannot use the Compass while towing or being towed.';
  }
  if (!compassAvailable) {
    return 'The Compass can only reach a sector you have already visited.';
  }
  if (isLanded) {
    return 'The destination is a known sector. Jumping will prompt to leave the planet first.';
  }
  if (isDocked) {
    return 'The destination is a known sector. Jumping will prompt to disembark first.';
  }
  return 'The destination is a known sector and can be reached without fuel.';
}

export function QuickMoveModal({
  isOpen,
  targetSector,
  ship,
  sector,
  visitedSectors,
  onClose,
  onOpenStarmap,
  onMoveComplete,
}: QuickMoveModalProps) {
  const moveShip = useMovementStore((state) => state.moveShip);
  const moving = useMovementStore((state) => state.moving);
  const plotRoute = useMapStore((state) => state.plotRoute);
  const plottingRoute = useMapStore((state) => state.isLoading);
  const [action, setAction] = useState<'warp' | 'compass' | null>(null);

  const directWarpAvailable = hasDirectWarpToTarget(sector, targetSector);
  const compassAvailable = isKnownCompassTarget(ship, targetSector, visitedSectors);
  const hasCompass = hasInventory(ship, 'artifactCelestialCompass');
  const isLanded = ship.currentPlanetID > 0;
  const isDocked = ship.currentPortID > 0;
  const compassBlockedByTowing = (ship.towingShipID ?? 0) > 0
    || (ship.beingTowedByShipID ?? 0) > 0;

  const warpDescription = getWarpDescription(directWarpAvailable, isLanded, isDocked);
  const compassDescription = getCompassDescription(
    hasCompass,
    compassAvailable,
    compassBlockedByTowing,
    isLanded,
    isDocked,
  );

  const finishMove = () => {
    setAction(null);
    onClose();
    onMoveComplete?.();
  };

  const executeWarp = async () => {
    if (!directWarpAvailable || moving) return;
    setAction('warp');
    const success = await moveShip(targetSector);
    const departurePromptOpened = useMovementStore.getState().pendingDepartureWarp !== null;
    setAction(null);
    if (success) {
      finishMove();
    } else if (departurePromptOpened) {
      onClose();
    }
  };

  const executeCompass = async () => {
    if (!compassAvailable || compassBlockedByTowing || moving) return;
    setAction('compass');
    const success = await moveShip(targetSector, false, false, '', 'NONE', true);
    const departurePromptOpened = useMovementStore.getState().pendingDepartureWarp !== null;
    setAction(null);
    if (success) {
      finishMove();
    } else if (departurePromptOpened) {
      onClose();
    }
  };

  const openStarmap = async () => {
    if (plottingRoute || moving) return;
    await plotRoute(targetSector);
    onClose();
    onOpenStarmap(targetSector);
  };

  return (
    <SectorumModal
      isOpen={isOpen}
      onClose={moving || action !== null || plottingRoute ? () => undefined : onClose}
      title="QUICK MOVE"
      eyebrow="FLIGHT COMPUTER // DESTINATION ROUTING"
      maxWidth="520px"
    >
      <div className="sectorum-quick-move-dialog">
        <div className="sectorum-quick-move-destination">
          <span className="sectorum-eyebrow">DESTINATION SECTOR</span>
          <strong className="font-mono">#{targetSector.toLocaleString()}</strong>
        </div>

        <p className="text-muted">
          Select a route for this destination. Direct warps and the Celestial Compass use their normal
          movement rules; the starmap can plot a multi-hop course.
        </p>

        <div className="sectorum-quick-move-options">
          <div className="sectorum-quick-move-option">
            <div>
              <span className="sectorum-section-subheader">DIRECT WARP</span>
              <p className="text-muted">{warpDescription}</p>
            </div>
            <SectorumButton
              variant="secondary"
              size="sm"
              disabled={!directWarpAvailable || moving || plottingRoute}
              loading={action === 'warp'}
              onClick={() => void executeWarp()}
            >
              WARP
            </SectorumButton>
          </div>

          <div className="sectorum-quick-move-option">
            <div>
              <span className="sectorum-section-subheader">CELESTIAL COMPASS</span>
              <p className="text-muted">{compassDescription}</p>
            </div>
            <SectorumButton
              variant="secondary"
              size="sm"
              disabled={!compassAvailable || compassBlockedByTowing || moving || plottingRoute}
              loading={action === 'compass'}
              onClick={() => void executeCompass()}
            >
              COMPASS
            </SectorumButton>
          </div>

          <div className="sectorum-quick-move-option">
            <div>
              <span className="sectorum-section-subheader">STARMAP COURSE</span>
              <p className="text-muted">
                Plot the shortest available course and choose autopilot options on the starmap.
              </p>
            </div>
            <SectorumButton
              variant="secondary"
              size="sm"
              disabled={moving || plottingRoute}
              loading={plottingRoute}
              onClick={() => void openStarmap()}
            >
              STARMAP
            </SectorumButton>
          </div>
        </div>

        <div className="sectorum-modal-actions">
          <SectorumButton variant="ghost" onClick={onClose} disabled={moving || action !== null || plottingRoute}>
            CANCEL
          </SectorumButton>
        </div>
      </div>
    </SectorumModal>
  );
}
