import React from 'react';
import { parseGravityScanResult } from '../../utils/scanner';
import { SectorumBadge } from '../ui/SectorumBadge';
import { SectorumCard } from '../ui/SectorumCard';

export interface GravityScannerPanelProps {
  scanResult: string;
  currentSectorNumber?: number;
}

export function GravityScannerPanel({
  scanResult,
  currentSectorNumber,
}: GravityScannerPanelProps) {
  
  const parsed = parseGravityScanResult(scanResult);

  const filteredItems = React.useMemo(() => {
    if (!currentSectorNumber || parsed.items.length <= 1) return parsed.items;
    return parsed.items.filter(item => item.sectorNumber !== currentSectorNumber);
  }, [parsed.items, currentSectorNumber]);

  if (!scanResult) return null;

  return (
    <>
      <div style={{
        display: 'grid',
        gridTemplateColumns: 'repeat(auto-fill, minmax(300px, 1fr))',
        gap: 'var(--sectorum-space-4)'
      }}>
        {filteredItems.map((item, index) => (
          <SectorumCard key={index}>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '1rem' }}>
              <span className="sectorum-entity-title font-display" style={{ fontSize: '1.2rem', fontWeight: 700 }}>{item.target}</span>
              {item.hasAnomaly && (
                <SectorumBadge variant="warning" size="sm" dot>
                  ANOMALY DETECTED
                </SectorumBadge>
              )}
              {item.isEmpty && !item.hasAnomaly && (
                <SectorumBadge variant="muted" size="sm">
                  EMPTY
                </SectorumBadge>
              )}
            </div>

            <div style={{ display: 'flex', flexDirection: 'column', gap: '0.5rem' }}>
              <div style={{ display: 'flex', justifyContent: 'flex-start', alignItems: 'baseline', gap: '0.75rem', borderTop: '1px solid var(--sectorum-border-subtle)', paddingTop: '0.5rem' }}>
                <span className="text-muted font-mono" style={{ fontSize: '0.85rem' }}>DENSITY SIGNATURE:</span>
                <strong className="text-bright font-mono" style={{ fontSize: '1.1rem' }}>
                  {item.density !== null ? `${item.density.toLocaleString()} units` : item.isEmpty ? '0 (Zero Mass)' : 'Unknown'}
                </strong>
              </div>
            </div>
          </SectorumCard>
        ))}
      </div>

      <div style={{ marginTop: '2rem', padding: '1.5rem', background: 'rgba(0,0,0,0.2)', border: '1px solid var(--sectorum-border)', borderRadius: 'var(--sectorum-radius-md)', minWidth: '700px' }}>
        <h4 className="sectorum-eyebrow" style={{ marginBottom: '1rem' }}>DENSITY REFERENCE TABLE</h4>
        <div style={{
          display: 'grid',
          gridTemplateColumns: 'repeat(2, 1fr)',
          gap: '10px 20px',
          fontFamily: 'var(--sectorum-font-mono)',
          fontSize: '0.85rem',
          color: 'var(--sectorum-text-muted)'
        }}>
          <div><strong className="text-bright" style={{ display: 'inline-block', width: '60px' }}>0</strong> = Empty Sector</div>
          <div><strong className="text-bright" style={{ display: 'inline-block', width: '60px' }}>1</strong> = Marker Beacon</div>
          <div><strong className="text-bright" style={{ display: 'inline-block', width: '60px' }}>2</strong> = Tracking Mine</div>
          <div><strong className="text-bright" style={{ display: 'inline-block', width: '60px' }}>5</strong> = Fighter (per Fighter)</div>
          <div><strong className="text-bright" style={{ display: 'inline-block', width: '60px' }}>10</strong> = Sentry Type 1 Mine</div>
          <div><strong className="text-bright" style={{ display: 'inline-block', width: '60px' }}>21</strong> = Navigation Hazard (1%)</div>
          <div><strong className="text-bright" style={{ display: 'inline-block', width: '60px' }}>21</strong> = Destroyed Ship (per 1% Nav)</div>
          <div><strong className="text-bright" style={{ display: 'inline-block', width: '60px' }}>38</strong> = Unmanned Ship</div>
          <div><strong className="text-bright" style={{ display: 'inline-block', width: '60px' }}>40</strong> = Manned Ship or Alien</div>
          <div><strong className="text-bright" style={{ display: 'inline-block', width: '60px' }}>75</strong> = Hostile Objective</div>
          <div><strong className="text-bright" style={{ display: 'inline-block', width: '60px' }}>100</strong> = Starport</div>
          <div><strong className="text-bright" style={{ display: 'inline-block', width: '60px' }}>500</strong> = Planet</div>
          <div><strong className="text-bright" style={{ display: 'inline-block', width: '60px' }}>0-105</strong> = Destroyed Port (5% Nav)</div>
          <div><strong className="text-bright" style={{ display: 'inline-block', width: '60px' }}>0-210</strong> = Destroyed Planet (10% Nav)</div>
          <div><strong className="text-bright" style={{ display: 'inline-block', width: '60px' }}>0-525</strong> = Destroyed Starport (25% Nav)</div>
          <div><strong className="text-warning" style={{ display: 'inline-block', width: '60px' }}>ANOMALY</strong> = Cloaked Ship / Mine</div>
        </div>
      </div>
    </>
  );
}
