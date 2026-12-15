import { useState } from 'react';
import { useSectorActionsStore } from '../../stores/useSectorActionsStore';
import { useSectorStore, usePlayerStore, useSessionStore } from '../../state/stores';
import { useMapStore } from '../../state/mapStore';
import { currentShipFor, VisitedSectorData } from '../../models';
import { getInventoryItem } from './sectorActionHelpers';
import { sectorumApi } from '../../api/client';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { SectorumButton } from '../../components/ui/SectorumButton';

interface Props {
  isOpen: boolean;
  onClose: () => void;
}

const PROBES = [
  { key: 'itemSubspaceProbeMini', label: 'Mini', desc: '5 Jumps Max' },
  { key: 'itemSubspaceProbeCarbon', label: 'Carbon', desc: '5 New Sectors' },
  { key: 'itemSubspaceProbeNitro', label: 'Nitro', desc: '10 New Sectors\nWormhole Capable' },
  { key: 'itemSubspaceProbeBlade', label: 'Blade', desc: '20 New Sectors\nWormhole Capable' },
] as const;

export function SubspaceProbeModal({ isOpen, onClose }: Props) {
  const launchSubspaceProbe = useSectorActionsStore(state => state.launchSubspaceProbe);
  const working = useSectorActionsStore(state => state.working);
  const sector = useSectorStore(state => state.sector);
  const player = usePlayerStore(state => state.player);
  const visitedSectors = useMapStore(state => state.visitedSectors);
  const mapHasLoaded = useMapStore(state => state.hasLoaded);

  const [probeSelection, setProbeSelection] = useState<string>('');
  const [inventoryIDSelection, setInventoryIDSelection] = useState<number>(0);
  const [startSector, setStartSector] = useState<number | ''>('');
  const [result, setResult] = useState<string | null>(null);
  const [showRaw, setShowRaw] = useState(false);

  const sessionUser = useSessionStore(s => s.user);

  if (!sector || !player) return null;
  const ship = currentShipFor(player);
  const isAdmin = !!(sessionUser?.isAdmin && sessionUser?.loginID && ['chuck', 'mike'].includes(sessionUser.loginID.toLowerCase()));
  if (!ship) return null;

  const handleLaunch = async () => {
    if (!probeSelection || inventoryIDSelection === 0 || startSector === '') return;
    const res = await launchSubspaceProbe(sectorumApi, inventoryIDSelection, Number(startSector));
    setResult(res || 'No result returned');
  };

  const closeAndReset = () => {
    setResult(null);
    setShowRaw(false);
    setProbeSelection('');
    setInventoryIDSelection(0);
    setStartSector('');
    onClose();
  };

  return (
    <SectorumModal
      isOpen={isOpen}
      onClose={closeAndReset}
      title="LAUNCH SUBSPACE PROBE"
      eyebrow="SENSOR SYSTEM"
      maxWidth="800px"
    >
      <div className="sectorum-modal-body">
        {!result ? (
          <>
            <div style={{ display: 'flex', gap: '1rem', justifyContent: 'center', marginBottom: '2rem' }}>
              {PROBES.map(probe => {
                const item = getInventoryItem(ship, probe.key);
                const count = item?.count || 0;
                const isSelected = probeSelection === probe.key;
                const isDisabled = count === 0;
                
                return (
                  <div
                    key={probe.key}
                    onClick={() => {
                      if (!isDisabled && item) {
                        setProbeSelection(probe.key);
                        setInventoryIDSelection(item.inventoryID);
                      }
                    }}
                    style={{
                      border: `1px solid ${isSelected ? '#4CAF50' : '#444'}`,
                      background: isSelected ? 'rgba(76, 175, 80, 0.2)' : 'transparent',
                      padding: '1rem',
                      cursor: isDisabled ? 'not-allowed' : 'pointer',
                      opacity: isDisabled ? 0.3 : 1,
                      textAlign: 'center',
                      flex: 1
                    }}
                  >
                    <h4 style={{ color: '#fff', marginBottom: '0.5rem' }}>{probe.label}</h4>
                    <p style={{ color: '#aaa', fontSize: '12px', whiteSpace: 'pre-wrap', minHeight: '32px' }}>{probe.desc}</p>
                    <p style={{ color: '#4CAF50', fontWeight: 'bold', marginTop: '0.5rem' }}>({count})</p>
                  </div>
                );
              })}
            </div>

            <h4 style={{ marginBottom: '1rem', textAlign: 'center', color: '#888' }}>LAUNCH SECTOR</h4>
            <div style={{ display: 'flex', gap: '10px', justifyContent: 'center', flexWrap: 'wrap', marginBottom: '2rem' }}>
              {sector.warps.map(w => {
                const isExplored = !mapHasLoaded || visitedSectors.some(vs => vs.sectorNumber === w.sectorNumberTo);
                const borderColor = isExplored ? '#4CAF50' : '#ff4444';
                return (
                  <SectorumButton
                    key={w.warpID}
                    variant={startSector === w.sectorNumberTo ? 'primary' : 'secondary'}
                    onClick={() => setStartSector(w.sectorNumberTo)}
                    style={{ borderColor }}
                  >
                    Sector {w.sectorNumberTo} {startSector === w.sectorNumberTo ? '✓' : ''}
                  </SectorumButton>
                );
              })}
            </div>

            <div className="sectorum-modal-actions" style={{ justifyContent: 'center' }}>
              <SectorumButton 
                onClick={handleLaunch} 
                disabled={!probeSelection || inventoryIDSelection === 0 || startSector === '' || working} 
                variant="primary"
              >
                {working ? 'LAUNCHING...' : 'LAUNCH PROBE'}
              </SectorumButton>
              <SectorumButton onClick={closeAndReset}>CANCEL</SectorumButton>
            </div>
          </>
        ) : (
          <>
            {(() => {
              if (result === '0') {
                return (
                  <div style={{ textAlign: 'center', padding: '2rem' }}>
                    <p className="text-warning">PROBE FAILED OR NO NEW SECTORS MAPPED</p>
                    <div style={{ marginTop: '1rem' }}>
                      {isAdmin && (
                        <SectorumButton onClick={() => setShowRaw(!showRaw)} size="sm" variant="secondary">
                          {showRaw ? 'HIDE RAW OUTPUT' : 'SHOW RAW OUTPUT'}
                        </SectorumButton>
                      )}
                    </div>
                    {isAdmin && showRaw && (
                      <div style={{ marginTop: '1rem', padding: '1rem', background: '#222', color: '#0f0', fontFamily: 'monospace', textAlign: 'left', wordBreak: 'break-all' }}>
                        {result}
                      </div>
                    )}
                  </div>
                );
              }

              if (!result.startsWith('S')) {
                return (
                  <div style={{ textAlign: 'center', padding: '1rem 0' }}>
                    <h3 style={{ color: '#4CAF50', marginBottom: '1rem' }}>PROBE LAUNCH SUCCESSFUL</h3>
                    <p className="text-bright" style={{ fontSize: '1.2rem', marginBottom: '1rem' }}>
                      {result}
                    </p>
                    <div style={{ marginTop: '1rem' }}>
                      {isAdmin && (
                        <SectorumButton onClick={() => setShowRaw(!showRaw)} size="sm" variant="secondary">
                          {showRaw ? 'HIDE RAW OUTPUT' : 'SHOW RAW OUTPUT'}
                        </SectorumButton>
                      )}
                    </div>
                    {isAdmin && showRaw && (
                      <div style={{ marginTop: '1rem', padding: '1rem', background: '#222', color: '#0f0', fontFamily: 'monospace', textAlign: 'left', wordBreak: 'break-all', maxHeight: '200px', overflowY: 'auto' }}>
                        {result}
                      </div>
                    )}
                  </div>
                );
              }

              const mappedSectors = result.split('|').filter(Boolean);
              const parsedSectors = mappedSectors.map(s => VisitedSectorData.parse(s));
              return (
                <div style={{ textAlign: 'center', padding: '1rem 0' }}>
                  <h3 style={{ color: '#4CAF50', marginBottom: '1rem' }}>PROBE LAUNCH SUCCESSFUL</h3>
                  <p className="text-bright" style={{ fontSize: '1.2rem', marginBottom: '1rem' }}>
                    {mappedSectors.length} New Sector Signatures Recorded
                  </p>
                  
                  <div style={{ textAlign: 'left', background: 'rgba(0,0,0,0.3)', padding: '1rem', border: '1px solid rgba(255,255,255,0.1)', marginBottom: '1rem', maxHeight: '250px', overflowY: 'auto', borderRadius: '4px' }}>
                    {parsedSectors.map(ps => {
                      const features = [];
                      if (ps.portType === 9) {
                        features.push('Stardock');
                      } else if (ps.portType > 0 && ps.portClassification && ps.portClassification !== '_' && ps.portClassification !== '0') {
                        features.push(`Port (${ps.portClassification})`);
                      }
                      
                      if (ps.planets) {
                        const pArray = ps.planets.split(',');
                        if (pArray.length > 0) {
                          features.push(`${pArray.length} Planet${pArray.length > 1 ? 's' : ''}`);
                        }
                      }
                      
                      if (ps.dangerInSector) features.push('Danger Detected');
                      if (ps.wormhole > 0) features.push(`Wormhole to ${ps.wormhole}`);
                      
                      const featureStr = features.length > 0 ? features.join(', ') : 'Empty space';
                      
                      return (
                        <div key={ps.sectorNumber} style={{ padding: '0.25rem 0', borderBottom: '1px solid rgba(255,255,255,0.05)', fontSize: '0.9rem' }}>
                          <span className="text-info" style={{ display: 'inline-block', width: '90px' }}>Sector {ps.sectorNumber}</span>
                          <span className="text-muted">{featureStr}</span>
                        </div>
                      );
                    })}
                  </div>
                  
                  <p className="text-muted">Navigational computer updated.</p>
                </div>
              );
            })()}
            <div className="sectorum-modal-actions">
              <SectorumButton onClick={closeAndReset}>CLOSE</SectorumButton>
            </div>
          </>
        )}
      </div>
    </SectorumModal>
  );
}
