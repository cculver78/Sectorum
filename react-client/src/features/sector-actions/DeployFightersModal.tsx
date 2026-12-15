import React, { useEffect, useState } from 'react';
import { useDeploymentStore } from '../../stores/useDeploymentStore';
import { useGalaxyStore, usePlayerStore, useSectorStore } from '../../state/stores';
import { currentShipFor } from '../../models';
import { SectorumButton } from '../../components/ui/SectorumButton';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { sectorumApi } from '../../api/client';
import { calculateFighterToll } from './sectorActionHelpers';

interface Props {
  isOpen: boolean;
  onClose: () => void;
}

export const DeployFightersModal: React.FC<Props> = ({ isOpen, onClose }) => {
  const player = usePlayerStore(state => state.player);
  const currentShip = player ? currentShipFor(player) : undefined;
  const isDeploying = useDeploymentStore(state => state.working);
  const deployFighters = useDeploymentStore(state => state.deployFighters);
  const sector = useSectorStore(state => state.sector);
  const galaxy = useGalaxyStore(state => state.galaxies.find(item => item.galaxyID === state.activeGalaxyId));

  const [amount, setAmount] = useState<number>(0);
  const [ownership, setOwnership] = useState<'personal' | 'corporate'>('personal');
  const [mode, setMode] = useState<'defensive' | 'offensive' | 'toll'>('defensive');

  const maxFighters = currentShip?.fighters ?? 0;

  useEffect(() => {
    if (!isOpen) return;
    setAmount(current => Math.min(maxFighters, Math.max(0, current)));
  }, [isOpen, maxFighters]);

  if (!player || !currentShip || !sector) return null;

  const setClampedAmount = (value: number) => {
    setAmount(Math.min(maxFighters, Math.max(0, value)));
  };

  const handleDeploy = async () => {
    if (amount <= 0 || amount > maxFighters) return;
    
    const success = await deployFighters(sectorumApi, amount, ownership, mode);
    if (success) {
      onClose();
    }
  };

  const isImperialSpace = sector.territoryID === 1;
  const isSafeZone = sector.territoryID === 2;
  const isSpecialPort = false; // TODO: properly identify special ports

  // Let's assume otherPlayersHaveFightersInSector logic can be derived from sector.sectorItems
  const otherPlayersHaveFighters = sector.sectorItems.some(
    f => f.itemKey === 'fighters' && f.owningPlayerName !== player.playerName && (ownership !== 'corporate' || f.owningCorporationName !== player.corporationName)
  );

  const matchesSelectedOwnership = (fighter: (typeof sector.sectorItems)[number]) =>
    ownership === 'corporate'
      ? Boolean(player.corporationName && fighter.owningCorporationName === player.corporationName)
      : fighter.owningPlayerName === player.playerName && !fighter.owningCorporationName;
  const projectedTollFighters = sector.sectorItems
    .filter(fighter => fighter.itemKey === 'fighters')
    .reduce((total, fighter) => {
      const remainsToll = fighter.itemData.toLowerCase().includes('toll');
      return total + (remainsToll || matchesSelectedOwnership(fighter) ? fighter.itemCount : 0);
    }, amount);
  const tollPerFighter = Number(galaxy?.properties.tollFighterTollAmount) || 5;
  const projectedToll = calculateFighterToll(projectedTollFighters, tollPerFighter);

  const modeDetails = {
    defensive: {
      title: 'DEFENSIVE',
      description: 'Blocks hostile ships entering the sector and requires their commander to attack the fighters or retreat.',
    },
    offensive: {
      title: 'OFFENSIVE',
      description: 'Automatically attacks hostile player and NPC ships as soon as they enter the sector.',
    },
    toll: {
      title: 'TOLL',
      description: 'Requires hostile commanders to pay to remain in or pass through the sector, attack the fighters, or retreat.',
    },
  }[mode];

  let disabledMessage = '';
  if (isImperialSpace) disabledMessage = 'NO USING ARMS IN IMPERIAL SPACE';
  else if (isSafeZone) disabledMessage = 'NO USING ARMS IN SAFE ZONES';
  else if (isSpecialPort) disabledMessage = 'NO WEAPON DEPLOYMENT IN SPECIAL PORTS';
  else if (otherPlayersHaveFighters) disabledMessage = 'ANOTHER PLAYER HAS ALREADY DEPLOYED FIGHTERS IN THIS SECTOR';

  return (
    <SectorumModal isOpen={isOpen} onClose={onClose} title={`DEPLOY FIGHTERS (MAX: ${maxFighters.toLocaleString()})`}>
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
                  max={maxFighters} 
                  value={amount}
                  onChange={e => setClampedAmount(Number(e.target.value))}
                  style={{ flex: 1 }}
                />
                <input 
                  type="number" 
                  className="sectorum-input text-center" 
                  style={{ width: '100px' }}
                  min="0" 
                  max={maxFighters}
                  value={amount}
                  onChange={e => setClampedAmount(Number(e.target.value))}
                />
              </div>
            </div>
            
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

            <div style={{ marginBottom: '1rem' }}>
              <label style={{ display: 'block', marginBottom: '0.5rem', color: '#888', fontWeight: 'bold' }}>
                COMBAT MODE:
              </label>
              <div style={{ display: 'flex', gap: '0.5rem' }}>
                <SectorumButton 
                  variant={mode === 'defensive' ? 'primary' : 'ghost'} 
                  onClick={() => setMode('defensive')}
                >
                  DEFENSIVE
                </SectorumButton>
                <SectorumButton 
                  variant={mode === 'offensive' ? 'primary' : 'ghost'} 
                  onClick={() => setMode('offensive')}
                >
                  OFFENSIVE
                </SectorumButton>
                <SectorumButton 
                  variant={mode === 'toll' ? 'primary' : 'ghost'} 
                  onClick={() => setMode('toll')}
                >
                  TOLL
                </SectorumButton>
              </div>
              <div
                className="sectorum-alert sectorum-alert-info"
                style={{
                  display: 'flex',
                  marginTop: '0.85rem',
                  alignItems: 'flex-start',
                  flexDirection: 'column',
                  gap: '0.35rem',
                }}
              >
                <strong>{modeDetails.title} MODE</strong>
                <span>{modeDetails.description}</span>
                {mode === 'toll' && (
                  <span className="font-mono text-amber">
                    PROJECTED TOLL: ${projectedToll.toLocaleString()} ({projectedTollFighters.toLocaleString()} fighters × ${tollPerFighter.toLocaleString()})
                  </span>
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
            disabled={disabledMessage !== '' || isDeploying || amount <= 0}
          >
            {isDeploying ? 'DEPLOYING...' : 'DEPLOY'}
          </SectorumButton>
        </div>
      </div>
    </SectorumModal>
  );
};
