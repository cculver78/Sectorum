import React, { useState } from 'react';
import { createPortal } from 'react-dom';
import { useSessionStore } from '../../state/stores';
import { BattleReportViewModel, CombatantReport } from './battleReport';

const Icons = {
  X: (props: any) => <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" {...props}><line x1="18" y1="6" x2="6" y2="18" /><line x1="6" y1="6" x2="18" y2="18" /></svg>,
  Swords: (props: any) => <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" {...props}><polyline points="14.5 17.5 3 6 3 3 6 3 17.5 14.5"/><line x1="13" y1="19" x2="19" y2="13"/><line x1="16" y1="16" x2="20" y2="20"/><line x1="19" y1="21" x2="21" y2="19"/><polyline points="14.5 6.5 18 3 21 3 21 6 17.5 9.5"/><line x1="5" y1="14" x2="9" y2="18"/><line x1="7" y1="17" x2="4" y2="20"/><line x1="3" y1="19" x2="5" y2="21"/></svg>,
  ShieldCheck: (props: any) => <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" {...props}><path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z"/><path d="m9 12 2 2 4-4"/></svg>,
  Rocket: (props: any) => <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" {...props}><path d="M4.5 16.5c-1.5 1.26-2 5-2 5s3.74-.5 5-2c.71-.84.7-2.13-.09-2.91a2.18 2.18 0 0 0-2.91-.09z"/><path d="m12 15-3-3a22 22 0 0 1 2-3.95A12.88 12.88 0 0 1 22 2c0 2.72-.78 7.5-6 11a22.35 22.35 0 0 1-4 2z"/><path d="M9 12H4s.55-3.03 2-4c1.62-1.08 5 0 5 0"/><path d="M12 15v5s3.03-.55 4-2c1.08-1.62 0-5 0-5"/></svg>,
  Crosshair: (props: any) => <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" {...props}><circle cx="12" cy="12" r="10"/><line x1="22" y1="12" x2="18" y2="12"/><line x1="6" y1="12" x2="2" y2="12"/><line x1="12" y1="6" x2="12" y2="2"/><line x1="12" y1="22" x2="12" y2="18"/></svg>,
  Trophy: (props: any) => <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" {...props}><path d="M6 9H4.5a2.5 2.5 0 0 1 0-5H6"/><path d="M18 9h1.5a2.5 2.5 0 0 0 0-5H18"/><path d="M4 22h16"/><path d="M10 14.66V17c0 .55-.47.98-.97 1.21C7.85 18.75 7 20.24 7 22"/><path d="M14 14.66V17c0 .55.47.98.97 1.21C16.15 18.75 17 20.24 17 22"/><path d="M18 2H6v7a6 6 0 0 0 12 0V2Z"/></svg>,
  Skull: (props: any) => <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" {...props}><circle cx="9" cy="12" r="1"/><circle cx="15" cy="12" r="1"/><path d="M8 20v2h8v-2"/><path d="m12.5 17-.5-1-.5 1h1z"/><path d="M16 20a2 2 0 0 0 1.56-3.25 8 8 0 1 0-11.12 0A2 2 0 0 0 8 20"/></svg>,
  ChevronRight: (props: any) => <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" {...props}><polyline points="9 18 15 12 9 6"/></svg>,
  Terminal: (props: any) => <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" {...props}><polyline points="4 17 10 11 4 5"/><line x1="12" y1="19" x2="20" y2="19"/></svg>,
  MapPin: (props: any) => <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" {...props}><path d="M21 10c0 7-9 13-9 13s-9-6-9-13a9 9 0 0 1 18 0z"/><circle cx="12" cy="10" r="3"/></svg>,
  Hash: (props: any) => <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" {...props}><line x1="4" y1="9" x2="20" y2="9"/><line x1="4" y1="15" x2="20" y2="15"/><line x1="10" y1="3" x2="8" y2="21"/><line x1="16" y1="3" x2="14" y2="21"/></svg>,
  ShieldOff: (props: any) => <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" {...props}><path d="M19.69 14a6.9 6.9 0 0 0 .31-2V5l-8-3-3.16 1.18"/><path d="M4.73 4.73 4 5v7c0 6 8 10 8 10a20.29 20.29 0 0 0 5.62-4.38"/><line x1="1" y1="1" x2="23" y2="23"/></svg>,
  UserX: (props: any) => <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" {...props}><path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/><line x1="17" y1="8" x2="23" y2="14"/><line x1="23" y1="8" x2="17" y2="14"/></svg>,
};

function formatNum(n: number) {
  return new Intl.NumberFormat().format(n);
}

const RESULT_BADGE: Record<string, { label: string; icon: any; color: string; bg: string }> = {
  SAFE: { label: "OPERATIONAL", icon: Icons.ShieldCheck, color: "var(--sectorum-success)", bg: "rgba(52, 211, 153, 0.15)" },
  KILLED: { label: "DESTROYED", icon: Icons.Skull, color: "var(--sectorum-danger)", bg: "rgba(248, 113, 113, 0.15)" },
  PODDED: { label: "EJECTED · POD", icon: Icons.UserX, color: "var(--sectorum-warning)", bg: "rgba(251, 191, 36, 0.15)" },
  DISABLED: { label: "DISABLED", icon: Icons.ShieldOff, color: "var(--sectorum-warning)", bg: "rgba(251, 191, 36, 0.15)" },
  CAPTURED: { label: "CAPTURED · DISABLED", icon: Icons.ShieldOff, color: "var(--sectorum-warning)", bg: "rgba(251, 191, 36, 0.15)" },
  DESTROYED: { label: "DESTROYED", icon: Icons.Skull, color: "var(--sectorum-danger)", bg: "rgba(248, 113, 113, 0.15)" },
};

function StatLine({
  icon: Icon,
  label,
  before,
  after,
  isDanger,
}: {
  icon: any;
  label: string;
  before: number;
  after: number;
  isDanger: boolean;
}) {
  const lost = before - after;
  const pct = before > 0 ? Math.max(0, Math.round((after / before) * 100)) : 0;
  const color = isDanger ? "var(--sectorum-danger)" : "var(--sectorum-primary)";

  return (
    <div style={{ display: 'flex', flexDirection: 'column' }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'baseline', marginBottom: '4px' }}>
        <span style={{ display: 'flex', alignItems: 'center', gap: '6px', fontFamily: 'var(--sectorum-font-mono)', fontSize: '0.62rem', textTransform: 'uppercase', letterSpacing: '0.16em', color: 'var(--sectorum-text-muted)' }}>
          <Icon style={{ width: '14px', height: '14px', color: 'var(--sectorum-primary)', opacity: 0.7 }} />
          {label}
        </span>
        {lost > 0 ? (
          <span style={{ fontFamily: 'var(--sectorum-font-mono)', fontSize: '0.66rem', fontWeight: 'bold', color: 'var(--sectorum-danger)' }}>
            -{formatNum(lost)}
          </span>
        ) : (
          <span style={{ fontFamily: 'var(--sectorum-font-mono)', fontSize: '0.66rem', fontWeight: 'bold', color: 'var(--sectorum-success)' }}>
            NO LOSS
          </span>
        )}
      </div>

      <div style={{ display: 'flex', alignItems: 'baseline', gap: '8px' }}>
        <span style={{ fontFamily: 'var(--sectorum-font-mono)', fontSize: '1.5rem', fontWeight: 'bold', lineHeight: 1, color: 'var(--sectorum-text-bright)' }}>
          {formatNum(after)}
        </span>
        <span style={{ fontFamily: 'var(--sectorum-font-mono)', fontSize: '0.66rem', color: 'var(--sectorum-text-muted)' }}>
          was {formatNum(before)}
        </span>
      </div>

      <div style={{ marginTop: '8px', height: '6px', width: '100%', borderRadius: '999px', background: 'rgba(0, 0, 0, 0.4)', overflow: 'hidden' }}>
        <div style={{ height: '100%', borderRadius: '999px', transition: 'width 0.7s', background: color, width: `${pct}%` }} />
      </div>
    </div>
  );
}

function CombatantCard({ side, isPlayer, isDefeatedWave, isCaptured }: { side: CombatantReport, isPlayer: boolean, isDefeatedWave: boolean, isCaptured?: boolean }) {
  const roleLabel = isPlayer ? "YOU" : "ENEMY";
  
  let rawStatus: string = side.status;
  if (isCaptured) rawStatus = 'CAPTURED';
  else if (isDefeatedWave) rawStatus = 'DESTROYED';
  const badgeInfo = RESULT_BADGE[rawStatus] || RESULT_BADGE['SAFE'];
  const BadgeIcon = badgeInfo.icon;
  const isDestroyed = rawStatus === 'DESTROYED' || rawStatus === 'KILLED';
  
  const fightersBefore = (side.fighters || 0);
  const fightersAfter = fightersBefore - (side.fightersLost || 0);
  const shieldsBefore = (side.shields || 0);
  const shieldsAfter = shieldsBefore - (side.shieldsLost || 0);

  return (
    <div style={{ 
      position: 'relative', 
      display: 'flex', 
      flexDirection: 'column', 
      gap: '16px', 
      overflow: 'hidden', 
      borderRadius: 'var(--sectorum-radius-md)', 
      border: `1px solid ${isDestroyed ? 'rgba(248,113,113,0.4)' : 'var(--sectorum-border)'}`, 
      background: 'var(--sectorum-surface)', 
      padding: '20px',
      flex: 1
    }}>
      {isDestroyed && (
        <div style={{ position: 'absolute', inset: 0, background: 'rgba(248,113,113,0.05)', pointerEvents: 'none' }} />
      )}

      <div style={{ position: 'relative', display: 'flex', alignItems: 'flex-start', justifyContent: 'space-between', gap: '12px' }}>
        <div>
          <div style={{ display: 'flex', alignItems: 'center', gap: '8px' }}>
            <span style={{ 
              padding: '2px 6px', 
              borderRadius: '4px', 
              fontFamily: 'var(--sectorum-font-mono)', 
              fontSize: '0.58rem', 
              fontWeight: 'bold', 
              textTransform: 'uppercase', 
              letterSpacing: '0.1em', 
              border: `1px solid ${isPlayer ? 'var(--sectorum-primary)' : 'var(--sectorum-border)'}`,
              background: isPlayer ? 'rgba(121, 230, 255, 0.15)' : 'rgba(255, 255, 255, 0.1)',
              color: isPlayer ? 'var(--sectorum-primary)' : 'var(--sectorum-text-muted)'
            }}>
              {roleLabel}
            </span>
          </div>
          <h3 style={{ marginTop: '8px', marginBottom: 0, fontFamily: 'var(--sectorum-font-sans)', fontSize: '1.125rem', fontWeight: 'bold', textTransform: 'uppercase', letterSpacing: '0.05em', color: 'var(--sectorum-text-bright)' }}>
            {side.name}
          </h3>
        </div>

        <span style={{ 
          display: 'flex', 
          alignItems: 'center', 
          gap: '6px', 
          padding: '4px 8px', 
          borderRadius: '4px', 
          fontFamily: 'var(--sectorum-font-mono)', 
          fontSize: '0.6rem', 
          fontWeight: 'bold', 
          textTransform: 'uppercase', 
          letterSpacing: '0.1em', 
          border: `1px solid ${badgeInfo.color}`, 
          background: badgeInfo.bg,
          color: badgeInfo.color,
          flexShrink: 0
        }}>
          <BadgeIcon style={{ width: '14px', height: '14px' }} /> {badgeInfo.label}
        </span>
      </div>

      <div style={{ position: 'relative', display: 'flex', flexDirection: 'column', gap: '16px' }}>
        {side.fighters !== undefined && (
          <StatLine
            icon={Icons.Rocket}
            label="Fighters"
            before={fightersBefore}
            after={fightersAfter}
            isDanger={isDestroyed}
          />
        )}
        {side.shields !== undefined && (
          <StatLine
            icon={Icons.ShieldCheck}
            label="Shields"
            before={shieldsBefore}
            after={shieldsAfter}
            isDanger={isDestroyed}
          />
        )}
      </div>
    </div>
  );
}

function PowerBar({ attacker, defender }: { attacker: CombatantReport; defender: CombatantReport }) {
  if (attacker.attackStrength === undefined || defender.attackStrength === undefined) return null;
  
  const aStr = attacker.attackStrength;
  const dStr = defender.attackStrength;
  const total = aStr + dStr;
  
  // Use a damped percentage so extreme mismatches still show a visible bar slice
  let aPct = 50;
  if (total > 0) {
    const rawPct = (aStr / total) * 100;
    // Clamp between 2% and 98% so the other side is always visible
    aPct = Math.max(2, Math.min(98, rawPct));
  }

  return (
    <div style={{ borderRadius: 'var(--sectorum-radius-md)', border: '1px solid var(--sectorum-border)', background: 'rgba(0,0,0,0.3)', padding: '16px' }}>
      <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', marginBottom: '8px' }}>
        <span style={{ display: 'flex', alignItems: 'center', gap: '6px', fontFamily: 'var(--sectorum-font-mono)', fontSize: '0.62rem', textTransform: 'uppercase', letterSpacing: '0.18em', color: 'var(--sectorum-text-muted)' }}>
          <Icons.Crosshair style={{ width: '14px', height: '14px', color: 'var(--sectorum-primary)', opacity: 0.7 }} />
          Attack Strength
        </span>
        <span style={{ fontFamily: 'var(--sectorum-font-mono)', fontSize: '0.62rem', textTransform: 'uppercase', letterSpacing: '0.14em', color: 'var(--sectorum-text-muted)' }}>
          fighters × multiplier
        </span>
      </div>

      <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', fontFamily: 'var(--sectorum-font-mono)', fontSize: '0.875rem', fontWeight: 'bold' }}>
        <span className="combat-text-glow" style={{ color: 'var(--sectorum-primary)' }}>{formatNum(aStr)}</span>
        <span style={{ color: 'var(--sectorum-text-muted)' }}>{formatNum(dStr)}</span>
      </div>

      <div style={{ position: 'relative', marginTop: '8px', display: 'flex', height: '10px', width: '100%', overflow: 'hidden', borderRadius: '999px', background: 'rgba(255,255,255,0.1)' }}>
        <div style={{ height: '100%', background: 'linear-gradient(to right, rgba(121, 230, 255, 0.7), var(--sectorum-primary))', transition: 'width 0.7s', width: `${aPct}%` }} />
        <div style={{ height: '100%', flex: 1, background: 'rgba(248,113,113,0.4)' }} />
      </div>

      <div style={{ marginTop: '8px', display: 'flex', alignItems: 'center', justifyContent: 'space-between', fontFamily: 'var(--sectorum-font-mono)', fontSize: '0.6rem', textTransform: 'uppercase', letterSpacing: '0.05em', color: 'var(--sectorum-text-muted)' }}>
        <span>{formatNum(attacker.fighters || 0)} × {attacker.multiplier || '1.0'}</span>
        <span>{formatNum(defender.fighters || 0)} × {defender.multiplier || '1.0'}</span>
      </div>
    </div>
  );
}


function TacticalReadout({ log, rawText, isAdmin }: { log?: string[], rawText?: string, isAdmin: boolean }) {
  const [open, setOpen] = useState(true);
  const [showRaw, setShowRaw] = useState(false);
  if (!log || log.length === 0) return null;

  return (
    <div style={{ borderRadius: 'var(--sectorum-radius-md)', border: '1px solid var(--sectorum-border)', background: 'rgba(0,0,0,0.4)', display: 'flex', flexDirection: 'column' }}>
      <button
        type="button"
        onClick={() => setOpen(!open)}
        aria-expanded={open}
        style={{ display: 'flex', width: '100%', alignItems: 'center', gap: '8px', padding: '10px 16px', background: 'transparent', border: 'none', textAlign: 'left', fontFamily: 'var(--sectorum-font-mono)', fontSize: '0.66rem', textTransform: 'uppercase', letterSpacing: '0.18em', color: 'var(--sectorum-text-muted)', cursor: 'pointer' }}
      >
        <Icons.Terminal style={{ width: '14px', height: '14px' }} />
        Tactical Readout
        <Icons.ChevronRight style={{ marginLeft: 'auto', width: '16px', height: '16px', transform: open ? 'rotate(90deg)' : 'none', transition: 'transform 0.2s' }} />
      </button>
      {open && (
        <div style={{ borderTop: '1px solid var(--sectorum-border)', padding: '12px 16px', display: 'flex', flexDirection: 'column', gap: '8px' }}>
          <ul style={{ margin: 0, padding: 0, listStyle: 'none', display: 'flex', flexDirection: 'column', gap: '6px', fontFamily: 'var(--sectorum-font-mono)', fontSize: '0.72rem', color: 'rgba(52, 211, 153, 0.9)' }}>
            {log.map((line, i) => (
              <li key={i} style={{ display: 'flex', gap: '8px' }}>
                <span style={{ userSelect: 'none', color: 'rgba(52, 211, 153, 0.4)' }}>{'>'}</span>
                <span>{line}</span>
              </li>
            ))}
          </ul>
          
          {isAdmin && rawText && (
            <div style={{ marginTop: '8px' }}>
              <button
                type="button"
                onClick={() => setShowRaw(!showRaw)}
                style={{ background: 'transparent', border: 'none', color: 'var(--sectorum-primary)', opacity: 0.6, fontSize: '0.6rem', textTransform: 'uppercase', cursor: 'pointer', padding: 0 }}
              >
                {showRaw ? 'Hide Raw Technical Details' : 'Show Raw Technical Details'}
              </button>
              {showRaw && (
                <pre style={{ marginTop: '8px', whiteSpace: 'pre-wrap', wordBreak: 'break-all', padding: '12px', background: 'rgba(0,0,0,0.6)', borderRadius: '4px', border: '1px solid rgba(121, 230, 255, 0.1)', fontSize: '10px', color: 'var(--sectorum-text-muted)', maxHeight: '200px', overflowY: 'auto' }}>
                  {rawText}
                </pre>
              )}
            </div>
          )}
        </div>
      )}
    </div>
  );
}

interface BattleReportModalProps {
  report: BattleReportViewModel;
  onClose: () => void;
  onBoard?: () => void;
  onContinue?: () => void;
}

export const BattleReportModal: React.FC<BattleReportModalProps> = ({ report, onClose, onBoard, onContinue }) => {
  const sessionUser = useSessionStore(state => state.user);
  const isAdmin = !!(sessionUser?.isAdmin && sessionUser?.loginID && ['chuck', 'mike'].includes(sessionUser.loginID.toLowerCase()));

  const isVictory = report.outcome === 'victory' || report.outcome === 'disabled' || report.outcome === 'destroyed';

  const isDraw = report.outcome === 'inconclusive';
  
  const OutcomeIcon = isVictory ? Icons.Trophy : Icons.Skull;
  const outcomeWord = isVictory ? "Victory" : isDraw ? "Stalemate" : "Defeat";
  const outcomeColor = isVictory ? "var(--sectorum-success)" : "var(--sectorum-danger)";
  
  const pd = report.parsedData;
  const showParsed = pd && pd.encounterType !== 'unknown';

  return createPortal(
    <div
      style={{ position: 'fixed', inset: 0, zIndex: 9999, display: 'flex', alignItems: 'center', justifyContent: 'center', padding: '16px' }}
      role="dialog"
      aria-modal="true"
    >
      <div 
        style={{ position: 'absolute', inset: 0, background: 'rgba(0,0,0,0.7)', backdropFilter: 'blur(4px)' }} 
        onClick={onClose}
      />

      <section 
        className="combat-glass combat-panel-glow" 
        style={{ 
          position: 'relative', 
          display: 'flex', 
          flexDirection: 'column', 
          width: '100%', 
          maxWidth: '768px', 
          height: 'calc(100vh - 2rem)',
          maxHeight: 'calc(100vh - 2rem)', 
          minHeight: 0,
          borderRadius: '8px', 
          overflow: 'hidden',
          animation: 'sectorum-fade-up 0.3s ease-out'
        }}
      >
        <div className="combat-scan-line" />
        
        {/* corner ticks */}
        <span style={{ position: 'absolute', left: 0, top: 0, width: '16px', height: '16px', borderLeft: '2px solid rgba(121, 230, 255, 0.6)', borderTop: '2px solid rgba(121, 230, 255, 0.6)' }} />
        <span style={{ position: 'absolute', right: 0, top: 0, width: '16px', height: '16px', borderRight: '2px solid rgba(121, 230, 255, 0.6)', borderTop: '2px solid rgba(121, 230, 255, 0.6)' }} />
        <span style={{ position: 'absolute', left: 0, bottom: 0, width: '16px', height: '16px', borderLeft: '2px solid rgba(121, 230, 255, 0.6)', borderBottom: '2px solid rgba(121, 230, 255, 0.6)' }} />
        <span style={{ position: 'absolute', right: 0, bottom: 0, width: '16px', height: '16px', borderRight: '2px solid rgba(121, 230, 255, 0.6)', borderBottom: '2px solid rgba(121, 230, 255, 0.6)' }} />

        {/* header */}
        <header style={{ position: 'relative', zIndex: 10, display: 'flex', alignItems: 'flex-start', justifyContent: 'space-between', gap: '16px', borderBottom: '1px solid var(--sectorum-border)', padding: '16px 24px', flexShrink: 0 }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: '10px' }}>
            <Icons.Swords style={{ width: '16px', height: '16px', color: 'var(--sectorum-primary)' }} />
            <div>
              <h2 style={{ margin: 0, fontFamily: 'var(--sectorum-font-sans)', fontSize: '0.875rem', fontWeight: 'bold', textTransform: 'uppercase', letterSpacing: '0.22em', color: 'var(--sectorum-text-bright)' }}>
                Combat Report
              </h2>
              {pd?.telemetry?.sectorNumber !== undefined && (
                <p style={{ margin: 0, marginTop: '2px', fontFamily: 'var(--sectorum-font-mono)', fontSize: '0.62rem', textTransform: 'uppercase', letterSpacing: '0.16em', color: 'var(--sectorum-text-muted)' }}>
                  Sector {pd.telemetry.sectorNumber}
                </p>
              )}
            </div>
          </div>
          <button
            type="button"
            onClick={onClose}
            style={{ background: 'transparent', border: 'none', color: 'var(--sectorum-text-muted)', cursor: 'pointer', padding: '4px' }}
          >
            <Icons.X style={{ width: '16px', height: '16px' }} />
          </button>
        </header>

        {/* Keep the outcome separate from the transcript so a constrained report cannot cover it. */}
        <div style={{ position: 'relative', zIndex: 10, flexShrink: 0, padding: '16px 24px 0' }}>
          <div style={{ 
            position: 'relative', 
            overflow: 'visible',
            borderRadius: '6px', 
            padding: '16px 20px', 
            flexShrink: 0,
            border: `1px solid ${isVictory ? 'rgba(52, 211, 153, 0.4)' : 'rgba(248, 113, 113, 0.4)'}`,
            background: isVictory ? 'rgba(52, 211, 153, 0.1)' : 'rgba(248, 113, 113, 0.1)'
          }}>
            <div style={{ position: 'relative', display: 'flex', alignItems: 'center', gap: '12px' }}>
              <OutcomeIcon style={{ width: '32px', height: '32px', flexShrink: 0, color: outcomeColor }} />
              <div>
                <div className="combat-text-glow" style={{ fontFamily: 'var(--sectorum-font-sans)', fontSize: '1.5rem', fontWeight: 'bold', textTransform: 'uppercase', letterSpacing: '0.16em', color: outcomeColor }}>
                  {outcomeWord}
                </div>
                <div style={{ fontFamily: 'var(--sectorum-font-mono)', fontSize: '0.7rem', textTransform: 'uppercase', letterSpacing: '0.2em', color: 'var(--sectorum-text-muted)' }}>
                  {report.headline}
                </div>
              </div>
            </div>
          </div>
        </div>

        {/* scrollable content */}
        <div style={{ position: 'relative', zIndex: 10, display: 'flex', flexDirection: 'column', gap: '20px', padding: '16px 24px 24px', overflowY: 'auto', flex: '1 1 0', minHeight: 0 }}>

          {showParsed && pd.attacker && pd.defender ? (
            <>
              {/* combatants comparison */}
              <div style={{ display: 'flex', flexWrap: 'wrap', gap: '16px', alignItems: 'stretch' }}>
                <CombatantCard side={pd.attacker} isPlayer={report.isPlayerAttacker === true} isDefeatedWave={pd.encounterType === 'fighter-wave'} />
                
                <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'center', flexShrink: 0, minWidth: '40px' }}>
                  <span style={{ 
                    display: 'flex', alignItems: 'center', justifyContent: 'center', width: '36px', height: '36px', 
                    borderRadius: '50%', background: 'rgba(0,0,0,0.6)', border: '1px solid rgba(121, 230, 255, 0.4)', 
                    color: 'var(--sectorum-primary)', fontFamily: 'var(--sectorum-font-sans)', fontSize: '0.75rem', fontWeight: 'bold' 
                  }}>VS</span>
                </div>
                
                <CombatantCard side={pd.defender} isPlayer={report.isPlayerAttacker === false} isDefeatedWave={false} isCaptured={report.targetCaptured === true} />
              </div>

              {/* power differential */}
              <PowerBar attacker={pd.attacker} defender={pd.defender} />

              {/* prominent rewards for raids/salvage */}
              {pd.rewards && pd.rewards.length > 0 && (
                <div style={{ padding: '16px', background: 'rgba(52, 211, 153, 0.05)', border: '1px solid rgba(52, 211, 153, 0.2)', borderRadius: '6px' }}>
                  <div style={{ color: 'var(--sectorum-success)', fontFamily: 'var(--sectorum-font-mono)', fontSize: '0.62rem', textTransform: 'uppercase', letterSpacing: '0.16em', marginBottom: '8px' }}>
                    ACQUIRED ITEMS
                  </div>
                  <ul style={{ margin: 0, padding: 0, listStyle: 'none', display: 'flex', flexDirection: 'column', gap: '4px' }}>
                    {pd.rewards.map((reward, idx) => (
                      <li key={idx} style={{ fontFamily: 'var(--sectorum-font-mono)', fontSize: '0.875rem', color: 'var(--sectorum-text-bright)' }}>
                        <span style={{ color: 'var(--sectorum-success)', marginRight: '8px' }}>+</span>
                        {reward}
                      </li>
                    ))}
                  </ul>
                </div>
              )}

            </>
          ) : (
             <div style={{ display: 'flex', gap: '16px', background: 'rgba(0,0,0,0.4)', padding: '16px', borderRadius: '6px', border: '1px solid rgba(121, 230, 255, 0.2)' }}>
               <div style={{ flex: 1 }}>
                 <div style={{ color: 'var(--sectorum-primary)', opacity: 0.6, fontSize: '0.75rem', marginBottom: '4px', textTransform: 'uppercase' }}>{report.attackerName} LOSSES</div>
                 <div style={{ fontSize: '0.875rem' }}>Check ship systems for damage.</div>
               </div>
               <div style={{ flex: 1 }}>
                 <div style={{ color: 'var(--sectorum-primary)', opacity: 0.6, fontSize: '0.75rem', marginBottom: '4px', textTransform: 'uppercase' }}>{report.defenderName} LOSSES</div>
                 <div style={{ fontSize: '0.875rem' }}>Unknown without scan.</div>
               </div>
             </div>
          )}

          {/* tactical readout */}
          <TacticalReadout log={pd?.log} rawText={report.raw} isAdmin={isAdmin} />

        </div>

        {/* footer actions */}
        <footer style={{ position: 'relative', zIndex: 10, display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: '12px', borderTop: '1px solid var(--sectorum-border)', padding: '16px 24px', flexShrink: 0 }}>
          <span style={{ fontFamily: 'var(--sectorum-font-mono)', fontSize: '0.66rem', textTransform: 'uppercase', letterSpacing: '0.16em', color: outcomeColor }}>
            {pd?.rewards && pd.rewards.length > 0 ? pd.rewards.join(' · ') : (report.targetCaptured ? 'Captured hull secured · disabled' : (report.playerDestroyed || report.playerPodded ? 'Vessel lost · Respawn required' : (pd?.encounterType === 'raid' ? 'Raid Concluded' : 'Combat Concluded')))}
          </span>
          <div style={{ display: 'flex', alignItems: 'center', gap: '10px' }}>
            {report.targetDisabled && onBoard && (
               <button
                 type="button"
                 onClick={onBoard}
                 style={{ padding: '8px 16px', borderRadius: '4px', border: '1px solid var(--sectorum-warning)', background: 'rgba(251, 191, 36, 0.1)', color: 'var(--sectorum-warning)', fontFamily: 'var(--sectorum-font-sans)', fontSize: '0.75rem', fontWeight: 'bold', textTransform: 'uppercase', letterSpacing: '0.16em', cursor: 'pointer' }}
               >
                 Board
               </button>
            )}
            <button
              type="button"
              onClick={onClose}
              style={{ padding: '8px 16px', borderRadius: '4px', border: '1px solid var(--sectorum-border)', background: 'rgba(0,0,0,0.3)', color: 'var(--sectorum-text-bright)', fontFamily: 'var(--sectorum-font-sans)', fontSize: '0.75rem', fontWeight: 'bold', textTransform: 'uppercase', letterSpacing: '0.16em', cursor: 'pointer' }}
            >
              Close
            </button>
            <button
              type="button"
              onClick={onContinue ?? onClose}
              style={{ display: 'flex', alignItems: 'center', gap: '8px', padding: '8px 16px', borderRadius: '4px', border: 'none', background: 'var(--sectorum-primary)', color: '#03131f', fontFamily: 'var(--sectorum-font-sans)', fontSize: '0.75rem', fontWeight: 'bold', textTransform: 'uppercase', letterSpacing: '0.16em', cursor: 'pointer' }}
            >
              Continue
              <Icons.ChevronRight style={{ width: '16px', height: '16px' }} />
            </button>
          </div>
        </footer>
      </section>
    </div>,
    document.body
  );
};
