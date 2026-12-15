import React from 'react';
import { SectorumButton } from '../../components/ui/SectorumButton';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { useQuestStore } from '../../stores/useQuestStore';
import { usePlayerStore } from '../../state/stores';
import type { SectorItem } from '../../models';
import { getSectorItemPresentation, isCapricaQuestItem, isCapricaQuestFinished } from '../sector/sectorItemPresentation';

interface Props {
  isOpen: boolean;
  onClose: () => void;
  onViewQuests: () => void;
  item: SectorItem | null;
}

export const QuestItemModal: React.FC<Props> = ({ isOpen, onClose, onViewQuests, item }) => {
  const quests = useQuestStore((state) => state.quests);
  const player = usePlayerStore((state) => state.player);
  const isCapricaFinished = isCapricaQuestFinished(quests, player);
  const hasCapricaQuest = quests.some((quest) => quest.questKey === 'caprica');

  if (!item || !isCapricaQuestItem(item) || isCapricaFinished) return null;

  const presentation = getSectorItemPresentation(item, hasCapricaQuest, isCapricaFinished);
  if (!presentation) return null;

  return (
    <SectorumModal isOpen={isOpen} onClose={onClose} title="QUEST ITEM" eyebrow="CAPRICA DISCOVERY">
      <div className="sectorum-modal-body">
        <div style={{ display: 'flex', alignItems: 'center', gap: '1.25rem', marginBottom: '1.5rem' }}>
          <img
            src={presentation.imageUrl}
            alt="Caprica quest item"
            style={{ width: '112px', height: '112px', objectFit: 'cover', border: '1px solid var(--sectorum-border)' }}
          />
          <div>
            <h3 style={{ margin: 0, color: 'var(--sectorum-text-bright)' }}>{presentation.subtitle}</h3>
            <p className="text-muted" style={{ margin: '0.5rem 0 0' }}>{presentation.extra}</p>
          </div>
        </div>

        <p className="text-muted" style={{ marginBottom: '1rem' }}>
          {hasCapricaQuest
            ? 'This map fragment contains another clue pointing toward the lost world of Caprica.'
            : 'This mysterious tablet is connected to the Caprica quest. Visit the quest log to learn more.'}
        </p>

        <div className="sectorum-alert sectorum-alert-info">
          This is a quest discovery, not a recoverable owned sector deployment.
        </div>

        <div className="sectorum-modal-actions">
          <SectorumButton variant="ghost" onClick={onClose}>
            CLOSE
          </SectorumButton>
          <SectorumButton variant="primary" onClick={onViewQuests}>
            VIEW QUESTS
          </SectorumButton>
        </div>
      </div>
    </SectorumModal>
  );
};
