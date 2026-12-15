import React from 'react';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { useMapStore } from '../../state/mapStore';

export interface StarmapAutopilotModalProps {
  isOpen: boolean;
  onClose: () => void;
  onSelectExpress: (allowRedSectors: boolean) => void | Promise<void>;
  onSelectStandard: (allowRedSectors: boolean) => void | Promise<void>;
}

export function StarmapAutopilotModal({
  isOpen,
  onClose,
  onSelectExpress,
  onSelectStandard,
}: StarmapAutopilotModalProps) {
  const { selectedSectorNumber, mapNotes } = useMapStore();
  const [allowRedSectors, setAllowRedSectors] = React.useState(false);
  const [finalDangerConfirmed, setFinalDangerConfirmed] = React.useState(false);
  const [isSelecting, setIsSelecting] = React.useState(false);
  const finalDestinationIsDanger = Boolean(selectedSectorNumber && mapNotes[selectedSectorNumber]?.badSector);

  React.useEffect(() => {
    if (isOpen) {
      setAllowRedSectors(useMapStore.getState().routeAllowRedSectors);
      setFinalDangerConfirmed(false);
      setIsSelecting(false);
    }
  }, [isOpen]);

  const selectMode = async (handler: (allowRedSectors: boolean) => void | Promise<void>) => {
    if (finalDestinationIsDanger && !finalDangerConfirmed) return;
    setIsSelecting(true);
    try {
      await handler(allowRedSectors);
    } finally {
      setIsSelecting(false);
    }
  };

  return (
    <SectorumModal isOpen={isOpen} onClose={onClose} title="CONFIRM" maxWidth="600px">
      <div style={{ padding: '1.5rem', textAlign: 'center' }}>
        <p style={{ marginBottom: '1.5rem', fontSize: '1.125rem' }}>
          Engage autopilot? Autopilot will disengage if enemy mines, fighters, ion cannons, or navhaz are found.
        </p>

        <div style={{ marginBottom: '2rem', textAlign: 'left', background: 'rgba(0,0,0,0.3)', padding: '1rem', borderRadius: '4px' }}>
          <p style={{ margin: '0 0 0.5rem 0' }}>
            <strong style={{ color: '#44aaee' }}>EXPRESS:</strong> Skip over planets, ports and enemy ships.
          </p>
          <p style={{ margin: '0' }}>
            <strong style={{ color: '#44aaee' }}>STANDARD:</strong> Stop for planets, ports and enemy ships.
          </p>
        </div>

        <label style={{ display: 'flex', alignItems: 'flex-start', gap: '0.6rem', textAlign: 'left', marginBottom: '1rem', cursor: isSelecting ? 'default' : 'pointer' }}>
          <input
            type="checkbox"
            checked={allowRedSectors}
            disabled={isSelecting}
            onChange={(event) => setAllowRedSectors(event.target.checked)}
          />
          <span>
            <strong>USE RED SECTORS</strong>
            <br />
            <span style={{ color: 'var(--sectorum-text-muted)', fontSize: '0.875rem' }}>
              Allow intermediate sectors marked DANGER in your map notes for this route only.
            </span>
          </span>
        </label>

        {finalDestinationIsDanger && (
          <label style={{ display: 'flex', alignItems: 'flex-start', gap: '0.6rem', textAlign: 'left', marginBottom: '1.5rem', color: '#ff7777', cursor: isSelecting ? 'default' : 'pointer' }}>
            <input
              type="checkbox"
              checked={finalDangerConfirmed}
              disabled={isSelecting}
              onChange={(event) => setFinalDangerConfirmed(event.target.checked)}
            />
            <span>
              <strong>CONFIRM FINAL DANGER DESTINATION</strong>
              <br />
              <span style={{ fontSize: '0.875rem' }}>
                Sector #{selectedSectorNumber} is explicitly marked DANGER. I selected this sector as my destination.
              </span>
            </span>
          </label>
        )}

        <div style={{ display: 'flex', gap: '0.5rem', justifyContent: 'center' }}>
          <button className="sectorum-button primary" disabled={isSelecting || (finalDestinationIsDanger && !finalDangerConfirmed)} onClick={() => void selectMode(onSelectExpress)}>
            EXPRESS
          </button>
          <button className="sectorum-button primary" disabled={isSelecting || (finalDestinationIsDanger && !finalDangerConfirmed)} onClick={() => void selectMode(onSelectStandard)}>
            STANDARD
          </button>
          <button className="sectorum-button" disabled={isSelecting} onClick={onClose}>
            CANCEL
          </button>
        </div>
      </div>
    </SectorumModal>
  );
}
