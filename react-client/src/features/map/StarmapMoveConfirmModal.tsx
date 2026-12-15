import React from 'react';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { usePlayerStore, useSessionStore } from '../../state/stores';
import { useMapStore } from '../../state/mapStore';
import { sectorumApi } from '../../api/client';

export interface StarmapMoveConfirmModalProps {
  isOpen: boolean;
  onClose: () => void;
  onSelectWormdrive: () => void;
  onSelectAutopilot: () => void;
}

type ModalStep = 'initial' | 'checking' | 'confirm_safe' | 'confirm_blind';

export function StarmapMoveConfirmModal({
  isOpen,
  onClose,
  onSelectWormdrive,
  onSelectAutopilot,
}: StarmapMoveConfirmModalProps) {
  const { player } = usePlayerStore();
  const ship = player?.ships[String(player?.currentShipID)];
  const { selectedSectorNumber, routePath } = useMapStore();

  const [step, setStep] = React.useState<ModalStep>('initial');

  // Reset step when modal opens
  React.useEffect(() => {
    if (isOpen) {
      setStep('initial');
    }
  }, [isOpen]);

  const hasWormDrive = ship?.inventory.some((i) => i.itemKey === 'itemWormDrive') ?? false;
  const hasNavigator = ship?.inventory.some((i) => i.itemKey === 'crewNavigator') ?? false;
  const hasNebularPrism = ship?.inventory.some((i) => i.itemKey === 'artifactNebularPrism') ?? false;
  
  const hops = routePath.length;
  let wormdriveFuelCost = hops * 3;
  if (hasNavigator) wormdriveFuelCost = Math.floor(wormdriveFuelCost * 0.5);
  if (hasNebularPrism) wormdriveFuelCost = Math.floor(wormdriveFuelCost * 0.5);

  const hasFuelForWormdrive = (ship?.fuelHolds ?? 0) >= wormdriveFuelCost;

  const handleInitialWormdriveClick = async () => {
    if (hasNavigator) {
      setStep('confirm_safe');
      return;
    }

    if (!player || !selectedSectorNumber) return;

    setStep('checking');
    try {
      const sessionGuid = useSessionStore.getState().sessionGuid;
      const result = await sectorumApi.movement.doesPlayerHaveWormDriveBeaconInSector(
        player.galaxyID,
        selectedSectorNumber,
        sessionGuid
      );
      if (result === 'Y') {
        setStep('confirm_safe');
      } else {
        setStep('confirm_blind');
      }
    } catch {
      // fallback
      setStep('confirm_blind');
    }
  };

  const renderContent = () => {
    if (step === 'checking') {
      return (
        <div style={{ padding: '2rem', textAlign: 'center' }}>
          <p>Scanning destination sector for friendly beacons...</p>
        </div>
      );
    }

    if (step === 'confirm_safe' || step === 'confirm_blind') {
      const isBlind = step === 'confirm_blind';
      return (
        <div style={{ padding: '1.5rem', textAlign: 'center' }}>
          <p style={{ marginBottom: '1.5rem', fontSize: '1.125rem' }}>
            Sector {selectedSectorNumber} is {hops} {hops === 1 ? 'hop' : 'hops'} away from here and will cost {wormdriveFuelCost} fuel ore.
          </p>
          {isBlind ? (
            <div style={{ color: '#ff4444', marginBottom: '1.5rem' }}>
              <h3 style={{ margin: '0 0 0.5rem 0' }}>*** WARNING ***</h3>
              <p style={{ margin: 0 }}>You have no fighters in sector {selectedSectorNumber}.</p>
              <p style={{ margin: '0.5rem 0 0 0' }}>Jump blind?</p>
            </div>
          ) : (
            <div style={{ color: '#44aaee', marginBottom: '1.5rem' }}>
              <p style={{ margin: 0 }}>
                {hasNavigator ? 'Your Navigator has locked the WormDrive.' : 'Locating beacon pinpointed, WormDrive Locked.'}
              </p>
              <p style={{ margin: '0.5rem 0 0 0' }}>All Systems Ready, shall we engage?</p>
            </div>
          )}

          <div style={{ display: 'flex', gap: '0.5rem', justifyContent: 'center' }}>
            <button className={`sectorum-button primary ${isBlind ? 'danger' : ''}`} onClick={onSelectWormdrive}>
              YES
            </button>
            <button className="sectorum-button" onClick={onClose}>
              NO
            </button>
          </div>
        </div>
      );
    }

    // Default 'initial' step
    return (
      <div style={{ padding: '1.5rem', textAlign: 'center' }}>
        <p style={{ marginBottom: '1rem', fontSize: '1.125rem' }}>
          Start wormdrive or autopilot?
          {hasWormDrive && !hasFuelForWormdrive && (
            <span style={{ display: 'block', fontSize: '0.875rem', color: '#ffaa00', marginTop: '0.5rem' }}>
              (not enough fuel for wormdrive, need {wormdriveFuelCost})
            </span>
          )}
        </p>

        <div style={{ display: 'flex', gap: '0.5rem', justifyContent: 'center', marginTop: '2rem' }}>
          {hasWormDrive && (
            <button
              className="sectorum-button primary"
              onClick={handleInitialWormdriveClick}
              disabled={!hasFuelForWormdrive}
            >
              WORMDRIVE
            </button>
          )}
          <button className="sectorum-button primary" onClick={onSelectAutopilot}>
            AUTOPILOT
          </button>
          <button className="sectorum-button" onClick={onClose}>
            CANCEL
          </button>
        </div>
      </div>
    );
  };

  return (
    <SectorumModal isOpen={isOpen} onClose={onClose} title="CONFIRM JUMP" maxWidth="450px">
      {renderContent()}
    </SectorumModal>
  );
}
