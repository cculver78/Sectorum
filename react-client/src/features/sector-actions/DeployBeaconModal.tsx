import React, { useState } from 'react';
import { useDeploymentStore } from '../../stores/useDeploymentStore';
import { usePlayerStore, useSectorStore } from '../../state/stores';
import { currentShipFor } from '../../models';
import { getInventoryItem } from './sectorActionHelpers';
import { SectorumButton } from '../../components/ui/SectorumButton';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { sectorumApi } from '../../api/client';

interface Props {
  isOpen: boolean;
  onClose: () => void;
}

export const DeployBeaconModal: React.FC<Props> = ({ isOpen, onClose }) => {
  const player = usePlayerStore(state => state.player);
  const currentShip = player ? currentShipFor(player) : undefined;
  const isDeploying = useDeploymentStore(state => state.working);
  const deployMarkerBeacon = useDeploymentStore(state => state.deployMarkerBeacon);
  const sector = useSectorStore(state => state.sector);

  const [message, setMessage] = useState('');

  React.useEffect(() => {
    if (isOpen) setMessage('');
  }, [isOpen]);
  
  if (!player || !currentShip || !sector) return null;

  const handleDeploy = async () => {
    const beacon = getInventoryItem(currentShip, 'itemMarkerBeacon');
    if (!beacon) return;
    
    const success = await deployMarkerBeacon(sectorumApi, beacon.inventoryID, message);
    if (success) {
      onClose();
    }
  };

  const beaconItem = getInventoryItem(currentShip, 'itemMarkerBeacon');
  const hasBeacon = beaconItem && beaconItem.count > 0;
  const inRestrictedSpace = sector.territoryID === 1 || sector.territoryID === 2; // Imperial or Safe Zone
  
  const existingBeacon = sector.sectorItems.find(item => item.itemKey.toLowerCase().includes('markerbeacon') && item.itemCount > 0);

  return (
    <SectorumModal isOpen={isOpen} onClose={onClose} title="DEPLOY BEACON">
      <div className="sectorum-modal-body text-center">
        {existingBeacon ? (
          <div className="sectorum-alert sectorum-alert-danger">
            A BEACON IS ALREADY DEPLOYED IN THIS SECTOR. YOU MUST DESTROY IT FIRST.
          </div>
        ) : inRestrictedSpace ? (
          <div className="sectorum-alert sectorum-alert-danger">
            CANNOT DEPLOY BEACON IN IMPERIAL SPACE OR SAFE ZONES
          </div>
        ) : !hasBeacon ? (
          <div className="sectorum-alert sectorum-alert-warning">
            REQUIRES MARKER BEACON
          </div>
        ) : (
          <>
            <div style={{ marginBottom: '2rem', textAlign: 'left' }}>
              <label style={{ display: 'block', marginBottom: '0.5rem', color: '#888', fontWeight: 'bold' }}>
                ENTER MESSAGE:
              </label>
              <input 
                type="text" 
                className="sectorum-input" 
                value={message} 
                onChange={e => setMessage(e.target.value)} 
                maxLength={40}
                style={{ width: '100%', padding: '0.5rem' }}
              />
            </div>
            
            <div className="sectorum-modal-actions">
              <SectorumButton variant="ghost" onClick={onClose} disabled={isDeploying}>
                CANCEL
              </SectorumButton>
              <SectorumButton variant="primary" onClick={handleDeploy} disabled={isDeploying || !message.trim()}>
                {isDeploying ? 'DEPLOYING...' : 'DONE'}
              </SectorumButton>
            </div>
          </>
        )}
      </div>
    </SectorumModal>
  );
};
