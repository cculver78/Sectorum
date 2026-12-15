import React, { useState } from 'react';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { usePlayerStore, useSessionStore } from '../../state/stores';
import { sectorumApi } from '../../api/client';
import { parseSector, Sector } from '../../models';
import { isFailureResponse } from '../../api/protocolCodes';

export interface StarmapAutopilotHaltedModalProps {
  isOpen: boolean;
  onClose: () => void;
  onStop: () => void;
  onContinue: () => void;
  onContinueThroughDanger?: () => void;
  sectorNumber: number;
  reasonText?: string;
  isRedSectorHalt?: boolean;
}

export function StarmapAutopilotHaltedModal({
  isOpen,
  onClose,
  onStop,
  onContinue,
  onContinueThroughDanger,
  sectorNumber,
  reasonText,
  isRedSectorHalt = false,
}: StarmapAutopilotHaltedModalProps) {
  const { player, shipClasses } = usePlayerStore();
  const [scanResults, setScanResults] = useState<Sector | null>(null);
  const [isScanning, setIsScanning] = useState(false);

  const ship = player?.ships[String(player?.currentShipID)];
  const hasSpectro = ship?.inventory.some((i) => i.itemKey === 'itemSpectrographicScanner' && i.count > 0) ?? false;

  // Reset scan results when modal opens/closes
  React.useEffect(() => {
    if (isOpen) {
      setScanResults(null);
    }
  }, [isOpen, sectorNumber]);

  const handleScan = async () => {
    if (!player || !ship) return;
    setIsScanning(true);
    const sessionGuid = useSessionStore.getState().sessionGuid || '';
    try {
      const resultStr = await sectorumApi.sectorActions.runSpectrographicScanner(
        player.galaxyID,
        ship.shipID,
        sectorNumber,
        sessionGuid
      );
      if (resultStr && !isFailureResponse(resultStr)) {
        const parsedSector = parseSector(JSON.parse(resultStr));
        setScanResults(parsedSector);
      } else {
        console.error('Scan failed or returned failure code:', resultStr);
      }
    } catch (e) {
      console.error('Scan failed', e);
    } finally {
      setIsScanning(false);
    }
  };

  return (
    <SectorumModal isOpen={isOpen} onClose={onClose} title={scanResults ? `SPECTROGRAPHIC SCAN - SECTOR ${sectorNumber}` : "AUTOPILOT HALTED"} maxWidth="700px">
      <div style={{ padding: '1rem' }}>
        {!scanResults ? (
          <div style={{ textAlign: 'center', marginBottom: '2rem' }}>
            <h2 style={{ fontSize: '1.5rem', marginBottom: '1rem', color: '#ffcc00' }}>
              Sector #{sectorNumber}
            </h2>
            <p style={{ fontSize: '1.25rem' }}>
              <span style={{ whiteSpace: 'pre-line' }}>
                ♦ {reasonText || 'Immediate hazard detected on the autopilot route.'}
              </span>
            </p>
            {isRedSectorHalt && (
              <p style={{ color: '#ff7777', fontSize: '0.95rem' }}>
                Continuing will explicitly allow this route to enter Danger sectors for the remaining hops.
              </p>
            )}
            {!hasSpectro && (
              <p style={{ marginTop: '1rem', color: '#ff6666', fontSize: '0.875rem' }}>
                (Spectrographic Scanner not equipped)
              </p>
            )}
          </div>
        ) : (
          <div style={{ marginBottom: '2rem' }}>
            <table style={{ width: '100%', borderCollapse: 'collapse', textAlign: 'left' }}>
              <thead>
                <tr style={{ borderBottom: '1px solid rgba(255,255,255,0.2)' }}>
                  <th style={{ padding: '0.5rem', width: '50px' }}>#</th>
                  <th style={{ padding: '0.5rem' }}>SHIP</th>
                  <th style={{ padding: '0.5rem' }}>CLASS</th>
                  <th style={{ padding: '0.5rem' }}>OWNER</th>
                </tr>
              </thead>
              <tbody>
                {scanResults.ships?.map((s, idx) => (
                  <tr key={s.shipID} style={{ borderBottom: '1px solid rgba(255,255,255,0.1)', background: idx % 2 === 0 ? 'rgba(255,255,255,0.05)' : 'transparent' }}>
                    <td style={{ padding: '0.5rem' }}>{idx + 1}.</td>
                    <td style={{ padding: '0.5rem' }}>
                      <div style={{ display: 'flex', alignItems: 'center', gap: '0.5rem' }}>
                        {s.shipClassKey && (
                          <img src={`/assets/graphics/ships/${s.shipClassKey}.png`} alt="Ship" style={{ width: '40px', height: '40px', objectFit: 'contain' }} />
                        )}
                        {s.shipName || 'Unknown'}
                      </div>
                    </td>
                    <td style={{ padding: '0.5rem' }}>{shipClasses[s.shipClassKey]?.name || 'Unknown'}</td>
                    <td style={{ padding: '0.5rem', fontSize: '0.875rem' }}>
                      <div>OWNING PLAYER: {s.owningPlayerID < 0 ? 'ALIEN' : (s.owningPlayerName || 'Unknown')}</div>
                      <div>LOCATION: IN SPACE</div>
                    </td>
                  </tr>
                ))}
                {(!scanResults.ships || scanResults.ships.length === 0) && (
                  <tr>
                    <td colSpan={4} style={{ padding: '1rem', textAlign: 'center' }}>No ships detected in scan.</td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
        )}

        <div style={{ display: 'flex', gap: '0.5rem', justifyContent: 'center' }}>
          {!scanResults && hasSpectro && (
            <button className="sectorum-button primary" onClick={handleScan} disabled={isScanning}>
              {isScanning ? 'SCANNING...' : 'SCAN'}
            </button>
          )}
          <button className="sectorum-button primary" onClick={isRedSectorHalt && onContinueThroughDanger ? onContinueThroughDanger : onContinue}>
            {isRedSectorHalt ? 'CONTINUE THROUGH DANGER' : 'CONTINUE'}
          </button>
          <button className="sectorum-button" onClick={onStop}>
            STOP HERE
          </button>
        </div>
      </div>
    </SectorumModal>
  );
}
