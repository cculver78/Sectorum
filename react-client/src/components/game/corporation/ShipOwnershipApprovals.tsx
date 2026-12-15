import React from 'react';
import { usePlayerStore } from '../../../state/stores';
import { useCorporationStore } from '../../../state/useCorporationStore';
import { SectorumBadge } from '../../ui/SectorumBadge';
import { SectorumButton } from '../../ui/SectorumButton';
import { SectorumCard } from '../../ui/SectorumCard';

function formatApprovalDate(value: string): string {
  if (!value) return 'UNKNOWN';
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? value : date.toLocaleString();
}

function statusVariant(status: string): 'success' | 'warning' | 'danger' | 'muted' {
  if (status === 'APPROVED' || status === 'CONSUMED') return 'success';
  if (status === 'PENDING') return 'warning';
  if (status === 'REJECTED') return 'danger';
  return 'muted';
}

export const ShipOwnershipApprovals: React.FC = () => {
  const { player } = usePlayerStore();
  const {
    ownershipApprovals,
    loadingOwnershipApprovals,
    ownershipApprovalsError,
    decidingOwnershipApprovalID,
    decideOwnershipApproval,
    cancelOwnershipApproval,
  } = useCorporationStore();

  return (
    <section aria-labelledby="ship-ownership-approvals-title" style={{ marginTop: '2rem' }}>
      <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: '1rem', flexWrap: 'wrap' }}>
        <div>
          <span className="sectorum-eyebrow">FLEET ADMINISTRATION</span>
          <h4 id="ship-ownership-approvals-title" className="sectorum-entity-title" style={{ margin: '0.25rem 0 0.35rem' }}>
            SHIP OWNERSHIP APPROVALS
          </h4>
          <p className="sectorum-text-muted" style={{ margin: 0 }}>
            Corporate ship ownership changes require the current CEO's approval. Requests expire after 72 hours.
          </p>
        </div>
        <SectorumBadge variant="info" size="sm">CEO REVIEW</SectorumBadge>
      </div>

      {loadingOwnershipApprovals && <p className="sectorum-text-muted" style={{ marginTop: '1rem' }}>Loading approval queue...</p>}
      {ownershipApprovalsError && <p className="text-danger" style={{ marginTop: '1rem' }}>{ownershipApprovalsError}</p>}
      {!loadingOwnershipApprovals && !ownershipApprovalsError && ownershipApprovals.length === 0 && (
        <p className="sectorum-text-muted" style={{ marginTop: '1rem' }}>No recent ship ownership requests.</p>
      )}

      <div style={{ display: 'grid', gap: '0.75rem', marginTop: '1rem' }}>
        {ownershipApprovals.map((approval) => {
          const isPending = approval.status === 'PENDING';
          const isRequester = approval.requestingPlayerID === player?.playerID;
          const busy = decidingOwnershipApprovalID === approval.approvalID;
          const requestedOwnership = approval.requestedClaimAsCorporate ? 'CORPORATE' : 'PERSONAL';

          return (
            <SectorumCard key={approval.approvalID} variant={isPending ? 'active' : 'default'}>
              <div style={{ display: 'flex', alignItems: 'flex-start', justifyContent: 'space-between', gap: '1rem', flexWrap: 'wrap' }}>
                <div>
                  <strong className="text-bright">{approval.shipName || `HULL #${approval.shipID}`}</strong>
                  <div className="sectorum-text-muted" style={{ marginTop: '0.35rem' }}>
                    REQUESTED BY {approval.requestingPlayerName || `PLAYER #${approval.requestingPlayerID}`} · CLAIM AS {requestedOwnership}
                  </div>
                  <div className="sectorum-text-muted" style={{ marginTop: '0.25rem', fontSize: '0.8rem' }}>
                    REQUESTED {formatApprovalDate(approval.requestedAt)} · EXPIRES {formatApprovalDate(approval.expiresAt)}
                  </div>
                  {approval.decidedByPlayerName && approval.status !== 'PENDING' && (
                    <div className="sectorum-text-muted" style={{ marginTop: '0.25rem', fontSize: '0.8rem' }}>
                      {approval.status} BY {approval.decidedByPlayerName}
                    </div>
                  )}
                </div>
                <SectorumBadge variant={statusVariant(approval.status)} size="sm" dot={isPending}>
                  {approval.status}
                </SectorumBadge>
              </div>

              {isPending && approval.canDecide && (
                <div className="sectorum-modal-actions" style={{ justifyContent: 'flex-start', marginTop: '1rem' }}>
                  <SectorumButton size="sm" variant="primary" onClick={() => void decideOwnershipApproval(approval.approvalID, true)} disabled={busy}>
                    {busy ? 'UPDATING...' : 'APPROVE'}
                  </SectorumButton>
                  <SectorumButton size="sm" variant="danger" onClick={() => void decideOwnershipApproval(approval.approvalID, false)} disabled={busy}>
                    REJECT
                  </SectorumButton>
                </div>
              )}
              {isPending && isRequester && !approval.canDecide && (
                <div className="sectorum-modal-actions" style={{ justifyContent: 'flex-start', marginTop: '1rem' }}>
                  <span className="sectorum-text-muted" style={{ alignSelf: 'center' }}>AWAITING CEO DECISION</span>
                  <SectorumButton size="sm" variant="secondary" onClick={() => void cancelOwnershipApproval(approval.approvalID)} disabled={busy}>
                    {busy ? 'CANCELLING...' : 'CANCEL REQUEST'}
                  </SectorumButton>
                </div>
              )}
            </SectorumCard>
          );
        })}
      </div>
    </section>
  );
};
