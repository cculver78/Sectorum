import { useState } from 'react';
import { useSectorActionsStore } from '../../stores/useSectorActionsStore';
import { usePlayerStore, useSectorStore } from '../../state/stores';
import { sectorumApi } from '../../api/client';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { SectorumButton } from '../../components/ui/SectorumButton';
import { getInventoryItem } from './sectorActionHelpers';
import { currentShipFor, type Planet } from '../../models';
import { TW_SEPARATOR } from '../../api/protocol';

interface Props {
  isOpen: boolean;
  onClose: () => void;
}

export function BloomMissileConfirmation({ isOpen, onClose }: Props) {
  const player = usePlayerStore(state => state.player);
  const sector = useSectorStore(state => state.sector);
  const fireBloomMissile = useSectorActionsStore(state => state.fireBloomMissile);
  const working = useSectorActionsStore(state => state.working);
  
  const [result, setResult] = useState<string | null>(null);
  const [parsedPlanet, setParsedPlanet] = useState<Planet | null>(null);
  const [parsedMsg, setParsedMsg] = useState<{ alignment: string, experience: string, hazCleared: string } | null>(null);

  if (!player || !sector) return null;
  const ship = currentShipFor(player);
  if (!ship) return null;

  const item = getInventoryItem(ship, 'itemBloomMissile');

  const handleFire = async () => {
    if (!item) return;
    const res = await fireBloomMissile(sectorumApi, sector.sectorNumber, item.inventoryID, 0);
    if (!res) {
      setResult('No result returned');
      return;
    }
    
    if (res.includes(TW_SEPARATOR)) {
      const parts = res.split(TW_SEPARATOR);
      try {
        const p = JSON.parse(parts[0]) as Planet;
        setParsedPlanet(p);
        
        let hazCleared = '';
        if (parts[4]) {
          const haz = parseFloat(parts[4]);
          if (haz > 0) hazCleared = haz.toFixed(1) + '%';
        }
        
        setParsedMsg({
          alignment: parts[1] || '0',
          experience: parts[2] || '0',
          hazCleared,
        });
      } catch {
        setResult(res);
      }
    } else {
      setResult(res);
    }
  };

  const closeAndReset = () => {
    setResult(null);
    setParsedPlanet(null);
    setParsedMsg(null);
    onClose();
  };

  const isImperialSpace = sector.territoryID === 1;

  return (
    <SectorumModal
      isOpen={isOpen}
      onClose={closeAndReset}
      title="Fire Bloom Missile"
      eyebrow="WEAPON SYSTEM"
      maxWidth="600px"
    >
      <div className="sectorum-modal-body">
        {(!result && !parsedPlanet) ? (
          <>
            <p className="text-muted" style={{ marginBottom: '1rem' }}>
              Are you sure you want to fire a Bloom Missile in Sector {sector.sectorNumber}?
            </p>
            {isImperialSpace && (
              <p style={{ color: 'var(--sectorum-danger)', marginBottom: '1rem', fontWeight: 'bold' }}>
                WEAPONS CANNOT BE FIRED IN IMPERIAL SPACE
              </p>
            )}
            <div className="sectorum-modal-actions" style={{ justifyContent: 'flex-end' }}>
              <SectorumButton onClick={handleFire} disabled={!item || working || isImperialSpace} variant="primary">
                {working ? 'FIRING...' : 'FIRE BLOOM MISSILE'}
              </SectorumButton>
            </div>
          </>
        ) : (
          <>
            {parsedPlanet ? (
              <div style={{ background: 'var(--sectorum-surface-soft)', padding: '1.5rem', border: '1px solid var(--sectorum-border-strong)', borderRadius: '4px', textAlign: 'center' }}>
                <h4 style={{ color: 'var(--sectorum-primary)', marginBottom: '1rem', textTransform: 'uppercase', letterSpacing: '2px' }}>Bloom Missile Detonated</h4>
                <p style={{ margin: '0.5rem 0', color: 'var(--sectorum-text-bright)' }}>
                  A new Class {parsedPlanet.planetClassKey} Planet has been successfully seeded!
                </p>
                <div style={{ display: 'flex', flexDirection: 'column', gap: '0.5rem', marginTop: '1.5rem' }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', borderBottom: '1px solid var(--sectorum-border)', paddingBottom: '0.25rem' }}>
                    <span className="text-muted">ALIGNMENT GAINED</span>
                    <span style={{ color: 'var(--sectorum-info)' }}>{parsedMsg?.alignment}</span>
                  </div>
                  <div style={{ display: 'flex', justifyContent: 'space-between', borderBottom: '1px solid var(--sectorum-border)', paddingBottom: '0.25rem' }}>
                    <span className="text-muted">EXPERIENCE GAINED</span>
                    <span style={{ color: 'var(--sectorum-info)' }}>{parsedMsg?.experience}</span>
                  </div>
                  {parsedMsg?.hazCleared && (
                    <div style={{ display: 'flex', justifyContent: 'space-between' }}>
                      <span className="text-muted">NAVHAZ CLEARED</span>
                      <span style={{ color: 'var(--sectorum-success)' }}>{parsedMsg.hazCleared}</span>
                    </div>
                  )}
                </div>
              </div>
            ) : (
              <pre style={{ background: '#111', padding: '1rem', border: '1px solid #333', whiteSpace: 'pre-wrap', color: '#4CAF50', fontFamily: 'monospace' }}>
                {result}
              </pre>
            )}
            <div className="sectorum-modal-actions">
              <SectorumButton onClick={closeAndReset}>CLOSE</SectorumButton>
            </div>
          </>
        )}
      </div>
    </SectorumModal>
  );
}
