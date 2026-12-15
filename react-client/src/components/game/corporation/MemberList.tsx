import React, { useState } from 'react';
import type { Player } from '../../../models';
import { SectorumCard } from '../../ui/SectorumCard';
import { SectorumButton } from '../../ui/SectorumButton';
import { CommanderPicture } from '../../ui/CommanderPicture';
import { useCommunicationsStore } from '../../../state/useCommunicationsStore';
import { useCorporationStore } from '../../../state/useCorporationStore';
import { usePlayerStore } from '../../../state/stores';

export interface MemberListProps {
  members: Player[];
  ceoPlayerId: number;
}

export const MemberList: React.FC<MemberListProps> = ({ members, ceoPlayerId }) => {
  const { openComposer } = useCommunicationsStore();
  const { removeMember } = useCorporationStore();
  const { player } = usePlayerStore();
  const [memberToRemove, setMemberToRemove] = useState<Player | null>(null);
  const [removing, setRemoving] = useState(false);

  if (!members || members.length === 0) return null;

  const sorted = [...members].sort((a, b) => {
    if (a.playerID === ceoPlayerId) return -1;
    if (b.playerID === ceoPlayerId) return 1;
    return a.playerName.localeCompare(b.playerName);
  });
  const canRemoveMembers = player?.playerID === ceoPlayerId;

  const confirmRemove = async () => {
    if (!memberToRemove || removing) return;
    setRemoving(true);
    const removed = await removeMember(memberToRemove.playerID, memberToRemove.playerName);
    setRemoving(false);
    if (removed) setMemberToRemove(null);
  };

  return (
    <div className="sectorum-corp-members">
      <h3 className="sectorum-eyebrow" style={{ marginBottom: '1rem' }}>ROSTER</h3>
      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(300px, 1fr))', gap: '1rem' }}>
        {sorted.map((member) => {
          const isCEO = member.playerID === ceoPlayerId;
          const hasCustom = Boolean(member.hasCustomPlayerPicture ?? member.HasCustomPlayerPicture);
          const revision = member.playerPictureRevision ?? member.PlayerPictureRevision ?? 0;
          
          return (
            <SectorumCard key={member.playerID} className="sectorum-member-card" style={{ padding: '1rem', display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
              <div style={{ display: 'flex', alignItems: 'center', gap: '0.75rem' }}>
                <CommanderPicture
                  userId={member.userID}
                  hasCustom={hasCustom}
                  revision={revision}
                  size={40}
                  shape="circle"
                  alt={member.playerName}
                />
                <div>
                  <div style={{ display: 'flex', alignItems: 'center', gap: '0.5rem' }}>
                    <span className="sectorum-entity-title" style={{ fontSize: '1.1rem', margin: 0 }}>
                      {member.playerName}
                    </span>
                    {isCEO && (
                      <span className="sectorum-badge sectorum-badge-warning sectorum-badge-sm">CEO</span>
                    )}
                  </div>
                  <div className="sectorum-text-muted font-mono" style={{ fontSize: '0.8rem', marginTop: '0.25rem' }}>
                    EXP: {member.experience.toLocaleString()} • LVL: {member.currentLevel}
                  </div>
                </div>
              </div>
              
              <div style={{ display: 'flex', gap: '0.5rem', alignItems: 'center' }}>
                <SectorumButton
                  variant="ghost"
                  size="sm"
                  onClick={() => openComposer({ toPlayerName: member.playerName })}
                >
                  HAIL
                </SectorumButton>
                {canRemoveMembers && !isCEO && (
                  <SectorumButton variant="danger" size="sm" onClick={() => setMemberToRemove(member)}>
                    KICK
                  </SectorumButton>
                )}
              </div>
            </SectorumCard>
          );
        })}
      </div>
      {memberToRemove && (
        <div className="sectorum-modal-overlay">
          <SectorumCard className="sectorum-modal" style={{ maxWidth: '420px' }}>
            <h3 className="sectorum-entity-title text-danger">Expel Corporation Member?</h3>
            <p className="sectorum-text-muted" style={{ margin: '1rem 0 2rem' }}>
              Remove {memberToRemove.playerName} from the corporation? They will immediately lose access to corporate assets and territory.
            </p>
            <div className="sectorum-modal-actions">
              <SectorumButton variant="ghost" onClick={() => setMemberToRemove(null)} disabled={removing}>
                CANCEL
              </SectorumButton>
              <SectorumButton variant="danger" onClick={() => void confirmRemove()} disabled={removing}>
                {removing ? 'REMOVING...' : 'CONFIRM KICK'}
              </SectorumButton>
            </div>
          </SectorumCard>
        </div>
      )}
    </div>
  );
};
