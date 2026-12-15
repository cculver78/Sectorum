import React, { useState, useEffect, useRef } from 'react';
import { useCasinoStore } from '../../../stores/useCasinoStore';
import { SectorumButton } from '../../../components/ui/SectorumButton';

interface Racer {
  name: string;
  color: string;
  odds: number;
}

type BetType = 'WIN' | 'PLACE' | 'SHOW';

/**
 * Drift Racer — 6 racers, pick one + bet type, watch the race.
 */
export const DriftRacerGame: React.FC = () => {
  const sendCommand = useCasinoStore(s => s.sendCommand);
  const settleGame = useCasinoStore(s => s.settleGame);
  const gameData = useCasinoStore(s => s.gameData);
  const loading = useCasinoStore(s => s.loading);
  const error = useCasinoStore(s => s.error);

  const [racers, setRacers] = useState<Racer[]>([]);
  const [selectedRacer, setSelectedRacer] = useState(-1);
  const [betType, setBetType] = useState<BetType>('WIN');
  const [betLocked, setBetLocked] = useState(false);
  const [raceRunning, setRaceRunning] = useState(false);
  const [raceFinished, setRaceFinished] = useState(false);
  const [finishOrder, setFinishOrder] = useState<number[]>([]);
  const [progress, setProgress] = useState<number[]>([]);
  const [payout, setPayout] = useState(0);
  const [commentary, setCommentary] = useState('');
  const [showHelp, setShowHelp] = useState(false);
  const animRef = useRef<number | null>(null);

  // Parse initial state
  useEffect(() => {
    if (!gameData) return;
    const parts = gameData.split('|');

    if (parts[1] !== 'DRIFT') return;

    // Parse racers from parts[4]
    // For AWAITING_BET: V1|DRIFT|AWAITING_BET|wager|racerData
    // For BET_LOCKED: V1|DRIFT|BET_LOCKED|wager|racerData|selectedRacer|betType
    // For GAME_OVER: V1|DRIFT|GAME_OVER|wager|racerData|finishOrder|racer|betType|payout
    const racerData = parts[4] || '';
    const parsed = racerData.split(',').map(entry => {
      const [name, color, odds] = entry.split(':');
      return { name: name || '', color: color || '888888', odds: parseInt(odds) || 0 };
    });
    if (parsed.length === 6) setRacers(parsed);

    if (parts[2] === 'BET_LOCKED') {
      setSelectedRacer(parseInt(parts[5]) || 0);
      setBetType((parts[6] || 'WIN') as BetType);
      setBetLocked(true);
    } else if (parts[2] === 'GAME_OVER') {
      setBetLocked(true);
      setRaceFinished(true);
      const fo = (parts[5] || '').split(',').map(Number);
      setFinishOrder(fo);
      setPayout(parseInt(parts[8]) || 0);
      setSelectedRacer(parseInt(parts[6]) || 0);
      setBetType((parts[7] || 'WIN') as BetType);
    }
  }, [gameData]);

  const handleSelectRacer = (index: number) => {
    if (betLocked || raceRunning) return;
    setSelectedRacer(index);
  };

  const handleLockBet = async () => {
    if (selectedRacer < 0) return;
    const result = await sendCommand(`SELECT:${selectedRacer}:${betType}`);
    if (result && result.startsWith('BET_LOCKED')) {
      setBetLocked(true);
    }
  };

  const handleStartRace = async () => {
    setRaceRunning(true);
    setCommentary("AND THEY'RE OFF!");
    setProgress(new Array(6).fill(0));

    const result = await sendCommand('STARTRACE');
    if (!result || !result.startsWith('RACE_RESULT')) {
      setRaceRunning(false);
      return;
    }

    const parts = result.split('|');
    const fo = parts[1].split(',').map(Number);
    const racePayout = parseInt(parts[2]) || 0;

    // Build per-racer speed profiles that create an exciting race.
    // Each racer gets a random early speed plus a final target based on finish position,
    // blended over time so lead changes happen mid-race.
    const racerCount = 6;

    // For each racer, determine their finish-position-based target speed.
    // Winner (position 0) finishes at 100%, others proportionally behind.
    const finalTargets = new Array(racerCount).fill(0);
    fo.forEach((racerIdx, position) => {
      finalTargets[racerIdx] = position === 0 ? 1.0 : Math.max(0.5, 1.0 - position * 0.07);
    });

    // Give each racer a random "early speed" factor so they don't all move identically.
    // This creates natural lead changes as some start fast and fade, others start slow and surge.
    const earlySpeeds = Array.from({ length: racerCount }, () => 0.7 + Math.random() * 0.6);
    // Phase shift creates different surge/fade timing per racer
    const phaseShift = Array.from({ length: racerCount }, () => Math.random() * Math.PI * 2);

    const startTime = Date.now();
    const duration = 5000;
    let lastCommentaryAt = 0;

    const animate = () => {
      const elapsed = Date.now() - startTime;
      const t = Math.min(1, elapsed / duration);

      // Blend factor: how much of the final order to apply (0 = all random, 1 = final positions)
      // Stays low until ~60% of the race, then ramps sharply so the finish is determined late.
      const orderBlend = t < 0.55 ? t * 0.3 : Math.pow((t - 0.55) / 0.45, 1.5) * 0.7 + 0.3 * 0.55;

      const newProgress = finalTargets.map((finalTarget, i) => {
        // Early random speed with sinusoidal variation (racers speed up and slow down)
        const earlyProgress = earlySpeeds[i] * t + Math.sin(t * 6 + phaseShift[i]) * 0.04 * (1 - t);
        // Final determined progress
        const finalProgress = finalTarget * (1 - Math.pow(1 - t, 3));
        // Blend between random racing and final order
        const blended = earlyProgress * (1 - orderBlend) + finalProgress * orderBlend;
        // Clamp and add tiny jitter while racing
        const jitter = t < 0.95 ? (Math.random() - 0.5) * 0.015 : 0;
        return Math.max(0, Math.min(1, blended + jitter));
      });

      setProgress(newProgress);

      // Dynamic commentary based on current visual leader
      if (t > 0.1 && t < 0.95 && elapsed - lastCommentaryAt > 800) {
        const leader = newProgress.indexOf(Math.max(...newProgress));
        if (t < 0.4) {
          setCommentary(`${racers[leader]?.name.toUpperCase()} TAKES AN EARLY LEAD!`);
        } else if (t < 0.7) {
          setCommentary(`${racers[leader]?.name.toUpperCase()} IS PUSHING AHEAD!`);
        } else {
          setCommentary('APPROACHING THE FINISH LINE!');
        }
        lastCommentaryAt = elapsed;
      }

      if (t >= 1) {
        // Snap to final positions
        setProgress(finalTargets);
        setFinishOrder(fo);
        setRaceFinished(true);
        setRaceRunning(false);
        setPayout(racePayout);
        setCommentary(`${racers[fo[0]]?.name.toUpperCase()} WINS THE RACE!`);
        // Let the player see the finish before the game-over overlay
        setTimeout(() => { 
          let customText = `WON $${racePayout.toLocaleString()}!`;
          if (racePayout > 0 && selectedRacer >= 0) {
            const odds = racers[selectedRacer].odds;
            if (betType === 'WIN') {
              customText += ` (${odds}:1 * wager)`;
            } else if (betType === 'PLACE') {
              customText += ` (${odds}:1 / 2 * wager)`;
            } else if (betType === 'SHOW') {
              customText += ` (${odds}:1 / 3 * wager)`;
            }
          }
          settleGame(racePayout, racePayout > 0 ? customText : undefined); 
        }, 2000);
      } else {
        animRef.current = requestAnimationFrame(animate);
      }
    };

    animRef.current = requestAnimationFrame(animate);
  };

  useEffect(() => {
    return () => {
      if (animRef.current) cancelAnimationFrame(animRef.current);
    };
  }, []);

  const getOrdinal = (n: number) => {
    const s = ['th', 'st', 'nd', 'rd'];
    const v = n % 100;
    return n + (s[(v - 20) % 10] || s[v] || s[0]);
  };

  return (
    <div className="casino-game drift-game">
      {/* Racer lanes */}
      <div className="drift-lanes">
        {racers.map((racer, i) => (
          <div
            key={i}
            className={`drift-lane ${selectedRacer === i ? 'drift-lane-selected' : ''}`}
            onClick={() => handleSelectRacer(i)}
          >
            <span className="drift-lane-name">{racer.name}</span>
            <span className="drift-lane-odds">{racer.odds}:1</span>
            <div className="drift-lane-track">
              <div
                className="drift-lane-progress"
                style={{
                  width: `${(progress[i] || 0) * 100}%`,
                  backgroundColor: `#${racer.color}`,
                }}
              />
              <div
                className="drift-ship-dot"
                style={{
                  left: `${(progress[i] || 0) * 100}%`,
                  backgroundColor: `#${racer.color}`,
                }}
              />
            </div>
            {raceFinished && (
              <span className="drift-lane-position">
                {getOrdinal(finishOrder.indexOf(i) + 1)}
              </span>
            )}
          </div>
        ))}
      </div>

      {/* Commentary */}
      {commentary && (
        <p className="drift-commentary">{commentary}</p>
      )}

      {error && <p className="casino-error">{error}</p>}

      {/* Bet controls */}
      {!betLocked && !raceRunning && (
        <div className="drift-bet-controls">
          <div className="drift-bet-type">
            {(['WIN', 'PLACE', 'SHOW'] as BetType[]).map(bt => (
              <SectorumButton
                key={bt}
                size="sm"
                variant={betType === bt ? 'primary' : 'quiet'}
                onClick={() => setBetType(bt)}
              >
                {bt}
              </SectorumButton>
            ))}
          </div>
          <SectorumButton
            size="sm"
            variant="primary"
            onClick={handleLockBet}
            disabled={loading || selectedRacer < 0}
          >
            LOCK BET
          </SectorumButton>
        </div>
      )}

      {betLocked && !raceRunning && !raceFinished && (
        <div className="casino-action-buttons">
          <SectorumButton size="sm" variant="primary" onClick={handleStartRace} disabled={loading}>
            🏁 START RACE
          </SectorumButton>
        </div>
      )}

      {raceFinished && payout > 0 && (
        <p className="casino-status-text casino-status-win">
          WON ${payout.toLocaleString()}!
        </p>
      )}
      {raceFinished && payout === 0 && (
        <p className="casino-status-text casino-status-loss">
          {racers[selectedRacer]?.name} finished {getOrdinal(finishOrder.indexOf(selectedRacer) + 1)}.
        </p>
      )}

      <button className="casino-help-toggle" onClick={() => setShowHelp(!showHelp)}>
        {showHelp ? 'HIDE RULES' : 'HOW TO PLAY'}
      </button>
      {showHelp && (
        <div className="casino-help-box">
          <p>Select a ship and bet type (Win/Place/Show).</p>
          <p><strong>WIN:</strong> Ship must finish 1st. Pays odds × wager.</p>
          <p><strong>PLACE:</strong> Ship must finish top 2. Pays odds÷2 × wager.</p>
          <p><strong>SHOW:</strong> Ship must finish top 3. Pays odds÷3 × wager.</p>
        </div>
      )}
    </div>
  );
};
