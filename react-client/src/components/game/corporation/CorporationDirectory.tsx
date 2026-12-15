import React, { useState } from 'react';
import { useCorporationStore } from '../../../state/useCorporationStore';
import { SectorumCard } from '../../ui/SectorumCard';
import { SectorumButton } from '../../ui/SectorumButton';
import { CorporationLogo } from './CorporationLogo';
import { CorporationDirectoryDetail } from './CorporationDirectoryDetail';
import type { CorporationDirectoryEntry } from '../../../models';
import { useGalaxyStore } from '../../../state/stores';

export const CorporationDirectory: React.FC = () => {
  const { directory, loadingDirectory, directoryError } = useCorporationStore();
  const [selectedCorp, setSelectedCorp] = useState<CorporationDirectoryEntry | null>(null);
  const galaxyId = useGalaxyStore((state) => state.activeGalaxyId) ?? 0;

  if (loadingDirectory && directory.length === 0) {
    return (
      <div style={{ padding: '2rem', textAlign: 'center' }} className="sectorum-text-muted">
        Loading directory...
      </div>
    );
  }

  if (directoryError) {
    return (
      <div style={{ padding: '2rem', textAlign: 'center' }} className="sectorum-text-danger">
        {directoryError}
      </div>
    );
  }

  if (selectedCorp) {
    return (
      <CorporationDirectoryDetail
        corp={selectedCorp}
        onBack={() => setSelectedCorp(null)}
      />
    );
  }

  return (
    <div className="sectorum-corp-directory">
      <h3 className="sectorum-view-title font-display" style={{ marginBottom: '1.5rem', fontSize: '1.5rem' }}>
        DIRECTORY LISTING
      </h3>

      {directory.length === 0 ? (
        <p className="sectorum-text-muted">No corporations are registered in this galaxy.</p>
      ) : (
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(320px, 1fr))', gap: '1rem' }}>
          {directory.map((corp) => (
            <SectorumCard
              key={corp.corporationID}
              className="sectorum-directory-card"
              style={{ display: 'flex', alignItems: 'center', gap: '1rem', padding: '1rem' }}
            >
              <CorporationLogo
                galaxyId={galaxyId}
                corporationId={corp.corporationID}
                hasCustomLogo={corp.hasCustomLogo}
                customLogoRevision={corp.customLogoRevision}
                size="sm"
              />
              <div style={{ flex: 1, minWidth: 0 }}>
                <h4 className="sectorum-entity-title" style={{ margin: 0, fontSize: '1.2rem', whiteSpace: 'nowrap', overflow: 'hidden', textOverflow: 'ellipsis' }}>
                  {corp.corporationName}
                </h4>
                <div className="sectorum-text-muted font-mono" style={{ fontSize: '0.8rem', marginTop: '0.25rem' }}>
                  CEO: <strong className="text-bright">{corp.ceoName}</strong>
                </div>
                <div className="sectorum-text-muted font-mono" style={{ fontSize: '0.8rem' }}>
                  MEMBERS: {corp.members.length}
                </div>
              </div>
              <SectorumButton
                variant="secondary"
                size="sm"
                onClick={() => setSelectedCorp(corp)}
              >
                VIEW
              </SectorumButton>
            </SectorumCard>
          ))}
        </div>
      )}
    </div>
  );
};
