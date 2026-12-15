import React from 'react';
import { SectorumBadge } from '../ui/SectorumBadge';
import { SectorumButton } from '../ui/SectorumButton';
import { useTutorialStore } from '../../state/tutorialStore';

export interface GameHeaderProps {
  galaxyName?: string;
  playerName: string;
  currentSectorNumber: number;
  hasShipPassword: boolean;
  onOpenShipSecurity?: () => void;
  onLeaveGalaxy?: () => void;
  onLogout: () => void;
  onOpenFeedback?: () => void;
  onOpenLeaderboard?: () => void;
  loginNewsCount?: number;
  onOpenLoginNews?: () => void;
  onOpenGalaxyPulse?: () => void;
  galaxyPulseCount?: number;
  isDebugUser?: boolean;
  onOpenDebug?: () => void;
  className?: string;
}

export function GameHeader({
  galaxyName = 'GALAXY',
  playerName,
  currentSectorNumber,
  hasShipPassword,
  onOpenShipSecurity,
  onLeaveGalaxy,
  onLogout,
  onOpenFeedback,
  onOpenLeaderboard,
  loginNewsCount = 0,
  onOpenLoginNews,
  onOpenGalaxyPulse,
  galaxyPulseCount,
  isDebugUser = false,
  onOpenDebug,
  className = '',
}: GameHeaderProps) {
  const startTour = useTutorialStore((state) => state.startTour);

  return (
    <header className={`sectorum-game-header ${className}`}>
      <div className="sectorum-game-header-brand">
        <div className="sectorum-game-context-pill">
          <span className="sectorum-context-galaxy">{galaxyName}</span>
          <span className="sectorum-context-divider">/</span>
          <span className="sectorum-context-sector">SECTOR {currentSectorNumber}</span>
        </div>
      </div>

      {!hasShipPassword && (
        <div
          className="sectorum-ship-password-warning"
          role="status"
          title="Open Ship Ops > Security to set a ship password."
        >
          <button
            type="button"
            className="sectorum-ship-password-warning-action"
            aria-label="Open Ship Ops security to set a ship password"
            onClick={onOpenShipSecurity}
          >
            <span aria-hidden="true">⚠</span>
            SHIP PASSWORD NOT SET
          </button>
        </div>
      )}

      <div className="sectorum-game-header-user">
        <div className="sectorum-commander-tag">
          <span className="sectorum-commander-label">COMMANDER</span>
          <strong className="sectorum-commander-name">{playerName}</strong>
        </div>

        <div className="sectorum-game-header-status">
          <SectorumBadge
            variant="success"
            size="sm"
            dot
            title="Confirms this cockpit session is active; it does not track commander presence."
            aria-label="Session active; this does not track commander presence"
          >
            SESSION ACTIVE
          </SectorumBadge>
        </div>

        <div className="sectorum-game-header-actions">
          {isDebugUser && onOpenDebug ? (
            <button
              className="sectorum-debug-header-btn"
              onClick={onOpenDebug}
              title="Admin Debug Menu"
            >
              ⚙ DEBUG
            </button>
          ) : onOpenFeedback ? (
            <SectorumButton variant="secondary" size="sm" onClick={onOpenFeedback} title="Send feedback to Sectorum">
              FEEDBACK
            </SectorumButton>
          ) : null}
          
          <SectorumButton variant="secondary" size="sm" onClick={() => startTour(true)} title="Replay Tutorial">
            ? TOUR
          </SectorumButton>

          {onOpenGalaxyPulse && (
            <SectorumButton
              variant="secondary"
              size="sm"
              onClick={onOpenGalaxyPulse}
              title="Galaxy Pulse Telemetry"
              aria-label={`Open Galaxy Pulse${galaxyPulseCount !== undefined && galaxyPulseCount > 0 ? ` (${galaxyPulseCount} active)` : ''}`}
            >
              <span className="pulse-header-beacon" aria-hidden="true" />
              GALAXY PULSE{galaxyPulseCount !== undefined && galaxyPulseCount > 0 ? ` (${galaxyPulseCount})` : ''}
            </SectorumButton>
          )}

          {onOpenLeaderboard && (
            <SectorumButton variant="secondary" size="sm" onClick={onOpenLeaderboard} title="Leaderboard">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" style={{ marginRight: '0.25rem', verticalAlign: 'text-bottom' }}>
                <line x1="18" y1="20" x2="18" y2="10"></line>
                <line x1="12" y1="20" x2="12" y2="4"></line>
                <line x1="6" y1="20" x2="6" y2="14"></line>
              </svg>
              LEADERBOARD
            </SectorumButton>
          )}
          {onOpenLoginNews && loginNewsCount > 0 && (
            <SectorumButton
              variant="secondary"
              size="sm"
              onClick={onOpenLoginNews}
              title="Reopen News Since Last Login"
              aria-label={`Open News Since Last Login (${loginNewsCount} events)`}
            >
              NEWS SINCE LOGIN ({loginNewsCount})
            </SectorumButton>
          )}
          {onLeaveGalaxy && (
            <SectorumButton variant="secondary" size="sm" onClick={onLeaveGalaxy}>
              GALAXY SELECT
            </SectorumButton>
          )}
          <SectorumButton variant="secondary" size="sm" onClick={onLogout}>
            LOG OUT
          </SectorumButton>
        </div>
      </div>
    </header>
  );
}
