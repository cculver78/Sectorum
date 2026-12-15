import React, { useEffect } from 'react';
import { useContractStore } from '../../stores/useContractStore';
import { SectorumPanel } from '../../components/ui/SectorumPanel';
import { SectorumSectionHeader } from '../../components/ui/SectorumSectionHeader';
import { SectorumButton } from '../../components/ui/SectorumButton';
import { SectorumBadge } from '../../components/ui/SectorumBadge';
import { SectorumLoadingState } from '../../components/ui/SectorumLoadingState';
import type { PveContract, PveContractObjective } from '../../models/pveContract';

interface PveContractBoardViewProps {
  onClose: () => void;
}

function objectiveTypeLabel(type: string): string {
  switch (type) {
    case 'PirateKill': return 'ELIMINATE PIRATES';
    case 'AlienKill': return 'ELIMINATE ALIENS';
    case 'ObjectiveCleared': return 'CLEAR OBJECTIVE';
    default: return type.toUpperCase();
  }
}

function contractStateBadge(state: string) {
  switch (state) {
    case 'Offered': return <SectorumBadge variant="info" size="sm">AVAILABLE</SectorumBadge>;
    case 'Accepted': return <SectorumBadge variant="warning" size="sm" dot>IN PROGRESS</SectorumBadge>;
    case 'Completed': return <SectorumBadge variant="success" size="sm" dot>COMPLETED</SectorumBadge>;
    case 'Claimed': return <SectorumBadge variant="muted" size="sm">CLAIMED</SectorumBadge>;
    case 'Cancelled': return <SectorumBadge variant="muted" size="sm">CANCELLED</SectorumBadge>;
    default: return <SectorumBadge size="sm">{state.toUpperCase()}</SectorumBadge>;
  }
}

function ObjectiveRow({ objective }: { objective: PveContractObjective }) {
  const isComplete = objective.currentAmount >= objective.requiredAmount;
  const progressPct = objective.requiredAmount > 0
    ? Math.min(100, Math.round((objective.currentAmount / objective.requiredAmount) * 100))
    : 0;

  return (
    <div className="sectorum-contract-objective">
      <div className="sectorum-contract-objective-header">
        <span className="font-mono text-xs text-muted">{objectiveTypeLabel(objective.objectiveType)}</span>
        {isComplete && <SectorumBadge variant="success" size="sm">✓</SectorumBadge>}
      </div>
      {objective.targetName && (
        <div className="font-mono text-sm text-bright">
          Target: {objective.targetName}
          {objective.targetSectorNumber > 0 && (
            <span className="text-muted"> (Last seen: Sector #{objective.targetSectorNumber})</span>
          )}
        </div>
      )}
      <div className="sectorum-contract-progress">
        <div className="sectorum-contract-progress-bar">
          <div
            className={`sectorum-contract-progress-fill ${isComplete ? 'complete' : ''}`}
            style={{ width: `${progressPct}%` }}
          />
        </div>
        <span className="font-mono text-xs text-bright">
          {objective.currentAmount} / {objective.requiredAmount}
        </span>
      </div>
    </div>
  );
}

function ContractCard({
  contract,
  onAccept,
  onClaim,
  onCancel,
  mutating,
}: {
  contract: PveContract;
  onAccept?: (id: number) => void;
  onClaim?: (id: number) => void;
  onCancel?: (id: number) => void;
  mutating: boolean;
}) {
  const isOffered = contract.state === 'Offered';
  const isAccepted = contract.state === 'Accepted';
  const isCompleted = contract.state === 'Completed';

  return (
    <div className="sectorum-contract-card">
      <div className="sectorum-contract-card-header">
        <div style={{ flex: 1 }}>
          <div className="font-mono text-bright text-sm" style={{ marginBottom: '0.25rem' }}>
            {contract.contractTitle}
          </div>
          {contractStateBadge(contract.state)}
        </div>
      </div>

      <div className="font-mono text-muted text-xs" style={{ marginBottom: '0.75rem' }}>
        {contract.contractDescription}
      </div>

      <div className="sectorum-contract-meta">
        <div>
          <span className="text-muted">Issuing Port: </span>
          <span className="text-bright">
            {contract.issuingPortName || `Port #${contract.portID}`}
            {contract.issuingSectorNumber > 0 && ` (Sector #${contract.issuingSectorNumber})`}
          </span>
        </div>
        <div className="sectorum-contract-rewards">
          <span className="text-amber font-mono">
            ${contract.rewardCredits.toLocaleString()}
          </span>
          <span className="text-info font-mono" style={{ marginLeft: '1rem' }}>
            {contract.rewardXP.toLocaleString()} XP
          </span>
        </div>
      </div>

      {contract.objectives.map((obj) => (
        <ObjectiveRow key={obj.objectiveID} objective={obj} />
      ))}

      <div className="sectorum-contract-actions">
        {isOffered && onAccept && (
          <SectorumButton
            variant="primary"
            size="sm"
            loading={mutating}
            onClick={() => onAccept(contract.contractID)}
          >
            ACCEPT
          </SectorumButton>
        )}
        {isCompleted && onClaim && (
          <SectorumButton
            variant="primary"
            size="sm"
            loading={mutating}
            onClick={() => onClaim(contract.contractID)}
          >
            CLAIM REWARD
          </SectorumButton>
        )}
        {isAccepted && onCancel && (
          <SectorumButton
            variant="danger"
            size="sm"
            loading={mutating}
            onClick={() => onCancel(contract.contractID)}
          >
            CANCEL
          </SectorumButton>
        )}
      </div>
    </div>
  );
}

export function PveContractBoardView({ onClose }: PveContractBoardViewProps) {
  const {
    available,
    active,
    loading,
    mutating,
    error,
    loadContracts,
    acceptContract,
    claimContract,
    cancelContract,
  } = useContractStore();

  useEffect(() => {
    loadContracts();
  }, [loadContracts]);

  if (loading && available.length === 0 && active.length === 0) {
    return (
      <SectorumPanel className="sectorum-entity-section-panel" corners>
        <SectorumSectionHeader
          eyebrow="DOCKSIDE FACILITY"
          title="PvE Contract Board"
          dot
          dotColor="info"
        />
        <SectorumLoadingState message="LOADING CONTRACT BOARD…" size="md" />
      </SectorumPanel>
    );
  }

  if (error && available.length === 0 && active.length === 0) {
    return (
      <SectorumPanel className="sectorum-entity-section-panel" corners>
        <SectorumSectionHeader
          eyebrow="DOCKSIDE FACILITY"
          title="PvE Contract Board"
          dot
          dotColor="danger"
        />
        <div style={{ padding: '1.5rem', textAlign: 'center' }}>
          <div className="text-muted font-mono text-sm" style={{ marginBottom: '1rem' }}>
            {error}
          </div>
          <SectorumButton variant="secondary" onClick={onClose}>
            CLOSE
          </SectorumButton>
        </div>
      </SectorumPanel>
    );
  }

  return (
    <div className="sectorum-contract-board">
      <SectorumPanel className="sectorum-entity-section-panel" corners style={{ marginBottom: '1rem' }}>
        <SectorumSectionHeader
          eyebrow="DOCKSIDE FACILITY"
          title="PvE Contract Board"
          dot
          dotColor="info"
        />
        <div style={{ padding: '0.5rem 1rem 1rem' }}>
          <div className="font-mono text-muted text-xs" style={{ marginBottom: '1rem' }}>
            Accept contracts from port authorities to earn credits and experience.
            Maximum 5 active contracts. Return to the issuing port to claim rewards.
          </div>

          {/* Available Contracts */}
          {available.length > 0 && (
            <div style={{ marginBottom: '1.5rem' }}>
              <div className="font-mono text-bright text-sm" style={{ marginBottom: '0.5rem', borderBottom: '1px solid rgba(0, 255, 255, 0.15)', paddingBottom: '0.25rem' }}>
                AVAILABLE CONTRACTS ({available.length})
              </div>
              {available.map((c) => (
                <ContractCard
                  key={c.contractID}
                  contract={c}
                  onAccept={acceptContract}
                  mutating={mutating}
                />
              ))}
            </div>
          )}

          {available.length === 0 && (
            <div className="font-mono text-muted text-xs" style={{ textAlign: 'center', padding: '1rem', marginBottom: '1rem' }}>
              No contracts are currently available at this port.
            </div>
          )}

          {/* Active & Completed Contracts */}
          {active.length > 0 && (
            <div style={{ marginBottom: '1rem' }}>
              <div className="font-mono text-bright text-sm" style={{ marginBottom: '0.5rem', borderBottom: '1px solid rgba(0, 255, 255, 0.15)', paddingBottom: '0.25rem' }}>
                YOUR CONTRACTS ({active.length})
              </div>
              {active.map((c) => (
                <ContractCard
                  key={c.contractID}
                  contract={c}
                  onClaim={claimContract}
                  onCancel={cancelContract}
                  mutating={mutating}
                />
              ))}
            </div>
          )}

          <div style={{ display: 'flex', justifyContent: 'flex-end', marginTop: '0.5rem' }}>
            <SectorumButton variant="secondary" onClick={onClose}>
              CLOSE
            </SectorumButton>
          </div>
        </div>
      </SectorumPanel>
    </div>
  );
}
