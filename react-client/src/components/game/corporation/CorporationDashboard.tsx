import React, { useState } from 'react';
import { usePlayerStore } from '../../../state/stores';
import { useCorporationStore } from '../../../state/useCorporationStore';
import { SectorumPanel } from '../../ui/SectorumPanel';
import { SectorumCard } from '../../ui/SectorumCard';
import { SectorumButton } from '../../ui/SectorumButton';
import { CorporationLogo } from './CorporationLogo';
import { MemberList } from './MemberList';
import { InviteMemberModal } from './InviteMemberModal';
import { ElectCeoModal } from './ElectCeoModal';
import { DissolveCorporationModal } from './DissolveCorporationModal';
import { SectorumTabs } from '../../ui/SectorumTabs';
import { CorporationAssets, type CorporationAssetTab } from './CorporationAssets';
import { ShipOwnershipApprovals } from './ShipOwnershipApprovals';
import { CorporationCustomization } from './CorporationCustomization';

type CorporationTab = 'management' | 'customization' | CorporationAssetTab;

export const CorporationDashboard: React.FC = () => {
  const { player } = usePlayerStore();
  const { directory, members, leaveCorporation } = useCorporationStore();
  
  const [showInviteModal, setShowInviteModal] = useState(false);
  const [showElectModal, setShowElectModal] = useState(false);
  const [showDissolveModal, setShowDissolveModal] = useState(false);
  const [showLeaveModal, setShowLeaveModal] = useState(false);
  const [processingLeave, setProcessingLeave] = useState(false);
  const [activeTab, setActiveTab] = useState<CorporationTab>('management');
  const { loadAssets } = useCorporationStore();

  if (!player || player.corporationID === 0) return null;

  // Find our corp details from the directory
  const myCorp = directory.find((c) => c.corporationID === player.corporationID);
  
  // The server may not have populated the directory yet
  const hasCustomLogo = myCorp?.hasCustomLogo || false;
  const customLogoRevision = myCorp?.customLogoRevision || 0;
  
  const isCEO = myCorp?.ceoPlayerID === player.playerID;

  const handleLeave = async () => {
    if (processingLeave) return;
    setProcessingLeave(true);
    await leaveCorporation();
    setProcessingLeave(false);
    setShowLeaveModal(false);
  };

  const handleTabChange = (tab: CorporationTab) => {
    setActiveTab(tab);
    if (tab !== 'management' && tab !== 'customization') void loadAssets();
  };

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: '1.25rem' }}>
      <SectorumTabs
        variant="underline"
        activeTab={activeTab}
        onChange={handleTabChange}
        tabs={[
          { id: 'management', label: 'Management' },
          { id: 'customization', label: 'Customization' },
          { id: 'planets', label: 'Planets' },
          { id: 'mines', label: 'Mines' },
          { id: 'fighters', label: 'Fighters' },
        ]}
      />
      {activeTab === 'management' && (
      <SectorumPanel corners className="sectorum-corp-dashboard" style={{ padding: '2rem' }}>
        <div style={{ display: 'flex', alignItems: 'flex-start', gap: '2rem', flexWrap: 'wrap' }}>
          <CorporationLogo
            galaxyId={player.galaxyID}
            corporationId={player.corporationID}
            hasCustomLogo={hasCustomLogo}
            customLogoRevision={customLogoRevision}
            size="lg"
          />
          <div style={{ flex: 1, minWidth: '300px' }}>
            <h3 className="sectorum-entity-title" style={{ fontSize: '2rem', marginBottom: '0.5rem' }}>
              {player.corporationName}
            </h3>
            <div className="sectorum-text-muted font-mono" style={{ display: 'flex', gap: '1.5rem', marginBottom: '1rem' }}>
              <span>MEMBERS: <strong className="text-bright">{members.length}</strong></span>
              {myCorp && <span>CEO: <strong className="text-bright">{myCorp.ceoName}</strong></span>}
            </div>
            
            <div className="sectorum-corp-actions" style={{ display: 'flex', gap: '1rem', flexWrap: 'wrap', marginTop: '1rem' }}>
              {isCEO ? (
                <>
                  <SectorumButton variant="primary" onClick={() => setShowInviteModal(true)}>
                    INVITE PLAYER
                  </SectorumButton>
                  <SectorumButton variant="secondary" onClick={() => setShowElectModal(true)}>
                    TRANSFER LEADERSHIP
                  </SectorumButton>
                  <SectorumButton variant="danger" onClick={() => setShowDissolveModal(true)}>
                    DISSOLVE CORPORATION
                  </SectorumButton>
                </>
              ) : (
                <SectorumButton variant="danger" onClick={() => setShowLeaveModal(true)}>
                  LEAVE CORPORATION
                </SectorumButton>
              )}
            </div>
          </div>
        </div>

        <hr style={{ border: 'none', borderBottom: '1px solid var(--sectorum-border)', margin: '2rem 0' }} />
        
        <MemberList members={members} ceoPlayerId={myCorp?.ceoPlayerID || 0} />
        <ShipOwnershipApprovals />
      </SectorumPanel>
      )}

      {activeTab === 'customization' && <CorporationCustomization isCeo={isCEO} />}

      {activeTab !== 'management' && activeTab !== 'customization' && <CorporationAssets tab={activeTab} />}

      {/* Modals */}
      {showInviteModal && <InviteMemberModal onClose={() => setShowInviteModal(false)} />}
      {showElectModal && <ElectCeoModal onClose={() => setShowElectModal(false)} members={members} ceoPlayerId={myCorp?.ceoPlayerID || 0} />}
      {showDissolveModal && <DissolveCorporationModal onClose={() => setShowDissolveModal(false)} />}
      
      {showLeaveModal && (
        <div className="sectorum-modal-overlay">
          <SectorumCard className="sectorum-modal" style={{ maxWidth: '400px' }}>
            <h3 className="sectorum-entity-title text-danger">Confirm Departure</h3>
            <p className="sectorum-text-muted" style={{ margin: '1rem 0 2rem' }}>
              Are you sure you want to leave {player.corporationName}? You will lose access to all corporate assets and shared territory.
            </p>
            <div className="sectorum-modal-actions">
              <SectorumButton variant="ghost" onClick={() => setShowLeaveModal(false)}>
                CANCEL
              </SectorumButton>
              <SectorumButton variant="danger" onClick={() => void handleLeave()} disabled={processingLeave}>
                {processingLeave ? 'LEAVING...' : 'CONFIRM LEAVE'}
              </SectorumButton>
            </div>
          </SectorumCard>
        </div>
      )}
    </div>
  );
};
