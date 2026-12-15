import React from 'react';
import type { GalaxyActivity } from '../../models';
import type { SinceYouWereAwaySummaryDto } from '../../api/client';
import { SectorumBadge } from '../ui/SectorumBadge';
import { SectorumButton } from '../ui/SectorumButton';
import { SectorumModal } from '../ui/SectorumModal';

interface LoginEventsModalProps {
  events: GalaxyActivity[];
  awaySummary?: SinceYouWereAwaySummaryDto | null;
  onClose: () => void;
  isOpen?: boolean;
  onOpenGalaxyPulse?: () => void;
}

function formatEventDate(dateValue: string): string {
  const date = new Date(dateValue);
  if (Number.isNaN(date.getTime())) return dateValue;
  return date.toLocaleString();
}

function formatConnectionDate(dateValue?: string): string {
  if (!dateValue) return 'your previous session';
  const date = new Date(dateValue);
  if (Number.isNaN(date.getTime())) return dateValue;
  return date.toLocaleString(undefined, {
    month: 'short',
    day: 'numeric',
    hour: 'numeric',
    minute: '2-digit',
  });
}

export function LoginEventsModal({
  events,
  awaySummary,
  onClose,
  isOpen = true,
  onOpenGalaxyPulse,
}: LoginEventsModalProps) {
  const awayItems = awaySummary?.items ?? [];
  const hasContent = events.length > 0 || awayItems.length > 0;

  return (
    <SectorumModal
      isOpen={isOpen && hasContent}
      onClose={onClose}
      title="GALACTIC DISPATCH & STATUS"
      eyebrow="INTELLIGENCE REPORT // RETURNING COMMANDER"
      maxWidth="900px"
      disableBackdropClose
    >
      <div className="sectorum-login-events-list">
        {/* Away Activity Section */}
        {awayItems.length > 0 && (
          <section className="sectorum-away-summary-section" aria-labelledby="away-summary-heading">
            <div className="sectorum-away-summary-header">
              <div>
                <h4 id="away-summary-heading" className="sectorum-away-summary-title font-display">
                  WHILE YOU WERE AWAY
                </h4>
                <p className="sectorum-away-summary-subtitle text-muted">
                  Galactic developments recorded since your connection on{' '}
                  <span className="font-mono text-cyan">
                    {formatConnectionDate(awaySummary?.previousConnectionUtc)}
                  </span>
                  .
                </p>
              </div>

              {onOpenGalaxyPulse && (
                <SectorumButton
                  variant="secondary"
                  size="sm"
                  onClick={onOpenGalaxyPulse}
                  title="View full Galaxy Pulse telemetry"
                >
                  <span className="pulse-beacon-indicator" aria-hidden="true" />
                  VIEW GALAXY PULSE
                </SectorumButton>
              )}
            </div>

            <div className="sectorum-away-items-grid">
              {awayItems.map((item) => (
                <div
                  key={item.eventId}
                  className={`sectorum-away-item-card ${
                    item.significance === 'Major' ? 'major-highlight' : ''
                  }`}
                >
                  <div className="away-item-header">
                    <div className="away-item-badges">
                      {item.significance === 'Major' && (
                        <SectorumBadge variant="warning" size="sm" dot>
                          MAJOR CRISIS
                        </SectorumBadge>
                      )}
                      <SectorumBadge variant="default" size="sm">
                        {item.category.toUpperCase()}
                      </SectorumBadge>
                      {item.isRelevantToPlayer && (
                        <SectorumBadge variant="success" size="sm">
                          {item.relevanceBadge ? item.relevanceBadge.toUpperCase() : 'NEAR ASSETS'}
                        </SectorumBadge>
                      )}
                    </div>
                  </div>
                  <p className="away-item-headline">{item.headline}</p>
                </div>
              ))}
            </div>
          </section>
        )}

        {/* Commander Activity Log Section */}
        {events.length > 0 && (
          <section className="sectorum-commander-news-section" aria-labelledby="personal-log-heading">
            <h4 id="personal-log-heading" className="sectorum-personal-log-title font-display">
              COMMANDER EVENT LOG
            </h4>
            <div className="sectorum-commander-events-list">
              {events.map((event) => (
                <div className="sectorum-login-event" key={event.galaxyLogID}>
                  <time className="sectorum-login-event-date font-mono" dateTime={event.logDate}>
                    {formatEventDate(event.logDate)}
                  </time>
                  <p>{event.message}</p>
                </div>
              ))}
            </div>
          </section>
        )}

        <div className="sectorum-modal-actions" style={{ justifyContent: 'space-between' }}>
          {onOpenGalaxyPulse && (
            <SectorumButton variant="secondary" onClick={onOpenGalaxyPulse}>
              OPEN GALAXY PULSE
            </SectorumButton>
          )}
          <SectorumButton variant="primary" onClick={onClose}>
            CLOSE
          </SectorumButton>
        </div>
      </div>
    </SectorumModal>
  );
}
