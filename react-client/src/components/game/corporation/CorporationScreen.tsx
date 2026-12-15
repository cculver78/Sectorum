import React, { useEffect, useState } from 'react';
import { usePlayerStore } from '../../../state/stores';
import { useCorporationStore } from '../../../state/useCorporationStore';
import { FormCorporationView } from './FormCorporationView';
import { InvitationsView } from './InvitationsView';
import { CorporationDashboard } from './CorporationDashboard';
import { CorporationDirectory } from './CorporationDirectory';
import { SectorumPanel } from '../../ui/SectorumPanel';
import { SectorumTabs } from '../../ui/SectorumTabs';

export const CorporationScreen: React.FC = () => {
  const { player } = usePlayerStore();
  const { loadInvites, loadMembers, loadDirectory, loadOwnershipApprovals } = useCorporationStore();
  const [activeTab, setActiveTab] = useState<'overview' | 'directory'>('overview');

  useEffect(() => {
    // Reload invites whenever we open the corporation screen
    if (player && player.corporationID === 0) {
      void loadInvites();
    }
    
    // Always load directory so we can find our own corp details if needed
    void loadDirectory();

    if (player && player.corporationID > 0) {
      void loadMembers();
      void loadOwnershipApprovals();
    }
  }, [player, player?.corporationID, loadInvites, loadMembers, loadDirectory, loadOwnershipApprovals]);

  if (!player) return null;

  return (
    <div className="sectorum-game-view">
      <div className="sectorum-game-scroll-container">
        <div className="sectorum-game-content-inner" style={{ maxWidth: '960px' }}>
          <div className="sectorum-game-content-header" style={{ marginBottom: '2rem', display: 'flex', flexDirection: 'column', gap: '1rem' }}>
            <h2 className="sectorum-view-title font-display" style={{ margin: 0 }}>CORPORATION REGISTRY</h2>
            <SectorumTabs
              activeTab={activeTab}
              onChange={setActiveTab}
              tabs={[
                { id: 'overview', label: player.corporationID > 0 ? 'My Corporation' : 'Overview' },
                { id: 'directory', label: 'Directory' }
              ]}
            />
          </div>
          {activeTab === 'overview' && (
            <>
              {player.corporationID > 0 ? (
                <CorporationDashboard />
              ) : (
                <div style={{ display: 'grid', gap: '2rem' }}>
                  <FormCorporationView />
                  <InvitationsView />
                </div>
              )}
            </>
          )}

          {activeTab === 'directory' && (
            <SectorumPanel corners style={{ padding: '2rem' }}>
              <CorporationDirectory />
            </SectorumPanel>
          )}
        </div>
      </div>
    </div>
  );
};
