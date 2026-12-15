import React, { useEffect, useRef, useState } from 'react';
import type { Quest } from '../../models/quest';
import { sectorumApi } from '../../api/client';
import { useQuestStore } from '../../stores/useQuestStore';
import { useSessionStore } from '../../state/stores';
import { SectorumButton } from '../../components/ui/SectorumButton';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { getQuestRewardView } from './questFormatting';
import { isFirstFlightQuest, pendingFirstFlightQuest } from './tutorialQuest';

function questImageUrl(quest: Quest): string {
  const image = quest.questImage || 'dockmaster_jax.png';
  if (image.startsWith('/')) return image;
  if (image.startsWith('assets/')) return `/${image}`;
  if (image.includes('/')) return `/assets/images/${image}`;
  return `/assets/images/quests/${image}`;
}

export interface FirstFlightQuestOfferProps {
  galaxyId: number;
  playerId: number;
}

export const FirstFlightQuestOffer: React.FC<FirstFlightQuestOfferProps> = ({ galaxyId, playerId }) => {
  const quests = useQuestStore((state) => state.quests);
  const ensureFirstFlightQuest = useQuestStore((state) => state.ensureFirstFlightQuest);
  const acceptQuest = useQuestStore((state) => state.acceptQuest);
  const storeLoading = useQuestStore((state) => state.loading);
  const [offeredQuest, setOfferedQuest] = useState<Quest | null>(null);
  const offeredQuestId = useRef<number | null>(null);
  const [accepting, setAccepting] = useState(false);
  const sessionGuid = useSessionStore((state) => state.sessionGuid);

  useEffect(() => {
    if (!galaxyId || !playerId || !sessionGuid) return;
    void ensureFirstFlightQuest(sectorumApi, galaxyId, playerId);
  }, [ensureFirstFlightQuest, galaxyId, playerId, sessionGuid]);

  useEffect(() => {
    const pendingQuest = pendingFirstFlightQuest(quests);
    if (!pendingQuest || !isFirstFlightQuest(pendingQuest)) {
      setOfferedQuest(null);
      return;
    }

    if (offeredQuestId.current !== pendingQuest.questID) {
      offeredQuestId.current = pendingQuest.questID;
      setOfferedQuest(pendingQuest);
    }
  }, [quests]);

  const handleAccept = async () => {
    if (!offeredQuest || accepting) return;
    setAccepting(true);
    try {
      const accepted = await acceptQuest(sectorumApi, galaxyId, offeredQuest.questID, playerId);
      if (accepted) setOfferedQuest(null);
    } finally {
      setAccepting(false);
    }
  };

  return (
    <SectorumModal
      isOpen={!!offeredQuest}
      onClose={() => setOfferedQuest(null)}
      title={offeredQuest?.questName || 'First Flight'}
      eyebrow="DOCKMASTER JAX // FIRST FLIGHT"
      maxWidth="720px"
      disableBackdropClose
    >
      {offeredQuest && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: '1rem' }}>
          <div style={{ display: 'flex', gap: '1rem', alignItems: 'flex-start' }}>
            <img
              src={questImageUrl(offeredQuest)}
              alt="Dockmaster Jax"
              style={{ width: '120px', height: '120px', objectFit: 'cover', border: '1px solid var(--sectorum-border)' }}
              onError={(event) => {
                event.currentTarget.src = '/assets/images/quests/dockmaster_jax.png';
              }}
            />
            <div>
              <p style={{ whiteSpace: 'pre-line', marginTop: 0 }}>{offeredQuest.description}</p>
              <p className="text-primary" style={{ marginBottom: 0 }}>
                <strong>Reward:</strong> {getQuestRewardView(offeredQuest.reward)}
              </p>
            </div>
          </div>
          <div className="sectorum-modal-actions">
            <SectorumButton
              variant="primary"
              onClick={() => void handleAccept()}
              loading={accepting || storeLoading}
            >
              Accept Quest
            </SectorumButton>
          </div>
        </div>
      )}
    </SectorumModal>
  );
};

