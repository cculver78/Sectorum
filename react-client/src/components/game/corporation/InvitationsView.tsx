import React, { useState } from 'react';
import { SectorumCard } from '../../ui/SectorumCard';
import { SectorumButton } from '../../ui/SectorumButton';
import { useCorporationStore } from '../../../state/useCorporationStore';
import { CorporationLogo } from './CorporationLogo';

export const InvitationsView: React.FC = () => {
  const { invites, answerInvite } = useCorporationStore();
  const [processingId, setProcessingId] = useState<number | null>(null);

  if (!invites || invites.length === 0) return null;

  const handleAnswer = async (corporationId: number, accept: boolean) => {
    if (processingId !== null) return;
    setProcessingId(corporationId);
    await answerInvite(corporationId, accept);
    setProcessingId(null);
  };

  return (
    <div className="sectorum-invitations-list" style={{ marginTop: '2rem', display: 'flex', flexDirection: 'column', gap: '1rem' }}>
      <h3 className="sectorum-eyebrow">PENDING INVITATIONS ({invites.length})</h3>
      {invites.map((invite) => (
        <SectorumCard key={invite.corporationID} className="sectorum-invite-card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: '1rem' }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: '1rem' }}>
              <CorporationLogo
                galaxyId={invite.galaxyID}
                corporationId={invite.corporationID}
                hasCustomLogo={invite.hasCustomLogo}
                customLogoRevision={invite.customLogoRevision}
                size="sm"
              />
              <div>
                <h4 className="sectorum-entity-title" style={{ margin: 0, fontSize: '1.1rem' }}>
                  {invite.corporationName}
                </h4>
                <div className="sectorum-text-muted" style={{ fontSize: '0.85rem' }}>
                  Invited by CEO: <strong className="text-bright">{invite.owningPlayerName}</strong>
                </div>
              </div>
            </div>
            <div style={{ display: 'flex', gap: '0.5rem' }}>
              <SectorumButton
                variant="ghost"
                onClick={() => void handleAnswer(invite.corporationID, false)}
                disabled={processingId === invite.corporationID}
              >
                DECLINE
              </SectorumButton>
              <SectorumButton
                variant="primary"
                onClick={() => void handleAnswer(invite.corporationID, true)}
                disabled={processingId === invite.corporationID}
              >
                ACCEPT
              </SectorumButton>
            </div>
          </div>
        </SectorumCard>
      ))}
    </div>
  );
};
