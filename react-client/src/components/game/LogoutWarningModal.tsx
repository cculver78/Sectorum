import React, { useState, useEffect, useCallback } from 'react';
import type { Player, Sector, Ship } from '../../models';
import { SectorumModal } from '../ui/SectorumModal';
import { SectorumButton } from '../ui/SectorumButton';
import { sectorumApi } from '../../api/client';
import { isPositiveIntegerResponse } from '../../api/protocolCodes';
import { usePlayerStore, useSessionStore } from '../../state/stores';
import { useNoticeStore } from '../../state/noticeStore';

export interface LogoutWarningModalProps {
  show: boolean;
  action: 'logout' | 'leave';
  player: Player;
  ship: Ship;
  sector: Sector;
  onProceed: () => void;
  onCancel: () => void;
}

export const LogoutWarningModal: React.FC<LogoutWarningModalProps> = ({
  show,
  action,
  player,
  ship,
  sector,
  onProceed,
  onCancel,
}) => {
  const [step, setStep] = useState<'none' | 'imperial_warning' | 'cloak_prompt'>('none');
  const [working, setWorking] = useState(false);
  const sessionGuid = useSessionStore((state) => state.sessionGuid);

  const checkCloak = useCallback(() => {
    const hasCloak = ship.inventory.some(item => item.itemKey === 'itemCloakingDevice');
    const canCloak = hasCloak && !ship.beingTowedByShipID; // && player.turnsLeft >= 2

    // Note: old client checked if player had enough turns for cloak
    if (canCloak) {
      setStep('cloak_prompt');
    } else {
      onProceed();
    }
  }, [onProceed, ship]);

  useEffect(() => {
    if (!show) {
      setStep('none');
      return;
    }

    const isImperialSpace = sector.territoryID === 1; // Assuming 1 is Imperial
    const heavilyArmed = ship.fighters > 99;
    const isEvil = player.alignment < 0;

    const needsImperialWarning = isImperialSpace && (heavilyArmed || isEvil);

    if (needsImperialWarning) {
      setStep('imperial_warning');
    } else {
      checkCloak();
    }
  }, [checkCloak, player, sector, ship, show]);

  const handleConfirmImperial = () => {
    checkCloak();
  };

  const handleActivateCloakAndProceed = async () => {
    setWorking(true);
    try {
      const result = await sectorumApi.ship.activateCloakingDevice(
        player.galaxyID,
        ship.shipID,
        sessionGuid,
      );
      if (!isPositiveIntegerResponse(result)) {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'CLOAKING FAILED',
          message: 'The cloaking device was not activated. Logout has been cancelled.',
          raw: result,
        });
        setWorking(false);
        return;
      }
      await usePlayerStore.getState().load(player.galaxyID);
    } catch (e) {
      console.error('Failed to activate cloak', e);
      setWorking(false);
      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'CLOAKING FAILED',
        message: 'The cloaking device was not activated. Logout has been cancelled.',
      });
      return;
    }
    setWorking(false);
    onProceed();
  };

  const handleSkipCloak = () => {
    onProceed();
  };

  if (step === 'none') return null;

  if (step === 'imperial_warning') {
    const heavilyArmed = ship.fighters > 99;
    const msg = heavilyArmed
      ? `You are too heavily armed. You will be towed from Imperial Space overnight if you do this.\n\nAre you sure you want to ${action === 'logout' ? 'log out' : 'leave'}?`
      : `As an evil player, you will face consequences for ${action === 'logout' ? 'logging out' : 'staying overnight'} in Imperial Space.\n\nAre you sure you want to proceed?`;

    return (
      <SectorumModal isOpen={show} onClose={onCancel} title="WARNING">
        <div style={{ padding: '1rem', whiteSpace: 'pre-line', textAlign: 'center' }}>
          <p>{msg}</p>
          <div style={{ display: 'flex', justifyContent: 'center', gap: '1rem', marginTop: '2rem' }}>
            <SectorumButton variant="primary" onClick={handleConfirmImperial}>
              CONFIRM
            </SectorumButton>
            <SectorumButton variant="secondary" onClick={onCancel}>
              CANCEL
            </SectorumButton>
          </div>
        </div>
      </SectorumModal>
    );
  }

  if (step === 'cloak_prompt') {
    return (
      <SectorumModal isOpen={show} onClose={onCancel} title="ACTIVATE CLOAKING?">
        <div style={{ padding: '1rem', textAlign: 'center' }}>
          <p>You have a cloaking device. Would you like to activate it before {action === 'logout' ? 'logging out' : 'leaving'}?</p>
          <div style={{ display: 'flex', justifyContent: 'center', gap: '1rem', marginTop: '2rem' }}>
            <SectorumButton variant="primary" onClick={handleActivateCloakAndProceed} disabled={working}>
              YES
            </SectorumButton>
            <SectorumButton variant="secondary" onClick={handleSkipCloak} disabled={working}>
              NO
            </SectorumButton>
          </div>
        </div>
      </SectorumModal>
    );
  }

  return null;
};
