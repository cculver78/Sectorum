import { useState } from 'react';
import { usePlayerStore, useSectorStore, useSessionStore, useGalaxyStore } from '../../state/stores';
import { sectorumApi } from '../../api/client';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { SectorumButton } from '../../components/ui/SectorumButton';
import { currentShipFor } from '../../models';

interface Props {
  isOpen: boolean;
  onClose: () => void;
  type: 'security' | 'defense';
}

export function UpgradeSecurityDefenseModal({ isOpen, onClose, type }: Props) {
  const player = usePlayerStore(state => state.player);
  const sector = useSectorStore(state => state.sector);
  const sessionGuid = useSessionStore(state => state.sessionGuid);
  const galaxyId = useGalaxyStore(state => state.activeGalaxyId);
  const galaxy = useGalaxyStore(state => state.galaxies.find(g => g.galaxyID === galaxyId));
  
  const [working, setWorking] = useState(false);
  const [result, setResult] = useState<string | null>(null);
  const [upgrades, setUpgrades] = useState(0);

  if (!player || !sector || !sector.hasPort || !sector.port || !galaxy) return null;
  const ship = currentShipFor(player);
  if (!ship) return null;

  const port = sector.port;
  const isSpecialPort = port.portType !== 1;
  const isDocked = ship.currentPortID === port.portID;
  const isOwner = player.playerID > 0 && player.playerID === port.owningPlayerID;
  const canUpgrade = !isSpecialPort && isDocked && isOwner && (port.portBuildDaysRemaining ?? 0) === 0;

  // Limits
  const currentLevel = type === 'security' ? (port.portSecurityLevel ?? 0) : (port.portDefenseLevel ?? 0);
  const baseUpgradeCost = Number(
    galaxy.properties?.[type === 'security' ? 'portSecurityUpgradeCost' : 'portDefenseUpgradeCost'],
  ) || 10000;
  const affordableUpgrades = Math.floor(ship.credits / baseUpgradeCost);
  const maxUpgrades = !canUpgrade
    ? 0
    : Math.max(0, Math.min(50 - currentLevel, affordableUpgrades));
  const upgradeCost = baseUpgradeCost;

  const totalCost = upgrades * upgradeCost;
  const canAfford = ship.credits >= totalCost;

  const handleUpgrade = async () => {
    if (!canUpgrade || !galaxyId || !sessionGuid || upgrades === 0) return;
    setWorking(true);
    try {
      let res = '';
      if (type === 'security') {
        res = await sectorumApi.port.upgradePortSecurity(
          galaxyId, ship.shipID, port.portID, sector.sectorNumber, upgrades, sessionGuid
        );
      } else {
        res = await sectorumApi.port.upgradePortDefense(
          galaxyId, ship.shipID, port.portID, sector.sectorNumber, upgrades, sessionGuid
        );
      }
      setResult(res || 'No result returned');
      if (res && res.includes('SUCCESS')) {
        await Promise.all([
          usePlayerStore.getState().load(galaxyId),
          useSectorStore.getState().load(galaxyId, sector.sectorNumber)
        ]);
      }
    } catch (error: unknown) {
      setResult(error instanceof Error ? error.message : `Unable to upgrade port ${type}.`);
    } finally {
      setWorking(false);
    }
  };

  const closeAndReset = () => {
    setResult(null);
    setUpgrades(0);
    onClose();
  };

  const titleStr = type === 'security' ? 'SECURITY' : 'DEFENSE';

  return (
    <SectorumModal
      isOpen={isOpen}
      onClose={closeAndReset}
      title={`UPGRADE ${titleStr} (MAX: ${maxUpgrades} TOTAL @ $${upgradeCost.toLocaleString()}ea)`}
      eyebrow="PORT ENGINEERING"
      maxWidth="600px"
    >
      <div className="sectorum-modal-body">
        {!result ? (
          <>
            {isSpecialPort && (
              <p style={{ color: 'var(--sectorum-danger)', marginBottom: '1rem', fontWeight: 'bold' }}>
                SPECIAL PORTS CANNOT BE UPGRADED
              </p>
            )}
            {!isSpecialPort && (
              <div style={{ display: 'flex', gap: '2rem' }}>
                <div style={{ flex: 1 }}>
                  <div style={{ marginBottom: '1.5rem' }}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: '5px' }}>
                      <span style={{ color: '#888' }}>{titleStr} LEVELS</span>
                      <span style={{ color: '#fff' }}>{upgrades}</span>
                    </div>
                    <input 
                      type="range" 
                      min="0" 
                      max={maxUpgrades} 
                      value={upgrades} 
                      onChange={(e) => setUpgrades(parseInt(e.target.value))}
                      style={{ width: '100%', cursor: 'pointer' }}
                    />
                  </div>
                </div>
                
                <div style={{ flex: 1 }}>
                  <div style={{ background: 'rgba(0,0,0,0.3)', padding: '15px', border: '1px solid #333' }}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: '8px' }}>
                      <span style={{ color: '#aaa' }}>COST:</span>
                      <span style={{ color: canAfford ? '#4CAF50' : 'var(--sectorum-danger)' }}>
                        ${totalCost.toLocaleString()}
                      </span>
                    </div>
                  </div>

                  {!canAfford && upgrades > 0 && (
                    <p style={{ color: 'var(--sectorum-danger)', marginTop: '1rem', fontWeight: 'bold' }}>
                      NOT ENOUGH CREDITS
                    </p>
                  )}
                </div>
              </div>
            )}

            <div className="sectorum-modal-actions">
              <SectorumButton onClick={handleUpgrade} disabled={working || !canAfford || upgrades === 0 || !canUpgrade || maxUpgrades <= 0} variant="primary">
                {working ? 'UPGRADING...' : 'CONFIRM UPGRADE'}
              </SectorumButton>
            </div>
          </>
        ) : (
          <>
            <pre style={{ background: '#111', padding: '1rem', border: '1px solid #333', whiteSpace: 'pre-wrap', color: result.includes('SUCCESS') ? '#4CAF50' : 'var(--sectorum-danger)', fontFamily: 'monospace' }}>
              {result}
            </pre>
            <div className="sectorum-modal-actions">
              <SectorumButton onClick={closeAndReset}>CLOSE</SectorumButton>
            </div>
          </>
        )}
      </div>
    </SectorumModal>
  );
}
