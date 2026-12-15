import React from 'react';
import { useQuestStore, selectActiveQuest } from '../../stores/useQuestStore';
import { getQuestProgressView } from './questFormatting';

export interface CurrentQuestPanelProps {
  onOpenQuests: () => void;
}

export const CurrentQuestPanel: React.FC<CurrentQuestPanelProps> = ({ onOpenQuests }) => {
  const activeQuest = useQuestStore(selectActiveQuest);

  if (!activeQuest) return null;

  const progressView = getQuestProgressView(activeQuest);

  return (
    <div 
      className="current-quest-panel sectorum-alert sectorum-alert-info" 
      onClick={onOpenQuests}
      style={{ cursor: 'pointer', display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '1rem' }}
    >
      <div>
        <strong>Active Objective:</strong> {activeQuest.questName}
        <div style={{ fontSize: '0.875rem', marginTop: '0.25rem' }}>{activeQuest.inProgressDescription}</div>
        {progressView && (
          <div className="text-primary" style={{ fontSize: '0.875rem', fontWeight: 'bold', marginTop: '0.25rem' }}>{progressView}</div>
        )}
      </div>
      <div>
        <i className="bi bi-chevron-right"></i>
      </div>
    </div>
  );
};
