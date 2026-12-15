import React, { useState } from 'react';
import { SectorumModal } from '../../ui/SectorumModal';
import { SectorumButton } from '../../ui/SectorumButton';
import { useCorporationStore } from '../../../state/useCorporationStore';
import { usePlayerStore } from '../../../state/stores';

export const DissolveCorporationModal: React.FC<{ onClose: () => void }> = ({ onClose }) => {
  const [confirmText, setConfirmText] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const { dissolveCorporation } = useCorporationStore();
  const { player } = usePlayerStore();

  const isValid = confirmText.trim().toLowerCase() === 'dissolve';

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!isValid || submitting) return;

    setSubmitting(true);
    const success = await dissolveCorporation();
    setSubmitting(false);
    if (success) onClose();
  };

  return (
    <SectorumModal isOpen={true} onClose={onClose} title="Dissolve Corporation">
      <form onSubmit={(e) => void handleSubmit(e)} className="sectorum-form-layout" style={{ minWidth: '350px' }}>
        <div className="sectorum-text-muted" style={{ marginBottom: '1.5rem', display: 'flex', flexDirection: 'column', gap: '0.5rem' }}>
          <p>
            You are about to dissolve <strong className="text-bright">{player?.corporationName}</strong>.
          </p>
          <p className="text-warning" style={{ margin: 0 }}>
            This action is permanent. All corporation assets, resources, and shared territories will be lost or unowned.
          </p>
        </div>

        <div className="sectorum-form-group">
          <label htmlFor="confirmDissolve" className="sectorum-label">
            Type <strong className="text-bright">DISSOLVE</strong> to confirm
          </label>
          <input
            id="confirmDissolve"
            type="text"
            className="sectorum-input"
            value={confirmText}
            onChange={(e) => setConfirmText(e.target.value)}
            disabled={submitting}
            autoComplete="off"
            placeholder="DISSOLVE"
          />
        </div>

        <div className="sectorum-form-actions" style={{ marginTop: '2rem', display: 'flex', justifyContent: 'flex-end', gap: '0.5rem' }}>
          <SectorumButton variant="ghost" onClick={onClose} disabled={submitting}>
            CANCEL
          </SectorumButton>
          <SectorumButton 
            type="submit" 
            variant="danger" 
            disabled={submitting || !isValid}
          >
            {submitting ? 'DISSOLVING...' : 'CONFIRM DISSOLVE'}
          </SectorumButton>
        </div>
      </form>
    </SectorumModal>
  );
};
