import React, { useEffect, useState, useMemo } from 'react';
import { sectorumApi, SectorumApiError, type GalaxyPulseItemDto } from '../../api/client';
import { ProtocolCodes } from '../../api/protocolCodes';
import { useSessionStore, usePlayerStore } from '../../state/stores';
import { SectorumBadge } from '../../components/ui/SectorumBadge';
import { SectorumButton } from '../../components/ui/SectorumButton';
import { SectorumLoadingState } from '../../components/ui/SectorumLoadingState';
import { SectorumEmptyState } from '../../components/ui/SectorumEmptyState';

export interface GalaxyPulsePanelProps {
  onClose?: () => void;
  isModalView?: boolean;
}

export function GalaxyPulsePanel({ onClose, isModalView = false }: GalaxyPulsePanelProps) {
  const galaxyId = usePlayerStore((s) => s.player?.galaxyID);
  const sessionGuid = useSessionStore((s) => s.sessionGuid);

  const [items, setItems] = useState<GalaxyPulseItemDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [filter, setFilter] = useState<'all' | 'major' | 'coop' | 'relevant' | 'rumors' | 'outerrim' | 'research' | 'expedition'>('all');

  const loadPulse = async () => {
    if (!galaxyId || !sessionGuid) return;
    setLoading(true);
    setError(null);
    try {
      const data = await sectorumApi.getGalaxyPulse(galaxyId, sessionGuid);
      setItems(data);
    } catch (err: any) {
      if (err instanceof SectorumApiError && err.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      setError(err?.message || 'Failed to establish sensor telemetry with galactic pulse network.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    loadPulse();
  }, [galaxyId, sessionGuid]);

  const filteredItems = useMemo(() => {
    return items.filter((item) => {
      if (filter === 'major') return item.isMajorEvent;
      if (filter === 'coop') return Boolean(item.cooperativeProgress);
      if (filter === 'relevant') return item.isRelevantToPlayer;
      if (filter === 'rumors') return item.phase === 'Rumor' || item.category === 'Rumor' || item.category === 'Mystery';
      if (filter === 'outerrim') return item.category === 'OuterRim' || item.category === 'Survey';
      if (filter === 'research') return item.category === 'Research';
      if (filter === 'expedition') return item.category === 'Expedition';
      return true;
    });
  }, [items, filter]);

  const majorCount = useMemo(() => items.filter((i) => i.isMajorEvent).length, [items]);
  const coopCount = useMemo(() => items.filter((i) => i.cooperativeProgress).length, [items]);
  const relevantCount = useMemo(() => items.filter((i) => i.isRelevantToPlayer).length, [items]);
  const outerrimCount = useMemo(() => items.filter((i) => i.category === 'OuterRim' || i.category === 'Survey').length, [items]);
  const researchCount = useMemo(() => items.filter((i) => i.category === 'Research').length, [items]);
  const expeditionCount = useMemo(() => items.filter((i) => i.category === 'Expedition').length, [items]);

  return (
    <div className={`galaxy-pulse-container ${isModalView ? 'modal-mode' : 'console-mode'}`}>
      {/* Header bar / Status summary */}
      <div className="galaxy-pulse-header">
        <div className="galaxy-pulse-title-area">
          <div className="pulse-beacon" aria-hidden="true">
            <span className="beacon-ring" />
            <span className="beacon-core" />
          </div>
          <div>
            <h3 className="galaxy-pulse-title font-display">GALAXY PULSE TELEMETRY</h3>
            <p className="galaxy-pulse-subtitle text-muted">
              Live galactic developments, emergent crises, and collaborative directives across the sector network.
            </p>
          </div>
        </div>

        <div className="galaxy-pulse-header-actions">
          <SectorumButton
            variant="secondary"
            size="sm"
            onClick={loadPulse}
            disabled={loading}
            title="Refresh sensor data"
          >
            {loading ? 'SCANNING...' : 'REFRESH'}
          </SectorumButton>
          {onClose && (
            <SectorumButton variant="ghost" size="sm" onClick={onClose}>
              CLOSE
            </SectorumButton>
          )}
        </div>
      </div>

      {/* Overview Stat Badges */}
      <div className="galaxy-pulse-stats-strip">
        <div className="pulse-stat-chip">
          <span className="chip-label">ACTIVE SIGNALS</span>
          <span className="chip-value">{items.length}</span>
        </div>
        <div className={`pulse-stat-chip ${majorCount > 0 ? 'highlight-major' : ''}`}>
          <span className="chip-label">MAJOR CRISES</span>
          <span className="chip-value">{majorCount}</span>
        </div>
        <div className={`pulse-stat-chip ${coopCount > 0 ? 'highlight-coop' : ''}`}>
          <span className="chip-label">COOPERATIVE EFFORTS</span>
          <span className="chip-value">{coopCount}</span>
        </div>
        <div className={`pulse-stat-chip ${relevantCount > 0 ? 'highlight-relevant' : ''}`}>
          <span className="chip-label">LOCAL TO YOU</span>
          <span className="chip-value">{relevantCount}</span>
        </div>
      </div>

      {/* Filter Tabs */}
      <div className="galaxy-pulse-filters">
        <button
          type="button"
          className={`pulse-filter-btn ${filter === 'all' ? 'active' : ''}`}
          onClick={() => setFilter('all')}
        >
          All Signals ({items.length})
        </button>
        <button
          type="button"
          className={`pulse-filter-btn ${filter === 'major' ? 'active' : ''}`}
          onClick={() => setFilter('major')}
        >
          Major Crises ({majorCount})
        </button>
        <button
          type="button"
          className={`pulse-filter-btn ${filter === 'coop' ? 'active' : ''}`}
          onClick={() => setFilter('coop')}
        >
          Cooperative Directives ({coopCount})
        </button>
        <button
          type="button"
          className={`pulse-filter-btn ${filter === 'relevant' ? 'active' : ''}`}
          onClick={() => setFilter('relevant')}
        >
          Local Operations ({relevantCount})
        </button>
        <button
          type="button"
          className={`pulse-filter-btn ${filter === 'rumors' ? 'active' : ''}`}
          onClick={() => setFilter('rumors')}
        >
          Rumors & Signals
        </button>
        <button
          type="button"
          className={`pulse-filter-btn ${filter === 'outerrim' ? 'active' : ''}`}
          onClick={() => setFilter('outerrim')}
        >
          Outer Rim ({outerrimCount})
        </button>
        <button
          type="button"
          className={`pulse-filter-btn ${filter === 'research' ? 'active' : ''}`}
          onClick={() => setFilter('research')}
        >
          Research ({researchCount})
        </button>
        <button
          type="button"
          className={`pulse-filter-btn ${filter === 'expedition' ? 'active' : ''}`}
          onClick={() => setFilter('expedition')}
        >
          Expeditions ({expeditionCount})
        </button>
      </div>

      {/* Content Feed */}
      <div className="galaxy-pulse-feed">
        {loading && items.length === 0 ? (
          <SectorumLoadingState message="Tuning long-range subspace sensor arrays..." />
        ) : error ? (
          <div className="galaxy-pulse-error">
            <span className="error-icon" aria-hidden="true">⚠</span>
            <p>{error}</p>
            <SectorumButton variant="primary" size="sm" onClick={loadPulse}>
              RETRY SCAN
            </SectorumButton>
          </div>
        ) : filteredItems.length === 0 ? (
          <SectorumEmptyState
            title="NO SIGNALS DETECTED"
            description={
              filter === 'all'
                ? 'Deep space sensors report tranquil frequencies. The galaxy is currently quiet.'
                : 'No incidents match this sensor filter criteria.'
            }
          />
        ) : (
          filteredItems.map((item) => (
            <div
              key={item.eventId}
              className={`galaxy-pulse-card ${item.isMajorEvent ? 'major-card' : ''} ${
                item.cooperativeProgress ? 'coop-card' : ''
              }`}
            >
              {/* Card Header Strip */}
              <div className="card-header-strip">
                <div className="card-badges">
                  {item.isMajorEvent && (
                    <SectorumBadge variant="warning" size="sm" dot>
                      MAJOR EVENT
                    </SectorumBadge>
                  )}
                  <SectorumBadge variant="default" size="sm">
                    {item.category.toUpperCase()}
                  </SectorumBadge>
                  <SectorumBadge
                    variant={item.phase === 'Resolved' ? 'success' : item.phase === 'Rumor' ? 'muted' : 'info'}
                    size="sm"
                  >
                    {item.phase.toUpperCase()}
                  </SectorumBadge>
                  {item.isRelevantToPlayer && (
                    <SectorumBadge variant="success" size="sm">
                      {item.relevanceReason ? item.relevanceReason.toUpperCase() : 'NEAR ASSETS'}
                    </SectorumBadge>
                  )}
                </div>

                <div className="card-timer">
                  <span className="timer-icon" aria-hidden="true">⏱</span>
                  <span>{item.remainingHours > 0 ? `${item.remainingHours}h remaining` : 'Expiring soon'}</span>
                </div>
              </div>

              {/* Title & Narrative */}
              <h4 className="card-title font-display">{item.title}</h4>
              <p className="card-narrative">{item.narrative}</p>

              {/* Cooperative Objective Progress Block */}
              {item.cooperativeProgress && (
                <div className="coop-progress-block">
                  <div className="coop-header">
                    <span className="coop-label font-mono">
                      DIRECTIVE: {item.cooperativeProgress.objectiveType.replace(/([A-Z])/g, ' $1').trim().toUpperCase()}
                    </span>
                    <span className="coop-numbers font-mono">
                      {item.cooperativeProgress.currentAmount.toLocaleString()} /{' '}
                      {item.cooperativeProgress.targetAmount.toLocaleString()} {item.cooperativeProgress.unit}
                    </span>
                  </div>

                  <div className="coop-progress-track">
                    <div
                      className="coop-progress-fill"
                      style={{ width: `${Math.min(100, item.cooperativeProgress.progressPct)}%` }}
                    />
                  </div>

                  <div className="coop-footer">
                    <span className="coop-pct font-mono">
                      {item.cooperativeProgress.progressPct}% Complete
                    </span>
                    <span className="coop-status text-muted">
                      {item.phase === 'Resolved'
                        ? 'Directive Fulfilled by Community'
                        : 'Open contribution from all captains'}
                    </span>
                  </div>
                </div>
              )}

              {/* Metadata Footer */}
              <div className="card-footer-strip">
                <div className="location-tag">
                  <span className="icon" aria-hidden="true">📍</span>
                  <span className="location-name">{item.locationDisplay}</span>
                </div>

                {item.priceModifierPct !== null && item.priceModifierPct !== undefined && item.commodity && (
                  <div
                    className={`market-impact-tag ${
                      item.priceModifierPct > 0 ? 'surge' : 'slump'
                    }`}
                  >
                    <span className="icon" aria-hidden="true">📈</span>
                    <span>
                      {item.commodity.toUpperCase()} {item.priceModifierPct > 0 ? `+${item.priceModifierPct}%` : `${item.priceModifierPct}%`}
                    </span>
                  </div>
                )}
              </div>
            </div>
          ))
        )}
      </div>
    </div>
  );
}
