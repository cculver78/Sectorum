import React, { useState, useEffect } from 'react';
import { useCasinoStore } from '../../../stores/useCasinoStore';
import { SectorumButton } from '../../../components/ui/SectorumButton';

type TileState = 'hidden' | 'safe' | 'mine';

interface TileInfo {
  state: TileState;
  multiplier?: number;
}

/**
 * Zygon's Gambit — 5x5 minefield grid.
 * Click tiles to reveal multipliers or mines.
 */
export const ZygonsGambitGame: React.FC = () => {
  const sendCommand = useCasinoStore(s => s.sendCommand);
  const settleGame = useCasinoStore(s => s.settleGame);
  const gameData = useCasinoStore(s => s.gameData);
  const loading = useCasinoStore(s => s.loading);
  const error = useCasinoStore(s => s.error);
  const phase = useCasinoStore(s => s.phase);

  const [tiles, setTiles] = useState<TileInfo[]>(Array(25).fill({ state: 'hidden' }));
  const [pot, setPot] = useState(0);
  const [revealed, setRevealed] = useState(0);
  const [gameOver, setGameOver] = useState(false);
  const [resultText, setResultText] = useState('');
  const [showHelp, setShowHelp] = useState(false);
  const [settling, setSettling] = useState(false);

  // Parse initial/recovery state
  useEffect(() => {
    if (!gameData) return;
    const parts = gameData.split('|');
    if (parts.length >= 8 && parts[1] === 'ZYGON') {
      const gridEntries = parts[4].split(',');
      const mask = parts[5];
      const newTiles: TileInfo[] = [];
      for (let i = 0; i < 25; i++) {
        if (mask[i] === '1') {
          if (gridEntries[i] === 'M') {
            newTiles.push({ state: 'mine' });
          } else if (gridEntries[i] === '?') {
            newTiles.push({ state: 'hidden' });
          } else {
            newTiles.push({ state: 'safe', multiplier: parseFloat(gridEntries[i]) });
          }
        } else {
          newTiles.push({ state: 'hidden' });
        }
      }
      setTiles(newTiles);
      setPot(Math.round(parseFloat(parts[6]) || 0));
      setRevealed(parseInt(parts[7]) || 0);
      if (parts[2] === 'GAME_OVER') setGameOver(true);
    }
  }, [gameData]);

  const handleReveal = async (index: number) => {
    if (gameOver || tiles[index].state !== 'hidden') return;

    const result = await sendCommand(`REVEAL:${index}`);
    if (!result) return;

    const parts = result.split('|');

    if (parts[0] === 'SAFE') {
      const tileIdx = parseInt(parts[1]);
      const multiplier = parseFloat(parts[2]);
      const newPot = parseInt(parts[3]);
      setTiles(prev => {
        const next = [...prev];
        next[tileIdx] = { state: 'safe', multiplier };
        return next;
      });
      setPot(newPot);
      setRevealed(r => r + 1);
      setResultText(`${multiplier}x — Pot: $${newPot.toLocaleString()}`);
    } else if (parts[0] === 'MINE') {
      const hitIdx = parseInt(parts[1]);
      const minePositions = parts[2].split(',').map(Number);
      setTiles(prev => {
        const next = [...prev];
        next[hitIdx] = { state: 'mine' };
        minePositions.forEach(mi => {
          next[mi] = { state: 'mine' };
        });
        return next;
      });
      setResultText('PLASMA CHARGE! You hit a mine.');
      // Let the player see the mine explosion before the game-over overlay
      await new Promise(r => setTimeout(r, 1500));
      setGameOver(true);
      await settleGame(0);
    } else if (parts[0] === 'AUTOCASHOUT') {
      const tileIdx = parseInt(parts[1]);
      const multiplier = parseFloat(parts[2]);
      const payout = parseInt(parts[3]);
      setTiles(prev => {
        const next = [...prev];
        next[tileIdx] = { state: 'safe', multiplier };
        return next;
      });
      setPot(payout);
      setRevealed(20);
      setResultText(`ALL CLEAR! Won $${payout.toLocaleString()}`);
      await new Promise(r => setTimeout(r, 2000));
      setGameOver(true);
      await settleGame(payout);
    }
  };

  const handleCashOut = async () => {
    const result = await sendCommand('CASHOUT');
    if (!result) return;
    const parts = result.split('|');
    if (parts[0] === 'CASHOUT') {
      const payout = parseInt(parts[1]);
      setSettling(true);
      setResultText(`Cashed out! Won $${payout.toLocaleString()}`);
      await new Promise(r => setTimeout(r, 1500));
      setGameOver(true);
      await settleGame(payout);
    }
  };

  const getTileClass = (tile: TileInfo) => {
    if (tile.state === 'hidden') return 'zygon-tile-hidden';
    if (tile.state === 'mine') return 'zygon-tile-mine';
    if (!tile.multiplier) return 'zygon-tile-safe';
    if (tile.multiplier >= 3.0) return 'zygon-tile-gold';
    if (tile.multiplier >= 1.8) return 'zygon-tile-orange';
    if (tile.multiplier >= 1.3) return 'zygon-tile-green';
    if (tile.multiplier >= 1.15) return 'zygon-tile-blue';
    return 'zygon-tile-dim';
  };

  return (
    <div className="casino-game zygon-game">
      <div className="zygon-status">
        <div className="zygon-stat-pill">
          <span className="zygon-stat-label">RUNNING POT</span>
          <span className="zygon-stat-val text-amber">${pot.toLocaleString()}</span>
        </div>
        <div className="zygon-stat-pill">
          <span className="zygon-stat-label">CRYSTALS FOUND</span>
          <span className="zygon-stat-val text-info">{revealed} / 20</span>
        </div>
        <div className="zygon-stat-pill">
          <span className="zygon-stat-label">CHARGES REMAINING</span>
          <span className="zygon-stat-val text-danger">{5 - tiles.filter(t => t.state === 'mine').length}</span>
        </div>
      </div>

      <div className="zygon-grid">
        {tiles.map((tile, i) => (
          <button
            key={i}
            className={`zygon-tile ${getTileClass(tile)}`}
            onClick={() => handleReveal(i)}
            disabled={loading || settling || gameOver || tile.state !== 'hidden'}
          >
            {tile.state === 'safe' && (
              <span className="zygon-tile-mult">{tile.multiplier?.toFixed(2)}x</span>
            )}
            {tile.state === 'mine' && <span className="zygon-tile-mine-icon">💥</span>}
            {tile.state === 'hidden' && <span className="zygon-tile-q">?</span>}
          </button>
        ))}
      </div>

      {resultText && (
        <p className={`casino-status-text ${resultText.includes('BOOM') ? 'casino-status-loss' : 'casino-status-win'}`}>
          {resultText}
        </p>
      )}

      {error && <p className="casino-error">{error}</p>}

      {phase !== 'result' && revealed > 0 && (
        <div className="casino-action-buttons">
          <SectorumButton size="sm" variant="secondary" onClick={handleCashOut} disabled={loading || settling}>
            💰 CASH OUT (${pot.toLocaleString()})
          </SectorumButton>
        </div>
      )}

      <button className="casino-help-toggle" onClick={() => setShowHelp(!showHelp)}>
        {showHelp ? 'HIDE RULES' : 'HOW TO PLAY'}
      </button>
      {showHelp && (
        <div className="casino-help-box">
          <p>Click tiles to reveal multipliers. Your pot grows with each safe tile.</p>
          <p>5 hidden plasma charges will end your game instantly.</p>
          <p>Cash out at any time to keep your running pot.</p>
          <p>Reveal all 20 safe tiles for automatic cashout.</p>
        </div>
      )}
    </div>
  );
};
