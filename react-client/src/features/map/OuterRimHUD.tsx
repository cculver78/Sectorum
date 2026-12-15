import React, { useEffect, useState } from 'react';
import { sectorumApi } from '../../api/client';
import { useMapStore } from '../../state/mapStore';
import { usePlayerStore, useSessionStore } from '../../state/stores';
import { SectorumBadge } from '../../components/ui/SectorumBadge';
import { SectorumStat } from '../../components/ui/SectorumStat';
import { SectorumButton } from '../../components/ui/SectorumButton';
import type { OuterRimRegion } from '../../models';
import './OuterRimHUD.css';

function parseUtc(value: string): number {
  const normalized = /(?:Z|[+-]\d{2}:?\d{2})$/i.test(value) ? value : `${value}Z`;
  return Date.parse(normalized);
}

function formatTimeRemaining(milliseconds: number): string {
  const totalMinutes = Math.max(0, Math.ceil(milliseconds / 60000));
  const days = Math.floor(totalMinutes / 1440);
  const hours = Math.floor((totalMinutes % 1440) / 60);
  const minutes = totalMinutes % 60;
  if (days > 0) return `${days}d ${hours}h`;
  if (hours > 0) return `${hours}h ${minutes}m`;
  return `${minutes}m`;
}

export const OuterRimHUD: React.FC = () => {
  const mapMode = useMapStore((state) => state.mapMode);
  const setMapMode = useMapStore((state) => state.setMapMode);
  const outerRimMap = useMapStore((state) => state.outerRimMap);
  const outerRimMapRegionId = useMapStore((state) => state.outerRimMapRegionId);
  const loadOuterRimMap = useMapStore((state) => state.loadOuterRimMap);
  const player = usePlayerStore((state) => state.player);
  const gateways = useMapStore((state) => state.gateways);
  const [isTraversing, setIsTraversing] = useState(false);
  const [isSurveying, setIsSurveying] = useState(false);
  const [error, setError] = useState('');
  const [region, setRegion] = useState<OuterRimRegion | null>(null);
  const [clockNow, setClockNow] = useState(Date.now());
  const galaxyId = player?.galaxyID;
  const regionId = player?.currentOuterRimRegionID;

  useEffect(() => {
    if (!galaxyId || !regionId) {
      setRegion(null);
      return;
    }

    let isCurrent = true;
    setRegion(null);
    void sectorumApi.outerRim.getRegion(galaxyId, regionId, useSessionStore.getState().sessionGuid)
      .then((activeRegion) => {
        if (isCurrent) setRegion(activeRegion);
      })
      .catch(() => {
        if (isCurrent) setRegion(null);
      });
    return () => { isCurrent = false; };
  }, [galaxyId, regionId]);

  useEffect(() => {
    const timer = window.setInterval(() => setClockNow(Date.now()), 30000);
    return () => window.clearInterval(timer);
  }, []);
  
  // Find the active gateway for the current region, if any
  const currentGateway = gateways.find(
    g => g.RegionID === player?.currentOuterRimRegionID && g.IsActive
  );
  const currentSector = outerRimMapRegionId === player?.currentOuterRimRegionID
    ? outerRimMap?.sectors.find(sector => sector.LocalSectorNumber === player?.currentOuterRimSectorNumber)
    : undefined;
  const expiresAt = region ? parseUtc(region.ExpiresAtUtc) : NaN;
  const remainingMs = Number.isFinite(expiresAt) ? expiresAt - clockNow : null;
  const closesSoon = remainingMs !== null && remainingMs <= 24 * 60 * 60 * 1000;

  const handleExit = async () => {
    if (!player?.galaxyID || !currentGateway) return;
    setIsTraversing(true);
    setError('');
    try {
      const sessionGuid = useSessionStore.getState().sessionGuid;
      await sectorumApi.outerRim.traverseGateway(player.galaxyID, currentGateway.GatewayID, 'Exit', sessionGuid);
      await usePlayerStore.getState().load(player.galaxyID);
      setMapMode('Core');
    } catch (exitError) {
      setError(exitError instanceof Error ? exitError.message : 'Gateway exit failed.');
    } finally {
      setIsTraversing(false);
    }
  };

  const handleSurvey = async () => {
    if (!player?.galaxyID || !player.currentOuterRimSectorNumber || !player.currentOuterRimRegionID) return;
    setIsSurveying(true);
    setError('');
    try {
      const sessionGuid = useSessionStore.getState().sessionGuid;
      await sectorumApi.outerRim.surveyCurrentSector(player.galaxyID, player.currentOuterRimSectorNumber, sessionGuid);
      await loadOuterRimMap(player.galaxyID, player.currentOuterRimRegionID);
    } catch (surveyError) {
      setError(surveyError instanceof Error ? surveyError.message : 'Sector survey failed.');
    } finally {
      setIsSurveying(false);
    }
  };

  if (mapMode !== 'OuterRim' || !player) return null;

  return (
    <div className="outer-rim-hud">
      <div className="outer-rim-hud-panel">
        <div className="outer-rim-hud-header">
          <div>
            <h2 className="outer-rim-hud-title">{region?.RegionName || `OUTER RIM REGION #${player.currentOuterRimRegionID}`}</h2>
            {region?.Theme && <div className="outer-rim-hud-theme">{region.Theme.toUpperCase()}</div>}
          </div>
          <SectorumBadge variant="warning" size="sm" dot>
            UNSTABLE ZONE
          </SectorumBadge>
        </div>

        {remainingMs !== null && (
          <div className={`outer-rim-expiry${closesSoon ? ' outer-rim-expiry-warning' : ''}`} role="status">
            <strong>{closesSoon ? 'COLLAPSE IMMINENT' : 'REGION COLLAPSE IN'}</strong>
            <span>{formatTimeRemaining(remainingMs)}</span>
            {closesSoon && <small>Return through the gateway before the next Exturn.</small>}
          </div>
        )}
        
        <div className="outer-rim-hud-stats">
          <div style={{ color: 'var(--sectorum-text-bright)' }}>
            <SectorumStat 
              label="LOCAL SECTOR" 
              value={String(player.currentOuterRimSectorNumber)} 
            />
          </div>
          <div style={{ color: 'var(--sectorum-primary)' }}>
            <SectorumStat 
              label="SURVEY LEVEL" 
              value={['UNKNOWN', 'DETECTED', 'SURVEYED', 'MAPPED', 'ANALYZED'][currentSector?.SurveyTier ?? 0] ?? 'UNKNOWN'}
            />
          </div>
        </div>

        {currentGateway && (
          <div className="outer-rim-stability">
            <div className="outer-rim-stability-label">
              <span>GATEWAY STABILITY</span>
              <span style={{ color: currentGateway.StabilityPct < 30 ? 'var(--sectorum-danger)' : 'var(--sectorum-warning)' }}>
                {currentGateway.StabilityPct}%
              </span>
            </div>
            <div className="outer-rim-stability-bar-bg">
              <div 
                className="outer-rim-stability-bar-fill" 
                style={{ 
                  width: `${currentGateway.StabilityPct}%`,
                  background: currentGateway.StabilityPct < 30 ? 'var(--sectorum-danger)' : 'var(--sectorum-warning)',
                  boxShadow: currentGateway.StabilityPct < 30 ? '0 0 12px var(--sectorum-danger)' : 'var(--sectorum-glow-amber)'
                }}
              />
            </div>
          </div>
        )}

        <div className="outer-rim-hud-actions">
          <SectorumButton variant="secondary" size="sm" loading={isSurveying} onClick={() => void handleSurvey()}>
            SURVEY CURRENT SECTOR
          </SectorumButton>
          {currentGateway && player.currentOuterRimSectorNumber === currentGateway.EntryLocalSectorNumber && (
            <SectorumButton variant="primary" size="sm" loading={isTraversing} onClick={() => void handleExit()}>
              EXIT THROUGH GATEWAY
            </SectorumButton>
          )}
        </div>
        {error && <p role="alert" className="outer-rim-hud-error">{error}</p>}
      </div>
    </div>
  );
};
