import React from 'react';
import { SectorumModal } from '../ui/SectorumModal';
import { useMovementStore } from '../../state/movementStore';
import { usePortStore } from '../../state/portStore';
import { usePlanetStore } from '../../state/planetStore';
import { useMapStore } from '../../state/mapStore';

export interface PendingDepartureModalProps {
  onWarpComplete?: () => void;
}

export const PendingDepartureModal: React.FC<PendingDepartureModalProps> = ({ onWarpComplete }) => {
  const pendingDepartureWarp = useMovementStore((state) => state.pendingDepartureWarp);
  const cancelDepartureWarp = useMovementStore((state) => state.cancelDepartureWarp);
  const moveShip = useMovementStore((state) => state.moveShip);
  const { disembark } = usePortStore();
  const { launch } = usePlanetStore();

  const isCompass = Boolean(pendingDepartureWarp?.usingCompass);
  const isPort = pendingDepartureWarp?.type === 'port';
  const actionWord = isCompass ? 'jump' : 'warp';
  const departWord = isPort ? 'disembark' : 'leave the planet';
  const actionButtonText = `${isPort ? 'DISEMBARK' : 'LEAVE PLANET'} & ${isCompass ? 'JUMP' : 'WARP'}`;

  const confirmDepartureWarp = async () => {
    if (!pendingDepartureWarp) return;
    const { type, toSector, usingWormDrive = false, usingAutopilot, pathStr, apMode, allowRedSectors, requestedDestinationSector } = pendingDepartureWarp;
    cancelDepartureWarp();

    let departed = false;
    if (type === 'port') {
      departed = await disembark();
    } else {
      departed = await launch();
    }

    if (!departed) {
      // Disembark/launch failed — don't attempt the warp
      useMapStore.getState().clearRoute();
      return;
    }

    const resumeMove = usingAutopilot || allowRedSectors || requestedDestinationSector;
    const movementPromise = resumeMove
      ? moveShip(toSector, usingWormDrive, usingAutopilot, pathStr, apMode, isCompass, true, false, allowRedSectors, requestedDestinationSector)
      : moveShip(toSector, usingWormDrive, usingAutopilot, pathStr, apMode, isCompass, true);

    void movementPromise.then((success) => {
      const movementState = useMovementStore.getState();
      if (movementState.dangerSectorPrompt || (usingAutopilot && (movementState.entryPrompt || movementState.autopilotHalt))) {
        // StarmapView owns the autopilot continuation modal. Keep the route
        // intact while an entry decision or execution halt is pending.
        return;
      }
      useMapStore.getState().clearRoute();
      if (success) {
        onWarpComplete?.();
      }
    });
  };

  return (
    <SectorumModal
      isOpen={pendingDepartureWarp !== null}
      onClose={cancelDepartureWarp}
      title="MOVEMENT BLOCKED"
      eyebrow="FLIGHT COMPUTER"
      maxWidth="460px"
    >
      <div className="sectorum-modal-body">
        <p className="text-bright">
          You cannot {actionWord} while {isPort ? 'docked at a port' : 'landed on a planet'}.
        </p>
        <p className="text-muted" style={{ marginBottom: '1rem' }}>
          Would you like to {departWord} and proceed to Sector #{pendingDepartureWarp?.toSector}?
        </p>
        <div className="sectorum-modal-actions" style={{ justifyContent: 'center' }}>
          <button
            className="sectorum-btn sectorum-btn-primary"
            onClick={() => void confirmDepartureWarp()}
          >
            {actionButtonText}
          </button>
          <button className="sectorum-btn sectorum-btn-ghost" onClick={cancelDepartureWarp}>
            CANCEL
          </button>
        </div>
      </div>
    </SectorumModal>
  );
};
