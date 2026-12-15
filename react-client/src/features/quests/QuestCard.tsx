import React from 'react';
import { Quest } from '../../models/quest';
import { getQuestProgressView } from './questFormatting';
import { QuestReward } from './QuestReward';
import { SectorumCard } from '../../components/ui/SectorumCard';
import { SectorumButton } from '../../components/ui/SectorumButton';

export interface QuestCardProps {
  quest: Quest;
  onAccept?: (quest: Quest) => void;
  onClaimReward?: (quest: Quest) => void;
  isActionLoading?: boolean;
}

export const QuestCard: React.FC<QuestCardProps> = ({ quest, onAccept, onClaimReward, isActionLoading }) => {
  const progressView = getQuestProgressView(quest);

  return (
    <SectorumCard 
      className={`mb-3 ${quest.active ? 'border-primary' : ''}`} 
      variant={quest.active ? 'active' : 'default'} 
      style={{ padding: '1rem', height: '100%', display: 'flex', flexDirection: 'column' }}
    >
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '1rem' }}>
        <h5 style={{ margin: 0, color: 'var(--sectorum-text-bright)' }}>{quest.questName}</h5>
        {quest.completed && quest.questData !== 'claimed' && <span style={{ color: 'var(--sectorum-text-success)' }}>Complete</span>}
        {quest.questData === 'claimed' && <span style={{ color: 'var(--sectorum-text-muted)' }}>Claimed</span>}
      </div>
      <div style={{ flex: 1, display: 'flex', flexDirection: 'column' }}>
        <p className="card-text">
          {quest.completed ? quest.completedDescription : quest.accepted ? quest.inProgressDescription : quest.description}
        </p>

        {quest.accepted && !quest.completed && progressView && (
          <div className="text-muted" style={{ marginBottom: '0.5rem' }}>
            <strong>Progress:</strong> {progressView}
          </div>
        )}

        <QuestReward quest={quest} onClaim={onClaimReward} isClaiming={isActionLoading} />

        {!quest.accepted && onAccept && (
          <SectorumButton
            variant="primary"
            style={{ marginTop: 'auto' }}
            onClick={() => onAccept(quest)}
            disabled={isActionLoading}
          >
            {isActionLoading ? 'Accepting...' : 'Accept Quest'}
          </SectorumButton>
        )}
      </div>
    </SectorumCard>
  );
};
