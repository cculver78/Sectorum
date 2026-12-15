import React, { useEffect, useState } from 'react';
import { useDeploymentStore } from '../../stores/useDeploymentStore';
import { useGalaxyStore, usePlayerStore, useSectorStore } from '../../state/stores';
import { currentShipFor } from '../../models';
import {
  calculateSentryMineDetonation,
  getInventoryCount,
  getMineCountInSector,
  getMineSectorLimit,
} from './sectorActionHelpers';
import { SectorumButton } from '../../components/ui/SectorumButton';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { sectorumApi } from '../../api/client';

interface Props {
  isOpen: boolean;
  onClose: () => void;
  mineType: 'itemSentryMine' | 'itemTrackingMine';
}

export const DeployMinesModal: React.FC<Props> = ({ isOpen, onClose, mineType }) => {
  const player = usePlayerStore(state => state.player);
  const currentShip = player ? currentShipFor(player) : undefined;
  const isDeploying = useDeploymentStore(state => state.working);
  const deployMines = useDeploymentStore(state => state.deployMines);
  const sector = useSectorStore(state => state.sector);
  const galaxy = useGalaxyStore(state => state.galaxies.find(item => item.galaxyID === state.activeGalaxyId));

  const [amount, setAmount] = useState<number>(0);
  const [ownership, setOwnership] = useState<'personal' | 'corporate'>('personal');

  const minesOnShip = currentShip ? getInventoryCount(currentShip, mineType) : 0;
  const configuredMineLimit = Number(galaxy?.properties.maxMinesPerSector);
  const maxMinesPerSector = getMineSectorLimit(configuredMineLimit, sector?.ring ?? 0);
  const totalMinesInSector = sector ? getMineCountInSector(sector) : 0;
  const remainingSectorCapacity = Math.max(0, maxMinesPerSector - totalMinesInSector);
  const maxDeployableMines = Math.min(minesOnShip, remainingSectorCapacity);
  const titleName = mineType === 'itemSentryMine' ? 'SENTRY MINES' : 'TRACKING MINES';
  const configuredExplosionRatio = Number(galaxy?.properties.sentryMineDamageRatio);
  const sentryMineExplosionRatio = Number.isFinite(configuredExplosionRatio) ? configuredExplosionRatio : 50;
  const configuredMineDamage = Number(galaxy?.properties.sentryMineDamage);
  const sentryMineDamage = Number.isFinite(configuredMineDamage) ? configuredMineDamage : 20;
  const matchingSentryMines = sector?.sectorItems
    .filter(item => item.itemKey === 'itemSentryMine')
    .filter(item => ownership === 'corporate'
      ? !!player?.corporationName && item.owningCorporationName === player.corporationName
      : item.owningPlayerName === player?.playerName && !item.owningCorporationName)
    .reduce((total, item) => total + Math.max(0, item.itemCount - item.damagedCount), 0) ?? 0;
  const sentryPreview = calculateSentryMineDetonation(
    matchingSentryMines + amount,
    sentryMineExplosionRatio,
    sentryMineDamage,
  );

  useEffect(() => {
    if (!isOpen) return;
    setAmount(current => Math.min(Math.max(0, current), maxDeployableMines));
  }, [isOpen, maxDeployableMines, mineType]);

  if (!player || !currentShip || !sector) return null;

  const setClampedAmount = (value: number) => {
    setAmount(Math.min(maxDeployableMines, Math.max(0, value)));
  };

  const handleDeploy = async () => {
    if (amount <= 0 || amount > maxDeployableMines) return;
    
    const success = await deployMines(sectorumApi, mineType, amount, ownership);
    if (success) {
      onClose();
    }
  };

  const isImperialSpace = sector.territoryID === 1;
  const isSafeZone = sector.territoryID === 2;
  const isSpecialPort = false; // TODO: properly identify special ports

  // Let's assume otherPlayersHaveMines logic can be derived from sector.sectorItems
  const otherPlayersHaveMines = sector.sectorItems.some(
    m => (m.itemKey === 'itemSentryMine' || m.itemKey === 'itemTrackingMine') && m.owningPlayerName !== player.playerName && (ownership !== 'corporate' || m.owningCorporationName !== player.corporationName)
  );

  let disabledMessage = '';
  if (isImperialSpace) disabledMessage = 'NO USING ARMS IN IMPERIAL SPACE';
  else if (isSafeZone) disabledMessage = 'NO USING ARMS IN SAFE ZONES';
  else if (isSpecialPort) disabledMessage = 'NO WEAPON DEPLOYMENT IN SPECIAL PORTS';
  else if (otherPlayersHaveMines) disabledMessage = 'ANOTHER PLAYER HAS ALREADY DEPLOYED MINES IN THIS SECTOR';
  else if (!isDeploying && remainingSectorCapacity === 0) disabledMessage = `THIS SECTOR HAS REACHED ITS CONFIGURED LIMIT OF ${maxMinesPerSector} MINES (SENTRY/TRACKING)`;

  return (
    <SectorumModal isOpen={isOpen} onClose={onClose} title={`DEPLOY ${titleName} (MAX: ${maxDeployableMines.toLocaleString()})`}>
      <div className="sectorum-modal-body">
        {disabledMessage ? (
          <div className="sectorum-alert sectorum-alert-danger">
            {disabledMessage}
          </div>
        ) : (
          <>
            <div style={{ marginBottom: '2rem' }}>
              <label style={{ display: 'block', marginBottom: '0.5rem', color: '#888', fontWeight: 'bold' }}>
                AMOUNT TO DEPLOY:
              </label>
              <div style={{ display: 'flex', alignItems: 'center', gap: '1rem' }}>
                <input 
                  type="range" 
                  className="sectorum-slider" 
                  min="0" 
                  max={maxDeployableMines} 
                  value={amount}
                  onChange={e => setClampedAmount(Number(e.target.value))}
                  style={{ flex: 1 }}
                />
                <input 
                  type="number" 
                  className="sectorum-input text-center" 
                  style={{ width: '100px' }}
                  min="0" 
                  max={maxDeployableMines}
                  value={amount}
                  onChange={e => setClampedAmount(Number(e.target.value))}
                />
              </div>
              <small className="text-muted" style={{ display: 'block', marginTop: '0.5rem' }}>
                {remainingSectorCapacity.toLocaleString()} OF {maxMinesPerSector.toLocaleString()} SECTOR MINE SLOTS AVAILABLE
              </small>
            </div>

            {mineType === 'itemSentryMine' && amount > 0 && (
              <div className="sectorum-alert sectorum-alert-info" style={{ marginBottom: '2rem' }}>
                <strong>DETONATION PREVIEW:</strong>{' '}
                {sentryPreview.singleMineChance
                  ? `The mine has a ${sentryMineExplosionRatio}% chance to detonate, causing ${sentryPreview.damage.toLocaleString()} raw damage; otherwise 1 remains in the sector.`
                  : `${sentryPreview.detonations.toLocaleString()} will detonate, causing ${sentryPreview.damage.toLocaleString()} raw damage, with ${sentryPreview.remaining.toLocaleString()} remaining in the sector.`}
              </div>
            )}
            
            <div style={{ marginBottom: '2rem' }}>
              <label style={{ display: 'block', marginBottom: '0.5rem', color: '#888', fontWeight: 'bold' }}>
                OWNERSHIP:
              </label>
              <div style={{ display: 'flex', gap: '0.5rem' }}>
                <SectorumButton 
                  variant={ownership === 'personal' ? 'primary' : 'ghost'} 
                  onClick={() => setOwnership('personal')}
                >
                  PERSONAL
                </SectorumButton>
                {player.corporationID > 0 && (
                  <SectorumButton 
                    variant={ownership === 'corporate' ? 'primary' : 'ghost'} 
                    onClick={() => setOwnership('corporate')}
                  >
                    CORPORATE
                  </SectorumButton>
                )}
              </div>
            </div>
          </>
        )}

        <div className="sectorum-modal-actions">
          <SectorumButton variant="ghost" onClick={onClose} disabled={isDeploying}>
            CANCEL
          </SectorumButton>
          <SectorumButton 
            variant="primary" 
            onClick={handleDeploy} 
            disabled={disabledMessage !== '' || isDeploying || amount <= 0 || amount > maxDeployableMines}
          >
            {isDeploying ? 'DEPLOYING...' : 'DEPLOY'}
          </SectorumButton>
        </div>
      </div>
    </SectorumModal>
  );
};
