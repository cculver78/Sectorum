import { useState } from 'react';
import { usePlayerStore, useSectorStore, useSessionStore, useGalaxyStore } from '../../state/stores';
import { sectorumApi } from '../../api/client';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { SectorumButton } from '../../components/ui/SectorumButton';
import { currentShipFor } from '../../models';
import { getPendingPortUpgradeDaysRemaining } from '../port/utils/portStatus';

interface Props {
  isOpen: boolean;
  onClose: () => void;
}

export function UpgradePortModal({ isOpen, onClose }: Props) {
  const player = usePlayerStore(state => state.player);
  const sector = useSectorStore(state => state.sector);
  const sessionGuid = useSessionStore(state => state.sessionGuid);
  const galaxyId = useGalaxyStore(state => state.activeGalaxyId);
  const galaxy = useGalaxyStore(state => state.galaxies.find(g => g.galaxyID === galaxyId));
  
  const [working, setWorking] = useState(false);
  const [result, setResult] = useState<string | null>(null);

  const [fuelUpgrades, setFuelUpgrades] = useState(0);
  const [organicsUpgrades, setOrganicsUpgrades] = useState(0);
  const [equipmentUpgrades, setEquipmentUpgrades] = useState(0);

  if (!player || !sector || !sector.hasPort || !sector.port || !galaxy) return null;
  const ship = currentShipFor(player);
  if (!ship) return null;

  const port = sector.port;
  const isOwner = player.playerID > 0 && player.playerID === port.owningPlayerID;
  const isSpecialPort = port.portType !== 1;
  const isDocked = ship.currentPortID === port.portID;
  const isBuildComplete = (port.portBuildDaysRemaining ?? 0) === 0;
  const canUpgrade = !isSpecialPort && isDocked && isBuildComplete;

  // Maximum limits for upgrades
  const maxPortUpgradeDays = Number(galaxy.properties?.maxPortUpgradeDays) || 30;
  const maxPortUpgradesPerPurchase = Number(galaxy.properties?.maxPortUpgradesPerPurchase) || 5;
  const pendingUpgradeDays = getPendingPortUpgradeDaysRemaining(port);
  const availableUpgradeDays = Math.max(0, maxPortUpgradeDays - pendingUpgradeDays);

  const turnsNeeded = Number(galaxy.properties?.turnsToUpgradePort) || 5;
  const baseUpgradeCost = Number(galaxy.properties?.portUpgradeCost) || 15000;
  // 20% owner discount applied if the player owns the port
  const upgradeCost = isOwner ? Math.floor(baseUpgradeCost * 0.8) : baseUpgradeCost;
  const affordableUpgrades = Math.floor(ship.credits / upgradeCost);
  const maxUpgrades = !canUpgrade
    ? 0
    : Math.min(maxPortUpgradesPerPurchase, availableUpgradeDays, affordableUpgrades);

  const totalUpgrades = fuelUpgrades + organicsUpgrades + equipmentUpgrades;
  const totalCost = totalUpgrades * upgradeCost;

  const canAfford = ship.credits >= totalCost;
  const hasTurns = player.turnsLeft >= turnsNeeded;

  const handleUpgrade = async () => {
    if (!canUpgrade || !galaxyId || !sessionGuid || totalUpgrades === 0) return;
    setWorking(true);
    try {
      const res = await sectorumApi.port.upgradePort(
        galaxyId, 
        ship.shipID, 
        port.portID, 
        sector.sectorNumber, 
        fuelUpgrades,
        organicsUpgrades,
        equipmentUpgrades,
        sessionGuid
      );
      setResult(res || 'No result returned');
      if (res && res.includes('SUCCESS')) {
        await Promise.all([
          usePlayerStore.getState().load(galaxyId),
          useSectorStore.getState().load(galaxyId, sector.sectorNumber)
        ]);
      }
    } catch (error: unknown) {
      setResult(error instanceof Error ? error.message : 'Unable to upgrade port.');
    } finally {
      setWorking(false);
    }
  };

  const closeAndReset = () => {
    setResult(null);
    setFuelUpgrades(0);
    setOrganicsUpgrades(0);
    setEquipmentUpgrades(0);
    onClose();
  };

  const handleSliderChange = (setter: (val: number) => void, val: number, current: number) => {
    const allowedIncrease = Math.max(0, maxUpgrades - totalUpgrades);
    setter(Math.min(val, current + allowedIncrease));
  };

  return (
    <SectorumModal
      isOpen={isOpen}
      onClose={closeAndReset}
      title={`UPGRADE PORT (MAX: ${maxUpgrades} TOTAL @ $${upgradeCost.toLocaleString()}ea)`}
      eyebrow="PORT ENGINEERING"
      maxWidth="700px"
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
                  {/* FUEL SLIDER */}
                  <div style={{ marginBottom: '1.5rem' }}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: '5px' }}>
                      <span style={{ color: '#888' }}>FUEL LEVELS</span>
                      <span style={{ color: '#fff' }}>{fuelUpgrades}</span>
                    </div>
                    <input 
                      type="range" 
                      min="0" 
                      max={maxUpgrades} 
                      value={fuelUpgrades} 
                      onChange={(e) => handleSliderChange(setFuelUpgrades, parseInt(e.target.value), fuelUpgrades)}
                      style={{ width: '100%', cursor: 'pointer' }}
                    />
                  </div>
                  {/* ORGANICS SLIDER */}
                  <div style={{ marginBottom: '1.5rem' }}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: '5px' }}>
                      <span style={{ color: '#888' }}>ORGANICS LEVELS</span>
                      <span style={{ color: '#fff' }}>{organicsUpgrades}</span>
                    </div>
                    <input 
                      type="range" 
                      min="0" 
                      max={maxUpgrades} 
                      value={organicsUpgrades} 
                      onChange={(e) => handleSliderChange(setOrganicsUpgrades, parseInt(e.target.value), organicsUpgrades)}
                      style={{ width: '100%', cursor: 'pointer' }}
                    />
                  </div>
                  {/* EQUIPMENT SLIDER */}
                  <div style={{ marginBottom: '1.5rem' }}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: '5px' }}>
                      <span style={{ color: '#888' }}>EQUIPMENT LEVELS</span>
                      <span style={{ color: '#fff' }}>{equipmentUpgrades}</span>
                    </div>
                    <input 
                      type="range" 
                      min="0" 
                      max={maxUpgrades} 
                      value={equipmentUpgrades} 
                      onChange={(e) => handleSliderChange(setEquipmentUpgrades, parseInt(e.target.value), equipmentUpgrades)}
                      style={{ width: '100%', cursor: 'pointer' }}
                    />
                  </div>
                </div>
                
                <div style={{ flex: 1 }}>
                  <div style={{ background: 'rgba(0,0,0,0.3)', padding: '15px', border: '1px solid #333' }}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: '8px' }}>
                      <span style={{ color: '#aaa' }}>TOTAL UPGRADES:</span>
                      <span style={{ color: '#fff' }}>{totalUpgrades} / {maxUpgrades}</span>
                    </div>
                    <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: '8px' }}>
                      <span style={{ color: '#aaa' }}>COST:</span>
                      <span style={{ color: canAfford ? '#4CAF50' : 'var(--sectorum-danger)' }}>
                        ${totalCost.toLocaleString()}
                      </span>
                    </div>
                    {isOwner && (
                      <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: '8px' }}>
                        <span style={{ color: '#4CAF50', fontSize: '12px' }}>(20% OWNER DISCOUNT APPLIED)</span>
                      </div>
                    )}
                    <div style={{ display: 'flex', justifyContent: 'space-between' }}>
                      <span style={{ color: '#aaa' }}>TURNS NEEDED:</span>
                      <span style={{ color: hasTurns ? '#4CAF50' : 'var(--sectorum-danger)' }}>{turnsNeeded}</span>
                    </div>
                  </div>

                  {!canAfford && totalUpgrades > 0 && (
                    <p style={{ color: 'var(--sectorum-danger)', marginTop: '1rem', fontWeight: 'bold' }}>
                      NOT ENOUGH CREDITS
                    </p>
                  )}
                  {!hasTurns && totalUpgrades > 0 && (
                    <p style={{ color: 'var(--sectorum-danger)', marginTop: '1rem', fontWeight: 'bold' }}>
                      NOT ENOUGH TURNS
                    </p>
                  )}
                </div>
              </div>
            )}

            <div className="sectorum-modal-actions">
              <SectorumButton onClick={handleUpgrade} disabled={working || !canAfford || !hasTurns || totalUpgrades === 0 || isSpecialPort} variant="primary">
                {working ? 'UPGRADING...' : 'CONFIRM UPGRADE'}
              </SectorumButton>
            </div>
          </>
        ) : (
          <>
            <div style={{ background: '#111', padding: '1rem', border: '1px solid #333', color: result.includes('SUCCESS') ? '#4CAF50' : 'var(--sectorum-danger)', fontFamily: 'monospace' }}>
              {result.startsWith('SUCCESS|') ? (
                <>
                  <div style={{ fontWeight: 'bold', marginBottom: '0.5rem' }}>PORT UPGRADE SUCCESSFUL</div>
                  <div style={{ opacity: 0.8 }}>
                    Alignment Gained: {result.split('|')[1]}<br/>
                    Experience Gained: {result.split('|')[2]}
                  </div>
                </>
              ) : (
                <div style={{ whiteSpace: 'pre-wrap' }}>{result}</div>
              )}
            </div>
            <div className="sectorum-modal-actions">
              <SectorumButton onClick={closeAndReset}>CLOSE</SectorumButton>
            </div>
          </>
        )}
      </div>
    </SectorumModal>
  );
}
