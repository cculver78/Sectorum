import React, { useState } from 'react';
import { useCommunicationsStore } from '../../state/useCommunicationsStore';
import { MailboxView } from './mail/MailboxView';
import { HailConversation } from './hail/HailConversation';
import { RadioView } from './radio/RadioView';
import { NewsFeedView } from './newsfeed/NewsFeedView';
import { PersonalNewsView } from './newsfeed/PersonalNewsView';
import { GalaxyPulsePanel } from '../activity/GalaxyPulsePanel';
import { SectorumTabs } from '../../components/ui/SectorumTabs';

export const CommunicationsView: React.FC = () => {
  const [activeTab, setActiveTab] = useState<'mail' | 'hail' | 'radio' | 'newsfeed' | 'personalnews' | 'galaxypulse'>('mail');
  const activeHailContact = useCommunicationsStore(state => state.activeHailContact);
  const unreadCount = useCommunicationsStore(state => state.unreadCount);

  // If a hail contact is opened, force the tab to 'hail'
  React.useEffect(() => {
    if (activeHailContact) {
      setActiveTab('hail');
    }
  }, [activeHailContact]);
  return (
    <div className="sectorum-comms-console">
      <div className="sectorum-comms-header" style={{ display: 'flex', flexDirection: 'column', alignItems: 'flex-start', gap: '1rem', borderBottom: 'none', paddingBottom: 0 }}>
        <h2 className="sectorum-view-title font-display" style={{ margin: 0 }}>COMMUNICATIONS CONSOLE</h2>
        <SectorumTabs
          activeTab={activeTab}
          onChange={setActiveTab}
          tabs={[
            { id: 'mail', label: 'Subspace Mail', badge: unreadCount > 0 ? unreadCount : undefined },
            { id: 'hail', label: 'Active Hail', badge: activeHailContact ? 'Live' : undefined, disabled: !activeHailContact },
            { id: 'radio', label: 'Subspace Radio' },
            { id: 'galaxypulse', label: 'Galaxy Pulse' },
            { id: 'newsfeed', label: 'News Feed' },
            { id: 'personalnews', label: 'Personal News' },
          ]}
        />
      </div>

      <div className="sectorum-comms-content">
        {activeTab === 'mail' && <MailboxView />}
        {activeTab === 'hail' && <HailConversation />}
        {activeTab === 'radio' && <RadioView />}
        {activeTab === 'galaxypulse' && <GalaxyPulsePanel />}
        {activeTab === 'newsfeed' && <NewsFeedView />}
        {activeTab === 'personalnews' && <PersonalNewsView />}
      </div>
    </div>
  );
};
