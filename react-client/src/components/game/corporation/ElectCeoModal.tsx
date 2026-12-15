import React, { useState } from 'react';
import type { Player } from '../../../models';
import { SectorumModal } from '../../ui/SectorumModal';
import { SectorumButton } from '../../ui/SectorumButton';
import { useCorporationStore } from '../../../state/useCorporationStore';

export interface ElectCeoModalProps {
  onClose: () => void;
  members: Player[];
  ceoPlayerId: number;
}

export const ElectCeoModal: React.FC<ElectCeoModalProps> = ({ onClose, members, ceoPlayerId }) => {
  const [selectedPlayerId, setSelectedPlayerId] = useState<number>(0);
  const [submitting, setSubmitting] = useState(false);
  const { electCeo } = useCorporationStore();

  const eligibleMembers = members.filter((m) => m.playerID !== ceoPlayerId);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!selectedPlayerId || submitting) return;

    setSubmitting(true);
    const success = await electCeo(selectedPlayerId);
    setSubmitting(false);
    if (success) onClose();
  };

  return (
    <SectorumModal isOpen={true} onClose={onClose} title="Transfer Leadership">
      <form onSubmit={(e) => void handleSubmit(e)} className="sectorum-form-layout" style={{ minWidth: '300px' }}>
        <p className="sectorum-text-muted" style={{ marginBottom: '1.5rem' }}>
          Select a member to inherit the title of CEO. <strong className="text-warning">Warning: You will lose your CEO privileges immediately.</strong>
        </p>

        {eligibleMembers.length === 0 ? (
          <p className="sectorum-text-muted text-center" style={{ padding: '2rem 0' }}>
            There are no other members in the corporation to transfer leadership to.
          </p>
        ) : (
          <div className="sectorum-form-group">
            <label htmlFor="newCeo" className="sectorum-label">New CEO</label>
            <select
              id="newCeo"
              className="sectorum-input"
              value={selectedPlayerId}
              onChange={(e) => setSelectedPlayerId(Number(e.target.value))}
              disabled={submitting}
              required
            >
              <option value={0} disabled>Select a commander...</option>
              {eligibleMembers.map((m) => (
                <option key={m.playerID} value={m.playerID}>
                  {m.playerName}
                </option>
              ))}
            </select>
          </div>
        )}

        <div className="sectorum-form-actions" style={{ marginTop: '2rem', display: 'flex', justifyContent: 'flex-end', gap: '0.5rem' }}>
          <SectorumButton variant="ghost" onClick={onClose} disabled={submitting}>
            CANCEL
          </SectorumButton>
          <SectorumButton 
            type="submit" 
            variant="danger" 
            disabled={submitting || !selectedPlayerId || eligibleMembers.length === 0}
          >
            {submitting ? 'TRANSFERRING...' : 'CONFIRM TRANSFER'}
          </SectorumButton>
        </div>
      </form>
    </SectorumModal>
  );
};
