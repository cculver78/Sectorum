import { useState } from 'react';
import { usePlayerStore, useSectorStore, useSessionStore, useGalaxyStore } from '../../state/stores';
import { sectorumApi } from '../../api/client';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { SectorumButton } from '../../components/ui/SectorumButton';
import { calculatePortValue, currentShipFor } from '../../models';

interface Props {
  isOpen: boolean;
  onClose: () => void;
}

export function BuyPortConfirmation({ isOpen, onClose }: Props) {
  const player = usePlayerStore(state => state.player);
  const sector = useSectorStore(state => state.sector);
  const sessionGuid = useSessionStore(state => state.sessionGuid);
  const galaxyId = useGalaxyStore(state => state.activeGalaxyId);
  const galaxy = useGalaxyStore(state => state.galaxies.find(g => g.galaxyID === galaxyId));
  
  const [working, setWorking] = useState(false);
  const [result, setResult] = useState<string | null>(null);

  if (!player || !sector || !sector.hasPort || !sector.port || !galaxy) return null;
  const ship = currentShipFor(player);
  if (!ship) return null;

  const port = sector.port;
  const isDocked = ship.currentPortID === port.portID;
  const isStandardPort = port.portType === 1;
  const isRestrictedSpace = sector.safeZone || sector.territoryID === 1;
  const isBuildComplete = (port.portBuildDaysRemaining ?? 0) === 0;
  const isUnowned = (port.owningPlayerID ?? 0) === 0;
  const canBuyPort = isDocked && isStandardPort && !isRestrictedSpace && isBuildComplete && isUnowned;
  const portBuyCost = calculatePortValue(port, galaxy);
  const turnsNeeded = Number(galaxy.properties?.turnsToBuyPort) || 5;
  const canAfford = ship.credits >= portBuyCost;
  const hasTurns = player.turnsLeft >= turnsNeeded;

  const handleBuy = async () => {
    if (!canBuyPort || !galaxyId || !sessionGuid) return;
    setWorking(true);
    try {
      const res = await sectorumApi.port.buyPort(
        galaxyId, 
        ship.shipID, 
        port.portID, 
        sector.sectorNumber, 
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
      setResult(error instanceof Error ? error.message : 'Unable to purchase port.');
    } finally {
      setWorking(false);
    }
  };

  const closeAndReset = () => {
    setResult(null);
    onClose();
  };

  return (
    <SectorumModal
      isOpen={isOpen}
      onClose={closeAndReset}
      title={`BUY STARPORT — SECTOR ${sector.sectorNumber}`}
      eyebrow="COMMERCE"
      maxWidth="600px"
    >
      <div className="sectorum-modal-body">
        {!result ? (
          <>
            <p className="text-muted" style={{ marginBottom: '1rem' }}>
              Are you sure you want to purchase the starport in Sector {sector.sectorNumber}?
            </p>
            <div style={{ marginBottom: '1rem', background: 'rgba(0,0,0,0.3)', padding: '15px', border: '1px solid #333' }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: '8px' }}>
                <span style={{ color: '#aaa' }}>PORT PURCHASE COST:</span>
                <span style={{ color: canAfford ? '#4CAF50' : 'var(--sectorum-danger)' }}>${portBuyCost.toLocaleString()}</span>
              </div>
              <div style={{ display: 'flex', justifyContent: 'space-between' }}>
                <span style={{ color: '#aaa' }}>REQUIRED TURNS:</span>
                <span style={{ color: hasTurns ? '#4CAF50' : 'var(--sectorum-danger)' }}>{turnsNeeded}</span>
              </div>
            </div>
            
            {!canAfford && (
              <p style={{ color: 'var(--sectorum-danger)', marginBottom: '1rem', fontWeight: 'bold' }}>
                NOT ENOUGH CREDITS
              </p>
            )}
            {!hasTurns && (
              <p style={{ color: 'var(--sectorum-danger)', marginBottom: '1rem', fontWeight: 'bold' }}>
                NOT ENOUGH TURNS
              </p>
            )}
            {!canBuyPort && (
              <p style={{ color: 'var(--sectorum-danger)', marginBottom: '1rem', fontWeight: 'bold' }}>
                PORT PURCHASE REQUIRES A DOCKED SHIP AT AN UNOWNED STANDARD PORT OUTSIDE PROTECTED SPACE
              </p>
            )}

            <div className="sectorum-modal-actions" style={{ justifyContent: 'flex-end' }}>
              <SectorumButton onClick={handleBuy} disabled={working || !canBuyPort || !canAfford || !hasTurns} variant="primary">
                {working ? 'PURCHASING...' : 'CONFIRM PURCHASE'}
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
