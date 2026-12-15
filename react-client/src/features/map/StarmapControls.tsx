import React, { useState } from 'react';
import { useMapStore } from '../../state/mapStore';
import { usePlayerStore } from '../../state/stores';
import { useMovementStore } from '../../state/movementStore';
import { SectorumButton, SectorumIconButton } from '../../components/ui';

export interface StarmapControlsProps {
  mode?: 'Core' | 'OuterRim';
  onCenterOnShip: () => void;
  onOpenEnterSector: () => void;
  onOpenSearchNote: () => void;
  onPlotRouteClick: () => void;
  onRouteToSector: (sectorNumber: number) => void | Promise<void>;
  onZoomIn: () => void;
  onZoomOut: () => void;
  showStars: boolean;
  onToggleStars: () => void;
  namingModeActive: boolean;
  onExitNamingMode: () => void;
  isTraveling?: boolean;
}

export function StarmapControls({
  mode = 'Core',
  onCenterOnShip,
  onOpenEnterSector,
  onOpenSearchNote,
  onPlotRouteClick,
  onRouteToSector,
  onZoomIn,
  onZoomOut,
  showStars,
  onToggleStars,
  namingModeActive,
  onExitNamingMode,
  isTraveling = false,
}: StarmapControlsProps) {
  const { player } = usePlayerStore();
  const { selectedSectorNumber, plotRoute, clearRoute, routePath, isLoading } = useMapStore();
  const isMoving = useMovementStore((state) => state.moving);
  const [sectorInput, setSectorInput] = useState('');
  const [sectorInputError, setSectorInputError] = useState('');
  const currentSectorNumber = mode === 'OuterRim' ? player?.currentOuterRimSectorNumber : player?.currentSectorNumber;

  const handlePlotRoute = async () => {
    if (selectedSectorNumber) {
      await plotRoute(selectedSectorNumber);
      onPlotRouteClick();
    }
  };

  const handleSectorInputSubmit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const targetSector = Number.parseInt(sectorInput, 10);

    if (!Number.isSafeInteger(targetSector) || targetSector <= 0) {
      setSectorInputError('Enter a valid destination sector.');
      return;
    }

    if (targetSector === currentSectorNumber) {
      setSectorInputError('Your ship is already in that sector.');
      return;
    }

    setSectorInputError('');
    try {
      await onRouteToSector(targetSector);
      setSectorInput('');
    } catch {
      setSectorInputError('The route could not be plotted.');
    }
  };

  return (
    <div className="starmap-controls">
      <div className="control-group">
        <SectorumButton
          className="starmap-control-button"
          variant="primary"
          size="sm"
          onClick={onCenterOnShip}
        >
          CENTER ON SHIP
        </SectorumButton>

        {mode === 'Core' && (
          routePath.length > 0 ? (
            <SectorumButton className="starmap-control-button" variant="danger" size="sm" onClick={clearRoute}>
              CLEAR ROUTE
            </SectorumButton>
          ) : (
            <SectorumButton
              className="starmap-control-button"
              variant="secondary"
              size="sm"
              onClick={handlePlotRoute}
              disabled={isLoading || isMoving || !selectedSectorNumber || selectedSectorNumber === currentSectorNumber}
            >
              PLOT ROUTE
            </SectorumButton>
          )
        )}

        {mode === 'Core' && <SectorumButton className="starmap-control-button" variant="secondary" size="sm" onClick={onToggleStars}>
          STARS: {showStars ? 'ON' : 'OFF'}
        </SectorumButton>}
        {mode === 'Core' && namingModeActive && (
          <SectorumButton className="starmap-control-button" variant="danger" size="sm" onClick={onExitNamingMode}>
            EXIT STAR NAMING MODE
          </SectorumButton>
        )}

        <form className="starmap-sector-entry" onSubmit={handleSectorInputSubmit}>
          <label htmlFor="starmap-sector-number">{mode === 'OuterRim' ? 'LOCAL SECTOR #' : 'SECTOR #'}</label>
          <div className="starmap-sector-entry-row">
            <input
              id="starmap-sector-number"
              className="sectorum-input font-mono"
              type="text"
              inputMode="numeric"
              pattern="[0-9]*"
              value={sectorInput}
              onChange={(event) => {
                setSectorInput(event.target.value.replace(/\D/g, ''));
                setSectorInputError('');
              }}
              placeholder="Enter sector"
              aria-invalid={Boolean(sectorInputError)}
              aria-describedby={sectorInputError ? 'starmap-sector-number-error' : undefined}
            />
            <SectorumButton
              type="submit"
              variant="primary"
              size="sm"
              disabled={!sectorInput || isLoading || isMoving || isTraveling}
            >
              GO
            </SectorumButton>
          </div>
          {sectorInputError && (
            <span id="starmap-sector-number-error" className="starmap-sector-entry-error" role="alert">
              {sectorInputError}
            </span>
          )}
        </form>

        {mode === 'Core' && <SectorumIconButton
          className="starmap-icon-control"
          onClick={onOpenEnterSector}
          aria-label="Open keypad sector entry"
          title="Open keypad sector entry"
        >
          #
        </SectorumIconButton>}
        {mode === 'Core' && <SectorumIconButton
          className="starmap-icon-control"
          onClick={onOpenSearchNote}
          aria-label="Search map notes"
          title="Search map notes"
        >
          <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" style={{ width: '20px', height: '20px' }}>
            <circle cx="11" cy="11" r="8"></circle>
            <line x1="21" y1="21" x2="16.65" y2="16.65"></line>
          </svg>
        </SectorumIconButton>}
      </div>

      <div className="starmap-utility-rail" aria-label="Starmap controls">
        <SectorumIconButton className="starmap-zoom-control" onClick={onZoomIn} aria-label="Zoom in" title="Zoom in">+</SectorumIconButton>
        <SectorumIconButton className="starmap-zoom-control" onClick={onZoomOut} aria-label="Zoom out" title="Zoom out">−</SectorumIconButton>
      </div>
    </div>
  );
}
