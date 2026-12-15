import React from 'react';
import type { SectorEntryPrompt } from '../../state/movementStore';
import { SectorEntryStatus } from '../../api/protocolCodes';
import { SectorumPanel } from '../ui/SectorumPanel';
import { SectorumButton } from '../ui/SectorumButton';
import { SectorumBadge } from '../ui/SectorumBadge';
import { SectorumSectionHeader } from '../ui/SectorumSectionHeader';

export interface SectorEntryModalProps {
  prompt: SectorEntryPrompt;
  playerCredits: number;
  playerTurns: number;
  moving: boolean;
  onAction: (stepAction: string) => Promise<boolean>;
  onClose: () => void;
}

export function SectorEntryModal({
  prompt,
  playerCredits,
  playerTurns,
  moving,
  onAction,
  onClose,
}: SectorEntryModalProps) {
  const { status, reportText, sar, fromSector, toSector } = prompt;

  const isToll = status === SectorEntryStatus.TOLL_FIGHTERS_CHALLENGE;
  const isDefensive = status === SectorEntryStatus.DEFENSIVE_FIGHTERS_CHALLENGE;
  const isStayOrGo = status === SectorEntryStatus.STAY_OR_GO_FINAL;

  const tollDemanded = sar.tollDemanded > 0 ? sar.tollDemanded : 0;
  const canAffordToll = playerCredits >= tollDemanded;
  const canRetreat = playerTurns >= 1;

  const title = isToll
    ? 'TOLL FIGHTER INTERCEPTION'
    : isDefensive
    ? 'DEFENSIVE FIGHTER SQUADRON DETECTED'
    : isStayOrGo
    ? 'HAZARD WARNING // STAY OR RETREAT'
    : 'SECTOR ENTRY ALERT';

  return (
    <div className="sectorum-modal-backdrop" role="dialog" aria-modal="true">
      <SectorumPanel className="sectorum-modal-panel sectorum-entry-modal" corners>
        <SectorumSectionHeader
          eyebrow={`TACTICAL INTERCEPTION // SECTOR #${toSector}`}
          title={title}
          dot
          dotColor={isDefensive || isToll ? 'danger' : 'amber'}
        />

        <div className="sectorum-modal-body">
          {isToll && (
            <div className="sectorum-entry-decision-card sectorum-challenge-summary">
              <SectorumBadge variant="danger" size="sm">ACTION REQUIRED</SectorumBadge>
              <h3>Pay, fight, or retreat</h3>
              <p>
                Sector defense fighters have locked weapons on your vessel and demanded a toll payment of{' '}
                <strong className="text-amber">${tollDemanded.toLocaleString()} credits</strong>.
              </p>
              <div className="sectorum-challenge-stats">
                <SectorumBadge variant={canAffordToll ? 'success' : 'danger'} size="md">
                  SHIP CREDITS: ${playerCredits.toLocaleString()}
                </SectorumBadge>
                <SectorumBadge variant="muted" size="md">
                  TOLL REQUIRED: ${tollDemanded.toLocaleString()}
                </SectorumBadge>
              </div>
            </div>
          )}

          {isDefensive && (
            <div className="sectorum-entry-decision-card sectorum-challenge-summary">
              <SectorumBadge variant="danger" size="sm">ACTION REQUIRED</SectorumBadge>
              <h3>Fight or retreat</h3>
              <p>
                Defensive fighters block entry to Sector #{toSector}. Attack them or return to Sector #{fromSector}.
              </p>
            </div>
          )}

          {isStayOrGo && (
            <div className="sectorum-entry-decision-card sectorum-challenge-summary">
              <SectorumBadge variant="warning" size="sm">ACTION REQUIRED</SectorumBadge>
              <h3>Stay or retreat</h3>
              <p>
                Hazards block automatic entry resolution. Stay in Sector #{toSector} or return to Sector #{fromSector}.
              </p>
            </div>
          )}

          {reportText && (
            <details className="sectorum-entry-report-details">
              <summary>View full entry report</summary>
              <div className="sectorum-entry-report-box font-mono">
                {reportText}
              </div>
            </details>
          )}
        </div>

        <div className="sectorum-modal-actions">
          {isToll && (
            <SectorumButton
              variant="primary"
              disabled={!canAffordToll || moving}
              loading={moving}
              onClick={() => void onAction('PAY TOLL')}
            >
              Pay Toll (${tollDemanded.toLocaleString()})
            </SectorumButton>
          )}

          {(isToll || isDefensive) && (
            <SectorumButton
              variant="danger"
              disabled={moving}
              loading={moving}
              onClick={() => void onAction('ATTACK')}
            >
              Attack Fighters
            </SectorumButton>
          )}

          {isStayOrGo && (
            <SectorumButton
              variant="primary"
              disabled={moving}
              loading={moving}
              onClick={() => void onAction('STAY IN SECTOR')}
            >
              Stay in Sector
            </SectorumButton>
          )}

          <SectorumButton
            variant="quiet"
            disabled={!canRetreat || moving}
            loading={moving}
            onClick={() => void onAction(`RETURN TO SECTOR #${fromSector}`)}
          >
            Retreat to Sector #{fromSector}
          </SectorumButton>

          {!isToll && !isDefensive && !isStayOrGo && (
            <SectorumButton variant="quiet" onClick={onClose}>
              Dismiss
            </SectorumButton>
          )}
        </div>
      </SectorumPanel>
    </div>
  );
}
