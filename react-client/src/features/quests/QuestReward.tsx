import React from 'react';
import { Quest } from '../../models/quest';
import { getQuestRewardView } from './questFormatting';
import { SectorumButton } from '../../components/ui/SectorumButton';

export interface QuestRewardProps {
  quest: Quest;
  onClaim?: (quest: Quest) => void;
  isClaiming?: boolean;
}

export const QuestReward: React.FC<QuestRewardProps> = ({ quest, onClaim, isClaiming }) => {
  const isRewardReady = quest.completed && quest.questData !== 'claimed';
  const rewardText = getQuestRewardView(quest.reward);

  return (
    <div className="quest-reward">
      <div className="reward-text">
        <strong>Reward:</strong> {rewardText}
      </div>
      {isRewardReady && onClaim && (
        <SectorumButton
          variant="primary"
          style={{ marginTop: '0.5rem' }}
          onClick={() => onClaim(quest)}
          disabled={isClaiming}
        >
          {isClaiming ? 'Claiming...' : 'Claim Reward'}
        </SectorumButton>
      )}
      {quest.questData === 'claimed' && (
        <div className="text-success" style={{ marginTop: '0.5rem' }}>Reward Claimed</div>
      )}
    </div>
  );
};
