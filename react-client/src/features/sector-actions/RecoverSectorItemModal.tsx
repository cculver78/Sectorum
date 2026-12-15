import React, { useState } from 'react';
import { useDeploymentStore } from '../../stores/useDeploymentStore';
import { usePlayerStore } from '../../state/stores';
import { sectorumApi } from '../../api/client';
import { SectorumButton } from '../../components/ui/SectorumButton';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { type SectorItem, currentShipFor } from '../../models';

interface Props {
  isOpen: boolean;
  onClose: () => void;
  item: SectorItem | null;
}

export const RecoverSectorItemModal: React.FC<Props> = ({ isOpen, onClose, item }) => {
  const isDeploying = useDeploymentStore(state => state.working);
  const recoverFighters = useDeploymentStore(state => state.recoverFighters);
  const recoverMines = useDeploymentStore(state => state.recoverMines);
  const destroySectorItem = useDeploymentStore(state => state.destroySectorItem);
  const player = usePlayerStore(state => state.player);

  const [count, setCount] = useState<number>(0);

  // Initialize count when modal opens for fighters
  React.useEffect(() => {
    if (isOpen && item) {
      setCount(item.itemCount);
    }
  }, [isOpen, item]);

  if (!item || !player) return null;

  const isFighter = item.itemKey.toLowerCase().includes('fighter');
  const isBeacon = item.itemKey.toLowerCase().includes('beacon');
  const titleName = item.itemKey.toUpperCase().replace(/^ITEM/, '');
  const isOwner = item.owningPlayerName === player.playerName || (player.corporationName && item.owningCorporationName === player.corporationName);
  const canInteract = isOwner || isBeacon;

  const currentShip = player ? currentShipFor(player) : undefined;
  const missingFighterForBeacon = isBeacon && !isOwner && currentShip && currentShip.fighters < 1;

  const actionVerb = isBeacon && !isOwner ? 'DESTROY' : 'RECOVER';

  const handleRecover = async () => {
    if (!item) return;

    let success = false;
    if (isFighter) {
      if (count <= 0 || count > item.itemCount) return;
      success = await recoverFighters(sectorumApi, item.sectorItemID, count);
    } else if (item.itemKey.toLowerCase().includes('mine')) {
      success = await recoverMines(sectorumApi, item.sectorItemID);
    } else {
      success = await destroySectorItem(sectorumApi, item.sectorItemID);
    }

    if (success) {
      onClose();
    }
  };
  return (
    <SectorumModal isOpen={isOpen} onClose={onClose} title={`${actionVerb} ${titleName}`}>
      <div className="sectorum-modal-body">
        <p className="text-muted" style={{ marginBottom: '1rem' }}>
          {isOwner
            ? `You or your corporation own this ${titleName.toLowerCase()}.`
            : `This ${titleName.toLowerCase()} belongs to ${item.owningPlayerName || 'someone else'}.`}
        </p>

        {!canInteract ? (
          <div className="sectorum-alert sectorum-alert-danger">
            YOU CANNOT RECOVER ITEMS YOU DO NOT OWN.
          </div>
        ) : (
          <>
            {isFighter ? (
              <div style={{ marginBottom: '2rem' }}>
                <label style={{ display: 'block', marginBottom: '0.5rem', color: '#888', fontWeight: 'bold' }}>
                  AMOUNT TO RECOVER:
                </label>
                <div style={{ display: 'flex', alignItems: 'center', gap: '1rem' }}>
                  <input
                    type="range"
                    min="1"
                    max={item.itemCount}
                    value={count}
                    onChange={e => setCount(Number(e.target.value))}
                    className="sectorum-slider"
                    style={{ flex: 1 }}
                  />
                  <input
                    type="number"
                    min="1"
                    max={item.itemCount}
                    value={count}
                    onChange={e => setCount(Number(e.target.value))}
                    className="sectorum-input text-center"
                    style={{ width: '100px' }}
                  />
                </div>
              </div>
            ) : (
              <p style={{ color: '#fff', marginBottom: '2rem' }}>
                {isBeacon 
                  ? (isOwner ? `Recovering this beacon will return it to your ship's inventory.` : `Destroying this beacon will consume 1 turn and 1 fighter.`)
                  : `Recovering will pick up all ${item.itemCount.toLocaleString()} ${titleName.toLowerCase()}s in this stack.`}
              </p>
            )}
            
            {missingFighterForBeacon && (
              <div className="sectorum-alert sectorum-alert-danger" style={{ marginBottom: '2rem' }}>
                YOU NEED AT LEAST 1 FIGHTER TO DESTROY A BEACON.
              </div>
            )}
          </>
        )}

        <div className="sectorum-modal-actions">
          <SectorumButton variant="ghost" onClick={onClose} disabled={isDeploying}>
            CANCEL
          </SectorumButton>
          <SectorumButton
            variant={isBeacon && !isOwner ? "danger" : "primary"}
            onClick={handleRecover}
            disabled={!canInteract || isDeploying || missingFighterForBeacon || (isFighter && (count <= 0 || count > item.itemCount))}
          >
            {isDeploying ? `${actionVerb}ING...` : `${actionVerb} ITEM`}
          </SectorumButton>
        </div>
      </div>
    </SectorumModal>
  );
};
