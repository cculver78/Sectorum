import React from 'react';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { GalaxyPulsePanel } from './GalaxyPulsePanel';

export interface GalaxyPulseModalProps {
  isOpen: boolean;
  onClose: () => void;
}

export function GalaxyPulseModal({ isOpen, onClose }: GalaxyPulseModalProps) {
  return (
    <SectorumModal
      isOpen={isOpen}
      onClose={onClose}
      title="GALAXY PULSE"
      eyebrow="SUBSPACE OBSERVATORY // LIVE DISPATCH"
      maxWidth="1000px"
    >
      <GalaxyPulsePanel isModalView onClose={onClose} />
    </SectorumModal>
  );
}
