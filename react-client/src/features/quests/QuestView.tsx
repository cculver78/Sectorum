import React, { useEffect } from 'react';
import { useQuestStore, selectAvailableQuests, selectActiveQuest, selectCompletedQuests, selectRewardReadyQuests } from '../../stores/useQuestStore';
import { usePlayerStore, useGalaxyStore } from '../../state/stores';
import { QuestCard } from './QuestCard';
import { sectorumApi } from '../../api/client';
import { useShallow } from 'zustand/react/shallow';

export const QuestView: React.FC = () => {
  const galaxyId = useGalaxyStore((state) => state.activeGalaxyId);
  const player = usePlayerStore((state) => state.player);
  const acceptQuest = useQuestStore((state) => state.acceptQuest);
  const claimReward = useQuestStore((state) => state.claimReward);
  const evaluateQuests = useQuestStore((state) => state.evaluateQuests);
  const loading = useQuestStore((state) => state.loading);
  const error = useQuestStore((state) => state.error);

  const availableQuests = useQuestStore(useShallow(selectAvailableQuests));
  const activeQuest = useQuestStore(selectActiveQuest);
  const rewardReadyQuests = useQuestStore(useShallow(selectRewardReadyQuests));
  const completedQuests = useQuestStore(useShallow(selectCompletedQuests));

  useEffect(() => {
    if (galaxyId && player) {
      // Evaluate quests explicitly on opening the view, as per the established pattern
      evaluateQuests(sectorumApi, galaxyId, player.playerID);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps -- player object ref changes on every store update; depend only on stable scalars
  }, [galaxyId, player?.playerID]);

  const handleAccept = (questId: number) => {
    if (galaxyId && player) {
      acceptQuest(sectorumApi, galaxyId, questId, player.playerID);
    }
  };

  const handleClaim = async (questId: number) => {
    if (galaxyId && player) {
      const claimed = await claimReward(sectorumApi, galaxyId, questId, player.playerID);
      if (claimed) {
        // Reload player to fetch authoritative state (credits, items) from reward
        await usePlayerStore.getState().load(galaxyId);
      }
    }
  };

  return (
    <div className="sectorum-game-view">
      <div className="sectorum-game-scroll-container">
        <div className="sectorum-game-content-inner" style={{ maxWidth: '960px' }}>
          <div className="sectorum-game-content-header" style={{ marginBottom: '2rem' }}>
            <h2 className="sectorum-view-title font-display" style={{ margin: 0 }}>QUESTS & TUTORIALS</h2>
          </div>
          {error && <div className="sectorum-alert sectorum-alert-danger">{error}</div>}

      {activeQuest && (
        <section style={{ marginBottom: '1rem' }}>
          <h4 className="text-primary">Active Objective</h4>
          <QuestCard 
            quest={activeQuest} 
            isActionLoading={loading} 
            onClaimReward={() => handleClaim(activeQuest.questID)}
          />
        </section>
      )}

      {rewardReadyQuests.length > 0 && (
        <section style={{ marginBottom: '1rem' }}>
          <h4 className="text-success">Ready to Claim</h4>
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(350px, 1fr))', gap: '1rem' }}>
            {rewardReadyQuests.map(q => (
              <QuestCard 
                key={q.questID} 
                quest={q} 
                isActionLoading={loading} 
                onClaimReward={() => handleClaim(q.questID)}
              />
            ))}
          </div>
        </section>
      )}

      {availableQuests.length > 0 && (
        <section style={{ marginBottom: '1rem' }}>
          <h4>Available</h4>
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(350px, 1fr))', gap: '1rem' }}>
            {availableQuests.map(q => (
              <QuestCard 
                key={q.questID} 
                quest={q} 
                isActionLoading={loading} 
                onAccept={() => handleAccept(q.questID)}
              />
            ))}
          </div>
        </section>
      )}

      {completedQuests.length > 0 && (
        <section style={{ marginBottom: '1rem' }}>
          <h4>Completed</h4>
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(350px, 1fr))', gap: '1rem' }}>
            {completedQuests.map(q => (
              <QuestCard key={q.questID} quest={q} />
            ))}
          </div>
        </section>
      )}
        </div>
      </div>
    </div>
  );
};
