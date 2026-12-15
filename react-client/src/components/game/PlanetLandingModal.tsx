import React from 'react';
import type { PlanetLandingWarning } from '../../state/planetStore';
import { SectorumPanel } from '../ui/SectorumPanel';
import { SectorumButton } from '../ui/SectorumButton';
import { SectorumSectionHeader } from '../ui/SectorumSectionHeader';

export interface PlanetLandingModalProps {
  warning: PlanetLandingWarning;
  landing: boolean;
  onConfirm: () => void;
  onCancel: () => void;
}

export function PlanetLandingModal({
  warning,
  landing,
  onConfirm,
  onCancel,
}: PlanetLandingModalProps) {
  const { title, messages, planet } = warning;

  return (
    <div className="sectorum-modal-backdrop" role="dialog" aria-modal="true">
      <SectorumPanel className="sectorum-modal-panel sectorum-landing-modal" corners>
        <SectorumSectionHeader
          eyebrow={`DESCENT PROTOCOL // ${planet.planetName.toUpperCase()}`}
          title={title}
          dot
          dotColor="amber"
        />

        <div className="sectorum-modal-body">
          <div className="sectorum-warning-paragraphs">
            {messages.map((msg, i) => (
              <p key={i}>{msg}</p>
            ))}
          </div>
        </div>

        <div className="sectorum-modal-actions">
          <SectorumButton
            variant="primary"
            disabled={landing}
            loading={landing}
            onClick={onConfirm}
          >
            Land Anyway
          </SectorumButton>
          <SectorumButton variant="quiet" disabled={landing} onClick={onCancel}>
            Abort Descent
          </SectorumButton>
        </div>
      </SectorumPanel>
    </div>
  );
}
