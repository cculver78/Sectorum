import React, { useState } from 'react';
import { usePlayerStore, useSectorStore, useSessionStore } from '../../state/stores';
import { currentShipFor } from '../../models';
import { SectorumButton } from '../../components/ui/SectorumButton';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { sectorumApi } from '../../api/client';
import { isPositiveIntegerResponse } from '../../api/protocolCodes';
import { useNoticeStore } from '../../state/noticeStore';

interface Props {
  isOpen: boolean;
  onClose: () => void;
}

export const ActivateCloakModal: React.FC<Props> = ({ isOpen, onClose }) => {
  const player = usePlayerStore(state => state.player);
  const currentShip = player ? currentShipFor(player) : undefined;
  const sector = useSectorStore(state => state.sector);
  const sessionGuid = useSessionStore(state => state.sessionGuid);
  const logout = useSessionStore(state => state.logout);

  const [working, setWorking] = useState(false);

  if (!player || !currentShip || !sector) return null;

  const handleActivateCloak = async () => {
    setWorking(true);
    try {
      const result = await sectorumApi.ship.activateCloakingDevice(
        player.galaxyID,
        currentShip.shipID,
        sessionGuid,
      );
      if (!isPositiveIntegerResponse(result)) {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'CLOAKING FAILED',
          message: 'The cloaking device was not consumed and the ship remains visible.',
          raw: result,
        });
        setWorking(false);
        return;
      }
      logout();
    } catch (e) {
      console.error('Failed to activate cloak', e);
      setWorking(false);
      onClose();
    }
  };

  return (
    <SectorumModal isOpen={isOpen} onClose={onClose} title="ACTIVATE CLOAKING DEVICE">
      <div className="sectorum-modal-body text-center">
        <p style={{ marginBottom: '2rem', fontSize: '1.1rem' }}>
          Would you like to activate your cloak and exit to the galaxy selection screen?
        </p>
        <p className="text-muted" style={{ marginBottom: '2rem' }}>
          You will remain safely hidden from scanners while offline.
        </p>

        <div className="sectorum-modal-actions" style={{ justifyContent: 'center' }}>
          <SectorumButton variant="ghost" onClick={onClose} disabled={working}>
            CANCEL
          </SectorumButton>
          <SectorumButton variant="primary" onClick={handleActivateCloak} disabled={working}>
            {working ? 'ACTIVATING...' : 'ACTIVATE & EXIT'}
          </SectorumButton>
        </div>
      </div>
    </SectorumModal>
  );
};
