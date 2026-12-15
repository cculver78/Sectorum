import React, { useEffect, useState } from 'react';
import type { CorporationDirectoryEntry, Player } from '../../../models';
import { sectorumApi } from '../../../api/client';
import { parseJsonPayload } from '../../../api/protocol';
import { isFailureResponse } from '../../../api/protocolCodes';
import { SectorumButton } from '../../ui/SectorumButton';
import { SectorumCard } from '../../ui/SectorumCard';
import { CommanderPicture } from '../../ui/CommanderPicture';
import { CorporationLogo } from './CorporationLogo';
import { useCommunicationsStore } from '../../../state/useCommunicationsStore';
import { useGalaxyStore, useSessionStore } from '../../../state/stores';

export interface CorporationDirectoryDetailProps {
  corp: CorporationDirectoryEntry;
  onBack: () => void;
}

export const CorporationDirectoryDetail: React.FC<CorporationDirectoryDetailProps> = ({ corp, onBack }) => {
  const { openComposer } = useCommunicationsStore();
  const galaxyId = useGalaxyStore((state) => state.activeGalaxyId) ?? 0;
  const sessionGuid = useSessionStore((state) => state.sessionGuid);
  const [members, setMembers] = useState<Player[]>([]);
  const [loadingMembers, setLoadingMembers] = useState(true);
  const [membersError, setMembersError] = useState<string | null>(null);

  useEffect(() => {
    let isCurrentRequest = true;
    setMembers([]);
    setLoadingMembers(true);
    setMembersError(null);

    const loadMembers = async () => {
      if (!sessionGuid || galaxyId <= 0) {
        setMembersError('Unable to load the corporation roster.');
        setLoadingMembers(false);
        return;
      }

      try {
        const response = await sectorumApi.corporation.getCorporationMembers(
          galaxyId,
          corp.corporationID,
          sessionGuid,
        );
        if (isFailureResponse(response)) {
          throw new Error('Corporation roster request failed.');
        }

        const data = parseJsonPayload<Player[]>(response);
        if (isCurrentRequest) setMembers(Array.isArray(data) ? data : []);
      } catch {
        if (isCurrentRequest) setMembersError('Unable to load the corporation roster.');
      } finally {
        if (isCurrentRequest) setLoadingMembers(false);
      }
    };

    void loadMembers();
    return () => {
      isCurrentRequest = false;
    };
  }, [corp.corporationID, galaxyId, sessionGuid]);

  const sortedMembers = [...members].sort((a, b) => {
    if (a.playerID === corp.ceoPlayerID) return -1;
    if (b.playerID === corp.ceoPlayerID) return 1;
    return a.playerName.localeCompare(b.playerName);
  });

  return (
    <div className="sectorum-corp-detail">
      <div style={{ display: 'flex', alignItems: 'center', gap: '1rem', marginBottom: '2rem' }}>
        <SectorumButton variant="ghost" onClick={onBack} size="sm">
          ← BACK TO DIRECTORY
        </SectorumButton>
      </div>

      <div style={{ display: 'flex', alignItems: 'flex-start', gap: '2rem', flexWrap: 'wrap', marginBottom: '3rem' }}>
        <CorporationLogo
          galaxyId={galaxyId}
          corporationId={corp.corporationID}
          hasCustomLogo={corp.hasCustomLogo}
          customLogoRevision={corp.customLogoRevision}
          size="lg"
        />
        <div style={{ flex: 1, minWidth: '300px' }}>
          <h3 className="sectorum-entity-title" style={{ fontSize: '2rem', margin: '0 0 0.5rem 0' }}>
            {corp.corporationName}
          </h3>
          <div className="sectorum-text-muted font-mono" style={{ display: 'flex', gap: '1.5rem', marginBottom: '1.5rem' }}>
            <span>MEMBERS: <strong className="text-bright">{corp.members.length}</strong></span>
            <span>CEO: <strong className="text-bright">{corp.ceoName}</strong></span>
          </div>

          <SectorumButton
            variant="secondary"
            onClick={() => openComposer({ toPlayerName: corp.ceoName })}
            disabled={!corp.ceoName}
          >
            HAIL CEO
          </SectorumButton>
        </div>
      </div>

      <h4 className="sectorum-eyebrow" style={{ marginBottom: '1rem' }}>ROSTER</h4>
      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(280px, 1fr))', gap: '1rem' }}>
        {loadingMembers ? (
          <p className="sectorum-text-muted">Loading roster...</p>
        ) : membersError ? (
          <p className="sectorum-text-danger">{membersError}</p>
        ) : sortedMembers.length === 0 ? (
          <p className="sectorum-text-muted">No active members found.</p>
        ) : sortedMembers.map((member) => {
          const isCEO = member.playerID === corp.ceoPlayerID;
          const hasCustomPicture = Boolean(member.hasCustomPlayerPicture ?? member.HasCustomPlayerPicture);
          const pictureRevision = member.playerPictureRevision ?? member.PlayerPictureRevision ?? 0;

          return (
            <SectorumCard key={member.playerID} className="sectorum-member-card" style={{ padding: '1rem', display: 'flex', alignItems: 'center', gap: '0.75rem' }}>
              <CommanderPicture
                userId={member.userID}
                hasCustom={hasCustomPicture}
                revision={pictureRevision}
                size={40}
                shape="circle"
                alt={member.playerName}
              />
              <div style={{ minWidth: 0 }}>
                <div style={{ display: 'flex', alignItems: 'center', gap: '0.5rem', flexWrap: 'wrap' }}>
                  <span className="sectorum-entity-title" style={{ fontSize: '1.1rem', margin: 0 }}>
                    {member.playerName}
                  </span>
                  {isCEO && (
                    <span className="sectorum-badge sectorum-badge-warning sectorum-badge-sm">CEO</span>
                  )}
                </div>
                <div className="sectorum-text-muted font-mono" style={{ fontSize: '0.8rem', marginTop: '0.25rem' }}>
                  EXP: {Number(member.experience || 0).toLocaleString()} • LVL: {member.currentLevel || 1}
                </div>
              </div>
            </SectorumCard>
          );
        })}
      </div>
    </div>
  );
};
