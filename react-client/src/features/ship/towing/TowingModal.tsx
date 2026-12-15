import React, { useState } from 'react';
import { Ship } from '../../../models';
import { SectorumModal } from '../../../components/ui/SectorumModal';
import { SectorumButton as Button } from '../../../components/ui/SectorumButton';
import { useShipOpsStore } from '../../../stores/useShipOpsStore';
import { usePlayerStore } from '../../../state/stores';
import { sectorumApi } from '../../../api/client';

interface TowingModalProps {
  ship: Ship;
  onClose: () => void;
}

export const TowingModal: React.FC<TowingModalProps> = ({ ship, onClose }) => {
  const [password, setPassword] = useState('');
  const shipOps = useShipOpsStore();
  const player = usePlayerStore((state) => state.player);
  const api = sectorumApi;

  const isCorporateOwner = ship.owningCorporationID > 0 && Boolean(player?.corporationID && ship.owningCorporationID === player.corporationID);
  const isPersonalOwner = ship.owningCorporationID === 0 && Boolean(player?.playerID && ship.owningPlayerID === player.playerID);
  const requiresPassword = Boolean(ship.password) && !ship.disabled && !isCorporateOwner && !isPersonalOwner;

  const handleTow = async () => {
    const success = await shipOps.towShip(api, ship.shipID, requiresPassword ? password : '');
    if (success) {
      onClose();
    }
  };

  return (
    <SectorumModal isOpen={true} title={`TOW ${ship.shipName}`} onClose={onClose}>
      <div style={{ display: 'flex', flexDirection: 'column', gap: '1rem' }}>
        <div className="text-sm">
          You are preparing to attach tow cables to <strong>{ship.shipName}</strong>. 
          Your movement speed will be reduced.
        </div>

        {requiresPassword && (
          <div style={{ display: 'flex', flexDirection: 'column', gap: '0.25rem' }}>
            <label className="text-xs uppercase text-sectorum-primary/70">ACCESS CODE (IF REQUIRED)</label>
            <input 
              type="password" 
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              className="sectorum-input"
              maxLength={10}
            />
          </div>
        )}

        <div className="sectorum-modal-actions">
          <Button variant="secondary" onClick={onClose} disabled={shipOps.working}>
            CANCEL
          </Button>
          <Button variant="primary" onClick={handleTow} disabled={shipOps.working}>
            {shipOps.working ? 'TOWING...' : 'INITIATE TOW'}
          </Button>
        </div>
      </div>
    </SectorumModal>
  );
};
