import React, { useState, useEffect, useRef } from 'react';
import { useCasinoStore } from '../../../stores/useCasinoStore';
import { usePlayerStore } from '../../../state/stores';
import { currentShipFor } from '../../../models';
import { SectorumButton } from '../../../components/ui/SectorumButton';
import { SectorumConfirmModal } from '../../../components/ui/SectorumConfirmModal';
import { ZETRONA_TABLE_LIMIT } from '../casinoConfig';

const SEGMENTS = [
  { id: 0, value: 1, label: '1x', img: '/assets/images/casino/zetronawheel/1.png', color: '#78909C' },
  { id: 1, value: 2, label: '2x', img: '/assets/images/casino/zetronawheel/2.png', color: '#66BB6A' },
  { id: 2, value: 5, label: '5x', img: '/assets/images/casino/zetronawheel/5.png', color: '#42A5F5' },
  { id: 3, value: 10, label: '10x', img: '/assets/images/casino/zetronawheel/10.png', color: '#AB47BC' },
  { id: 4, value: 20, label: '20x', img: '/assets/images/casino/zetronawheel/20.png', color: '#FFA726' },
  { id: 5, value: 401, label: '40x (A)', img: '/assets/images/casino/zetronawheel/401.png', color: '#EF5350' },
  { id: 6, value: 402, label: '40x (B)', img: '/assets/images/casino/zetronawheel/402.png', color: '#EC407A' },
];

const BET_AMOUNTS = [10, 20, 50, 100, 200, 500, 1000, 2000, 5000, 10000];

/**
 * Zetrona Wheel — multi-segment betting with wheel spin and authentic graphics.
 * Bypasses wager panel; individual BET commands deduct from credits.
 */
export const ZetronaWheelGame: React.FC = () => {
  const sendCommand = useCasinoStore(s => s.sendCommand);
  const settleGame = useCasinoStore(s => s.settleGame);
  const abandonActiveGame = useCasinoStore(s => s.abandonActiveGame);
  const gameData = useCasinoStore(s => s.gameData);
  const loading = useCasinoStore(s => s.loading);
  const error = useCasinoStore(s => s.error);

  const player = usePlayerStore(s => s.player);
  const ship = player ? currentShipFor(player) : null;

  const [bets, setBets] = useState<number[]>(new Array(7).fill(0));
  const [selectedSeg, setSelectedSeg] = useState<number | null>(null);
  const [spinning, setSpinning] = useState(false);
  const [wheelAngle, setWheelAngle] = useState(0);
  const [outcome, setOutcome] = useState<number | null>(null);
  const [segResults, setSegResults] = useState<string[]>([]);
  const [totalPayout, setTotalPayout] = useState(0);
  const [gameOver, setGameOver] = useState(false);
  const [showHelp, setShowHelp] = useState(false);
  const [showQuitConfirm, setShowQuitConfirm] = useState(false);
  const spinTimerRef = useRef<number | null>(null);

  // Parse recovery state
  useEffect(() => {
    if (!gameData) return;
    const parts = gameData.split('|');
    if (parts[1] !== 'ZETRONA') return;

    // AWAITING_BETS state (client-visible): V1|ZETRONA|AWAITING_BETS|bets
    // GAME_OVER state: V1|ZETRONA|GAME_OVER|outcome|bets|payout
    if (parts[2] === 'AWAITING_BETS') {
      const betStr = parts[3] || parts[4] || '0,0,0,0,0,0,0';
      const parsed = betStr.split(',').map(Number);
      if (parsed.length === 7) setBets(parsed);
    } else if (parts[2] === 'GAME_OVER') {
      setGameOver(true);
      setOutcome(parseInt(parts[3]) || 0);
    }
  }, [gameData]);

  const totalBet = bets.reduce((a, b) => a + b, 0);
  const remainingCapacity = ZETRONA_TABLE_LIMIT - totalBet;

  const handlePlaceBet = async (segIndex: number, amount: number) => {
    const result = await sendCommand(`BET:${segIndex}:${amount}`);
    if (!result) return;
    // BET_PLACED|segIndex|amount|totalBet
    if (result.startsWith('BET_PLACED')) {
      const parts = result.split('|');
      const idx = parseInt(parts[1]);
      const amt = parseInt(parts[2]);
      setBets(prev => {
        const next = [...prev];
        next[idx] = amt;
        return next;
      });
    } else if (typeof result === 'string' && result.includes('TABLE_LIMIT')) {
      // Server rejected due to aggregate table limit
      useCasinoStore.setState({ error: `Table limit exceeded. Maximum total bets: $${ZETRONA_TABLE_LIMIT.toLocaleString()}` });
    }
    setSelectedSeg(null);
  };

  const handleRemoveBet = async (segIndex: number) => {
    const result = await sendCommand(`REMOVEBET:${segIndex}`);
    if (!result) return;
    if (result.startsWith('BET_REMOVED')) {
      setBets(prev => {
        const next = [...prev];
        next[segIndex] = 0;
        return next;
      });
    }
  };

  const handleSpin = async () => {
    if (totalBet <= 0 || spinning) return;
    setSpinning(true);
    setOutcome(null);
    setGameOver(false);
    setSegResults([]);

    const result = await sendCommand('SPIN');
    if (!result || !result.startsWith('SPIN_RESULT')) {
      setSpinning(false);
      return;
    }

    // SPIN_RESULT|outcome|segResult1,segResult2,...|totalPayout
    const parts = result.split('|');
    const out = parseInt(parts[1]) || 1;
    const sResults = (parts[2] || '').split(',');
    const po = parseInt(parts[3]) || 0;

    // Map outcome value to the segment index on the wheel
    const segIdx = SEGMENTS.findIndex(s => s.value === out);
    const segCount = SEGMENTS.length;
    const segAngle = 360 / segCount;

    // Target: spin several full rotations, then land with the pointer on the winning segment.
    // Add jitter within the segment arc so it doesn't always hit dead-center.
    const jitter = (Math.random() - 0.5) * (segAngle * 0.6);
    const segCenterAngle = segIdx >= 0 ? segIdx * segAngle + segAngle / 2 : 0;
    const startAngle = wheelAngle % 360;
    const spins = 5 + Math.floor(Math.random() * 3);
    const targetAngle = startAngle + spins * 360 + (360 - segCenterAngle + jitter);
    const startTime = Date.now();
    const duration = 4500;

    const animateSpin = () => {
      const elapsed = Date.now() - startTime;
      const t = Math.min(1, elapsed / duration);
      // Ease out cubic
      const eased = 1 - Math.pow(1 - t, 3);
      const current = startAngle + (targetAngle - startAngle) * eased;
      setWheelAngle(current);

      if (t >= 1) {
        setSpinning(false);
        setOutcome(out);
        setSegResults(sResults);
        setTotalPayout(po);
        setGameOver(true);
        settleGame(po);
      } else {
        spinTimerRef.current = requestAnimationFrame(animateSpin);
      }
    };

    spinTimerRef.current = requestAnimationFrame(animateSpin);
  };

  useEffect(() => {
    return () => {
      if (spinTimerRef.current) cancelAnimationFrame(spinTimerRef.current);
    };
  }, []);

  const handleQuit = () => {
    if (totalBet > 0) {
      setShowQuitConfirm(true);
    } else {
      void abandonActiveGame();
    }
  };

  const confirmQuit = async () => {
    setShowQuitConfirm(false);
    // End the server session with a zero payout; placed bets are forfeited.
    await abandonActiveGame();
  };

  return (
    <div className="casino-game zetrona-game">
      {/* Wheel display */}
      <div className="zetrona-wheel-stage">
        <div className="zetrona-wheel-pointer">▼</div>
        <div className="zetrona-wheel-disc-wrap">
          <img
            src="/assets/images/casino/zetronawheel/ZetronaWheel.png"
            alt="Zetrona Wheel"
            className="zetrona-wheel-img"
            style={{ transform: `rotate(${wheelAngle}deg)` }}
          />
          {outcome !== null && !spinning && (
            <div className="zetrona-outcome-card">
              <img
                src={`/assets/images/casino/zetronawheel/${outcome}.png`}
                alt={`Result ${outcome}`}
                className="zetrona-outcome-img"
              />
            </div>
          )}
        </div>
      </div>

      {/* Segment bet cards */}
      <div className="zetrona-segments">
        {SEGMENTS.map((seg, i) => (
          <div
            key={i}
            className={`zetrona-segment ${bets[i] > 0 ? 'zetrona-segment-bet' : ''} ${outcome !== null && segResults[i]?.startsWith('WIN') ? 'zetrona-segment-win' : ''} ${outcome !== null && segResults[i] === 'LOSE' ? 'zetrona-segment-lose' : ''} ${!gameOver && !spinning && !loading ? 'zetrona-segment-clickable' : ''}`}
            style={{ borderColor: seg.color }}
            onClick={() => {
              if (!gameOver && !spinning && !loading) {
                setSelectedSeg(i);
              }
            }}
          >
            <div className="zetrona-card-img-wrap">
              <img src={seg.img} alt={seg.label} className="zetrona-card-img" />
            </div>
            {bets[i] > 0 && (
              <span className="zetrona-segment-bet-amount">${bets[i].toLocaleString()}</span>
            )}
            {outcome !== null && segResults[i]?.startsWith('WIN:') && (
              <span className="zetrona-segment-win-text">
                WIN ${parseInt(segResults[i].split(':')[1]).toLocaleString()}
              </span>
            )}
            {outcome !== null && segResults[i] === 'LOSE' && (
              <span className="zetrona-segment-lose-text">LOSE</span>
            )}
            {!gameOver && !spinning && (
              <div className="zetrona-segment-actions">
                {bets[i] > 0 && (
                  <SectorumButton
                    size="sm"
                    variant="quiet"
                    onClick={(e) => {
                      e.stopPropagation();
                      handleRemoveBet(i);
                    }}
                    disabled={loading}
                  >
                    ✕
                  </SectorumButton>
                )}
              </div>
            )}
          </div>
        ))}
      </div>

      {/* Bet amount selector modal */}
      {selectedSeg !== null && (
        <div className="zetrona-bet-modal">
          <h4>Select Bet Amount for {SEGMENTS[selectedSeg].label}</h4>
          <div className="zetrona-bet-amounts">
            {BET_AMOUNTS.filter(a => {
              // Must be affordable AND within remaining table capacity (accounting for replacement of existing bet on this segment)
              const effectiveCapacity = remainingCapacity + bets[selectedSeg!];
              return a <= (ship?.credits || 0) && a <= effectiveCapacity;
            }).map(amount => (
              <SectorumButton
                key={amount}
                size="sm"
                variant="quiet"
                onClick={() => handlePlaceBet(selectedSeg!, amount)}
                disabled={loading}
              >
                ${amount.toLocaleString()}
              </SectorumButton>
            ))}
            {BET_AMOUNTS.every(a => a > (remainingCapacity + bets[selectedSeg!]) || a > (ship?.credits || 0)) && (
              <p className="casino-error" style={{ gridColumn: '1/-1' }}>Table limit reached or insufficient credits.</p>
            )}
          </div>
          <SectorumButton size="sm" variant="secondary" onClick={() => setSelectedSeg(null)}>
            CANCEL
          </SectorumButton>
        </div>
      )}

      {/* Status */}
      <div className="zetrona-status">
        <span>Total Bet: ${totalBet.toLocaleString()}</span>
        <span>TABLE LIMIT: ${ZETRONA_TABLE_LIMIT.toLocaleString()} TOTAL</span>
        <span>Remaining: ${remainingCapacity.toLocaleString()}</span>
      </div>

      {error && <p className="casino-error">{error}</p>}

      {/* Actions */}
      {!gameOver && !spinning && (
        <div className="casino-action-buttons">
          <SectorumButton
            size="sm"
            variant="primary"
            onClick={handleSpin}
            disabled={loading || totalBet <= 0}
          >
            🎡 SPIN
          </SectorumButton>
          <SectorumButton size="sm" variant="secondary" onClick={handleQuit} disabled={loading}>
            QUIT
          </SectorumButton>
        </div>
      )}

      {gameOver && totalPayout > 0 && (
        <p className="casino-status-text casino-status-win">
          WON ${totalPayout.toLocaleString()}!
        </p>
      )}
      {gameOver && totalPayout === 0 && totalBet > 0 && (
        <p className="casino-status-text casino-status-loss">
          No winning bets.
        </p>
      )}

      {/* Quit confirmation */}
      {showQuitConfirm && (
        <SectorumConfirmModal
          isOpen={showQuitConfirm}
          title="Leave Zetrona?"
          message={`Leaving now will forfeit all currently placed bets ($${totalBet.toLocaleString()} total). This cannot be undone.`}
          confirmLabel="LEAVE (FORFEIT)"
          onConfirm={confirmQuit}
          onCancel={() => setShowQuitConfirm(false)}
        />
      )}

      <button className="casino-help-toggle" onClick={() => setShowHelp(!showHelp)}>
        {showHelp ? 'HIDE RULES' : 'HOW TO PLAY'}
      </button>
      {showHelp && (
        <div className="casino-help-box">
          <p>Place bets on any of the 7 wheel segments.</p>
          <p>If the wheel lands on your segment, you win the multiplier × your bet.</p>
          <p>Multiple segment bets allowed. Leaving forfeits all placed bets.</p>
        </div>
      )}
    </div>
  );
};
