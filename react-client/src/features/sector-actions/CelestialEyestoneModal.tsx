import { useState } from 'react';
import { useSectorActionsStore } from '../../stores/useSectorActionsStore';
import { sectorumApi } from '../../api/client';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { SectorumButton } from '../../components/ui/SectorumButton';

interface Props {
  isOpen: boolean;
  onClose: () => void;
}

export function CelestialEyestoneModal({ isOpen, onClose }: Props) {
  const getPlanetsWithCitadelInRange = useSectorActionsStore(state => state.getPlanetsWithCitadelInRange);
  const working = useSectorActionsStore(state => state.working);
  
  const [result, setResult] = useState<string | null>(null);

  const handleActivate = async () => {
    const res = await getPlanetsWithCitadelInRange(sectorumApi);
    setResult(res || 'No result returned');
  };

  const closeAndReset = () => {
    setResult(null);
    onClose();
  };

  return (
    <SectorumModal
      isOpen={isOpen}
      onClose={closeAndReset}
      title="Celestial Eyestone"
      eyebrow="ANCIENT ARTIFACT"
      maxWidth="600px"
    >
      <div className="sectorum-modal-body">
        {!result ? (
          <>
            <p className="text-muted" style={{ marginBottom: '1rem' }}>
              Activating the Celestial Eyestone costs <strong>100 turns</strong> and reveals planets with citadels in range.
            </p>
            <div className="sectorum-modal-actions" style={{ justifyContent: 'flex-end' }}>
              <SectorumButton onClick={handleActivate} disabled={working} variant="primary">
                {working ? 'ACTIVATING...' : 'ACTIVATE EYESTONE'}
              </SectorumButton>
            </div>
          </>
        ) : (
          <>
            <pre style={{ background: '#111', padding: '1rem', border: '1px solid #333', whiteSpace: 'pre-wrap', color: '#4CAF50', fontFamily: 'monospace' }}>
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
