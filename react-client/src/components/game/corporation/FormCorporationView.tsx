import React, { useState } from 'react';
import { SectorumCard } from '../../ui/SectorumCard';
import { SectorumButton } from '../../ui/SectorumButton';
import { useCorporationStore } from '../../../state/useCorporationStore';

export const FormCorporationView: React.FC = () => {
  const [corpName, setCorpName] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const formCorporation = useCorporationStore((state) => state.formCorporation);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!corpName.trim() || submitting) return;

    setSubmitting(true);
    await formCorporation(corpName.trim());
    setSubmitting(false);
  };

  return (
    <SectorumCard className="sectorum-corp-form">
      <h3 className="sectorum-entity-title">Form a New Corporation</h3>
      <p className="sectorum-text-muted" style={{ marginBottom: '1.5rem' }}>
        Establish a new corporation to collaborate with other commanders, pool resources, and share assets.
      </p>

      <form onSubmit={(e) => void handleSubmit(e)} className="sectorum-form-layout sectorum-corp-form-row">
        <div className="sectorum-form-group">
          <label htmlFor="corpName" className="sectorum-label">
            Corporation Name
          </label>
          <input
            id="corpName"
            type="text"
            className="sectorum-input"
            value={corpName}
            onChange={(e) => setCorpName(e.target.value)}
            placeholder="Enter a unique name..."
            disabled={submitting}
            maxLength={32}
            autoComplete="off"
            required
          />
        </div>
        <div className="sectorum-form-actions">
          <SectorumButton
            type="submit"
            variant="primary"
            size="md"
            disabled={submitting || !corpName.trim()}
          >
            {submitting ? 'FORMING...' : 'FORM CORPORATION'}
          </SectorumButton>
        </div>
      </form>
    </SectorumCard>
  );
};
