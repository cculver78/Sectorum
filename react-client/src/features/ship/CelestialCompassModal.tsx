import React, { useMemo, useState } from 'react';
import type { Ship, VisitedSectorData } from '../../models';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { SectorumButton as Button } from '../../components/ui/SectorumButton';
import { useMovementStore } from '../../state/movementStore';
import { useNoticeStore } from '../../state/noticeStore';

interface CelestialCompassModalProps {
  ship: Ship;
  visitedSectors: VisitedSectorData[];
  onClose: () => void;
  onComplete: () => void;
}

export function CelestialCompassModal({ ship, visitedSectors, onClose, onComplete }: CelestialCompassModalProps) {
  const moveShip = useMovementStore((state) => state.moveShip);
  const moving = useMovementStore((state) => state.moving);
  const [targetSector, setTargetSector] = useState('');

  const knownSectorNumbers = useMemo(
    () => [...new Set(visitedSectors.map((sector) => sector.sectorNumber).filter((number) => number > 0))].sort((a, b) => a - b),
    [visitedSectors],
  );

  const activateCompass = async () => {
    const target = Number.parseInt(targetSector, 10);
    if (!Number.isInteger(target) || target <= 0) {
      useNoticeStore.getState().addNotice({
        type: 'warning',
        title: 'INVALID DESTINATION',
        message: 'Enter a valid known sector number.',
      });
      return;
    }

    if (target === ship.currentSectorNumber) {
      useNoticeStore.getState().addNotice({
        type: 'info',
        title: 'ALREADY IN SECTOR',
        message: 'Your ship is already in that sector.',
      });
      return;
    }

    if (!knownSectorNumbers.includes(target)) {
      useNoticeStore.getState().addNotice({
        type: 'warning',
        title: 'UNKNOWN SECTOR',
        message: 'The Celestial Compass can only reach sectors you have already visited.',
      });
      return;
    }

    const success = await moveShip(target, false, false, '', 'NONE', true);
    if (success) {
      onClose();
      onComplete();
    }
  };

  return (
    <SectorumModal isOpen={true} onClose={onClose} title="Celestial Compass" eyebrow="NAVIGATION ARTIFACT">
      <div style={{ display: 'flex', flexDirection: 'column', gap: '1rem' }}>
        <p className="sectorum-transfer-instruction">
          Enter a sector you have already visited. The Compass bypasses normal warp adjacency and consumes the normal warp turn cost, but no fuel.
        </p>
        <label className="sectorum-form-field">
          <span className="sectorum-form-label">DESTINATION SECTOR</span>
          <input
            className="sectorum-input"
            type="number"
            min="1"
            list="celestial-compass-known-sectors"
            value={targetSector}
            onChange={(event) => setTargetSector(event.target.value)}
            autoFocus
          />
          <datalist id="celestial-compass-known-sectors">
            {knownSectorNumbers.map((sectorNumber) => <option key={sectorNumber} value={sectorNumber} />)}
          </datalist>
        </label>
        <div className="sectorum-text-muted font-mono">
          KNOWN DESTINATIONS: {knownSectorNumbers.length.toLocaleString()}
        </div>
        <div className="sectorum-modal-actions">
          <Button variant="secondary" onClick={onClose} disabled={moving}>CANCEL</Button>
          <Button variant="primary" onClick={() => void activateCompass()} disabled={moving || knownSectorNumbers.length === 0}>
            {moving ? 'WARPING...' : 'ACTIVATE COMPASS'}
          </Button>
        </div>
      </div>
    </SectorumModal>
  );
}
