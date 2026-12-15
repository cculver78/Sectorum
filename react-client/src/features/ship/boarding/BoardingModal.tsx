import React, { useState } from 'react';
import { Ship } from '../../../models';
import { SectorumModal } from '../../../components/ui/SectorumModal';
import { SectorumButton as Button } from '../../../components/ui/SectorumButton';
import { useShipOpsStore } from '../../../stores/useShipOpsStore';
import { usePlayerStore } from '../../../state/stores';
import { sectorumApi } from '../../../api/client';

interface BoardingModalProps {
  ship: Ship;
  onClose: () => void;
}

export const BoardingModal: React.FC<BoardingModalProps> = ({ ship, onClose }) => {
  const [password, setPassword] = useState('');
  const [claimAsCorporate, setClaimAsCorporate] = useState(ship.owningCorporationID > 0 ? 1 : 0);
  const shipOps = useShipOpsStore();
  const player = usePlayerStore((state) => state.player);
  const api = sectorumApi;

  const personallyOwned = ship.owningCorporationID === 0 && Boolean(player?.playerID && ship.owningPlayerID === player.playerID);
  const corporateOwned = ship.owningCorporationID > 0 && Boolean(player?.corporationID && ship.owningCorporationID === player.corporationID);
  const isAuthorizedOwner = personallyOwned || corporateOwned;

  const handleBoard = async (asCorporate: number) => {
    const success = await shipOps.boardShip(
      api,
      ship.shipID,
      isAuthorizedOwner ? '' : password,
      asCorporate,
    );
    if (success) {
      onClose();
    }
  };

  if (isAuthorizedOwner) {
    const ownerDescription = corporateOwned
      ? (ship.owningCorporationName ? `the ${ship.owningCorporationName} corporation` : 'your corporation')
      : (player?.playerName ? `${player.playerName} personally` : 'you personally');
    const canChangeClaim = Boolean(player?.corporationID && player.corporationID > 0);
    const switchClaimLabel = corporateOwned ? 'CLAIM PERSONAL' : 'CLAIM CORPORATE';

    return (
      <SectorumModal isOpen={true} title={`BOARD ${ship.shipName}`} onClose={onClose}>
        <div style={{ display: 'flex', flexDirection: 'column', gap: '1rem' }}>
          <div style={{ fontSize: '0.875rem', lineHeight: '1.6' }}>
            This vessel belongs to <strong style={{ color: 'white' }}>{ownerDescription}</strong>. No password is required because you are an authorized owner.
          </div>
          <div style={{ fontSize: '0.8125rem', color: 'rgba(42,246,255,0.7)', lineHeight: '1.5' }}>
            Board keeps its current ownership and password. Changing ownership clears the password.
          </div>

          <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '0.5rem', marginTop: '1rem' }}>
            <Button variant="secondary" onClick={onClose} disabled={shipOps.working}>
              CANCEL
            </Button>
            {canChangeClaim && (
              <Button
                variant="warning"
                onClick={() => handleBoard(corporateOwned ? 0 : 1)}
                disabled={shipOps.working}
              >
                {shipOps.working ? 'CLAIMING...' : switchClaimLabel}
              </Button>
            )}
            <Button
              onClick={() => handleBoard(corporateOwned ? 1 : 0)}
              disabled={shipOps.working}
            >
              {shipOps.working ? 'BOARDING...' : 'BOARD'}
            </Button>
          </div>
        </div>
      </SectorumModal>
    );
  }

  const canClaimCorporate = Boolean(player?.corporationID && player.corporationID > 0);
  const requiresPassword = Boolean(ship.password) && !ship.disabled;

  return (
    <SectorumModal isOpen={true} title={`BOARD ${ship.shipName}`} onClose={onClose}>
      <div style={{ display: 'flex', flexDirection: 'column', gap: '1rem' }}>
        <div style={{ fontSize: '0.875rem' }}>
          You are attempting to board and take control of <strong style={{ color: 'white' }}>{ship.shipName}</strong>.
        </div>

        {requiresPassword && (
          <div style={{ display: 'flex', flexDirection: 'column', gap: '0.25rem' }}>
            <label style={{ fontSize: '0.75rem', textTransform: 'uppercase', color: 'rgba(42,246,255,0.7)', marginBottom: '0.25rem' }}>
              ACCESS CODE (IF REQUIRED)
            </label>
            <input
              type="password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              style={{
                display: 'block',
                width: '100%',
                backgroundColor: '#0f172a',
                border: '1px solid rgba(42,246,255,0.5)',
                padding: '0.5rem',
                borderRadius: '0.25rem',
                color: 'white',
                outline: 'none',
              }}
              maxLength={10}
              autoComplete="off"
            />
          </div>
        )}

        {canClaimCorporate && (
          <div style={{ display: 'flex', flexDirection: 'column', gap: '0.25rem', marginTop: '0.75rem' }}>
            <label style={{ fontSize: '0.75rem', textTransform: 'uppercase', color: 'rgba(42,246,255,0.7)', marginBottom: '0.25rem' }}>
              CLAIM AS
            </label>
            <select
              value={claimAsCorporate}
              onChange={(e) => setClaimAsCorporate(parseInt(e.target.value, 10))}
              style={{
                display: 'block',
                width: '100%',
                backgroundColor: '#0f172a',
                border: '1px solid rgba(42,246,255,0.5)',
                padding: '0.5rem',
                borderRadius: '0.25rem',
                color: 'white',
                outline: 'none',
              }}
            >
              <option value={0}>PERSONAL PROPERTY</option>
              <option value={1}>CORPORATE ASSET</option>
            </select>
          </div>
        )}

        <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '0.5rem', marginTop: '1rem' }}>
          <Button variant="secondary" onClick={onClose} disabled={shipOps.working}>
            CANCEL
          </Button>
          <Button onClick={() => handleBoard(claimAsCorporate)} disabled={shipOps.working}>
            {shipOps.working ? 'BOARDING...' : 'CONFIRM BOARD'}
          </Button>
        </div>
      </div>
    </SectorumModal>
  );
};
