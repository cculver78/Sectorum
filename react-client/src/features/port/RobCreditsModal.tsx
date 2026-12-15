import React, { useState, useEffect } from 'react';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { SectorumButton } from '../../components/ui/SectorumButton';

interface RobCreditsModalProps {
  isOpen: boolean;
  onClose: () => void;
  onConfirm: (credits: number) => void;
  maxCredits: number;
}

export function RobCreditsModal({
  isOpen,
  onClose,
  onConfirm,
  maxCredits,
}: RobCreditsModalProps) {
  const [credits, setCredits] = useState(0);

  useEffect(() => {
    if (isOpen) {
      setCredits(0);
    }
  }, [isOpen]);

  const canConfirm = credits > 0 && credits <= maxCredits;

  const handleChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const val = Math.max(0, Math.min(maxCredits, parseInt(e.target.value) || 0));
    setCredits(val);
  };

  return (
    <SectorumModal isOpen={isOpen} onClose={onClose} title="ROB CREDITS">
      <div className="sectorum-modal-body">
        <div style={{ display: 'flex', flexDirection: 'column', gap: 'var(--sectorum-space-1, 0.25rem)' }}>
          <label className="text-sm font-mono text-muted">
            # CREDITS TO ROB {maxCredits <= 0 && '(EMPTY)'}
          </label>
          <input
            type="number"
            min="0"
            max={maxCredits}
            value={credits.toString()}
            onChange={handleChange}
            disabled={maxCredits <= 0}
            className="sectorum-input w-full"
          />
        </div>

        <div className="font-mono" style={{ fontSize: '0.875rem', marginTop: 'var(--sectorum-space-2, 0.5rem)' }}>
          Max Available: <span className="text-amber">${maxCredits.toLocaleString()}</span>
        </div>

        <div className="sectorum-modal-actions">
          <SectorumButton variant="ghost" onClick={onClose}>
            CANCEL
          </SectorumButton>
          <SectorumButton
            variant="danger"
            onClick={() => onConfirm(credits)}
            disabled={!canConfirm}
          >
            ROB
          </SectorumButton>
        </div>
      </div>
    </SectorumModal>
  );
}
