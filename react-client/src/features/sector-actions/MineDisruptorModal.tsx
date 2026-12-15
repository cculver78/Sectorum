import { useState } from 'react';
import { useSectorActionsStore } from '../../stores/useSectorActionsStore';
import { useSectorStore } from '../../state/stores';
import { sectorumApi } from '../../api/client';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { SectorumButton } from '../../components/ui/SectorumButton';

interface Props {
  isOpen: boolean;
  onClose: () => void;
}

export function MineDisruptorModal({ isOpen, onClose }: Props) {
  const sector = useSectorStore(state => state.sector);
  const fireMineDisruptors = useSectorActionsStore(state => state.fireMineDisruptors);
  const working = useSectorActionsStore(state => state.working);
  
  const [selectedTarget, setSelectedTarget] = useState<number | ''>('');
  const [count, setCount] = useState<number>(1);
  const [result, setResult] = useState<string | null>(null);

  if (!sector) return null;

  const handleFire = async () => {
    if (selectedTarget === '') return;
    const res = await fireMineDisruptors(sectorumApi, selectedTarget, count, 'P');
    if (res === 'NONE') {
      setResult('NO MINES WERE DISRUPTED.');
    } else if (res && /^\d+$/.test(res)) {
      setResult(`${res} MINES DISRUPTED SUCCESSFULLY.`);
    } else {
      setResult(res || 'No result returned');
    }
  };

  const closeAndReset = () => {
    setResult(null);
    setSelectedTarget('');
    setCount(1);
    onClose();
  };

  const isImperialSpace = sector.territoryID === 1;

  return (
    <SectorumModal
      isOpen={isOpen}
      onClose={closeAndReset}
      title="Fire Mine Disruptors"
      eyebrow="WEAPON SYSTEM"
      maxWidth="600px"
    >
      <div className="sectorum-modal-body">
        {!result ? (
          <>
            <p className="text-muted" style={{ marginBottom: '1rem' }}>
              Target an adjacent sector and enter the number of disruptors to fire.
            </p>
            <div style={{ display: 'flex', gap: '10px', marginBottom: '1rem' }}>
              <select
                value={selectedTarget}
                onChange={(e) => setSelectedTarget(e.target.value === '' ? '' : Number(e.target.value))}
                className="sectorum-input"
                style={{ flex: 1, padding: '0.5rem' }}
                disabled={isImperialSpace}
              >
                <option value="" disabled>Select Target Sector</option>
                {sector.warps.map(w => (
                  <option key={w.warpID} value={w.sectorNumberTo}>
                    Sector {w.sectorNumberTo}
                  </option>
                ))}
              </select>
              <input
                type="number"
                min="1"
                value={count}
                onChange={(e) => setCount(Math.max(1, Number(e.target.value)))}
                className="sectorum-input"
                style={{ width: '100px', padding: '0.5rem' }}
                disabled={isImperialSpace}
              />
            </div>
            {isImperialSpace && (
              <p style={{ color: 'var(--sectorum-danger)', marginBottom: '1rem', fontWeight: 'bold' }}>
                WEAPONS CANNOT BE FIRED IN IMPERIAL SPACE
              </p>
            )}
            <div className="sectorum-modal-actions" style={{ justifyContent: 'flex-end' }}>
              <SectorumButton onClick={handleFire} disabled={selectedTarget === '' || working || isImperialSpace} variant="primary">
                {working ? 'FIRING...' : 'FIRE DISRUPTORS'}
              </SectorumButton>
            </div>
          </>
        ) : (
          <div className="text-center">
            <h3 style={{ color: 'var(--sectorum-success)', marginBottom: '1rem', fontWeight: 'bold' }}>
              {result}
            </h3>
            <div className="sectorum-modal-actions" style={{ justifyContent: 'center', marginTop: '2rem' }}>
              <SectorumButton variant="primary" onClick={closeAndReset}>DONE</SectorumButton>
            </div>
          </div>
        )}
      </div>
    </SectorumModal>
  );
}
