import React from 'react';
import { SectorumConfirmModal } from '../ui/SectorumConfirmModal';
import { useMovementStore } from '../../state/movementStore';

export function NavSentinelModal() {
  const { navSentinelDanger, clearNavSentinelDanger, moveShip, moving } = useMovementStore();

  if (!navSentinelDanger) return null;

  const handleProceed = async () => {
    await moveShip(
      navSentinelDanger.sectorNumber,
      false, // wormDrive
      false, // autopilot
      '', // pathStr
      'NONE', // apMode
      false, // compass
      false, // skipDepartureCheck
      true, // skipNavSentinelCheck
    );
    clearNavSentinelDanger();
  };

  const handleAbort = () => {
    clearNavSentinelDanger();
  };

  return (
    <SectorumConfirmModal
      isOpen={!!navSentinelDanger}
      title="NAV SENTINEL ALERT"
      message={navSentinelDanger.warningText}
      confirmLabel="Proceed to Warp"
      onConfirm={handleProceed}
      onCancel={handleAbort}
      confirmVariant="danger"
      loading={moving}
    />
  );
}
