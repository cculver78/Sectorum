import React, { useState, useEffect } from 'react';
import { useCasinoStore } from '../../../stores/useCasinoStore';
import { SectorumButton } from '../../../components/ui/SectorumButton';

const CARD_NAMES: Record<number, string> = {
  1: 'VOID', 11: 'WARDEN', 12: 'SENTINEL', 13: 'COMMANDER',
};

function cardName(v: number): string {
  return CARD_NAMES[v] || String(v);
}

const MULTIPLIERS = [0, 1.5, 2, 3, 4, 6, 8, 10];

/**
 * Korva's Vault — higher/lower card game.
 * Parses server responses to show card, streak, pot. Cash out or forfeit.
 */
export const KorvasVaultGame: React.FC = () => {
  const sendCommand = useCasinoStore(s => s.sendCommand);
  const settleGame = useCasinoStore(s => s.settleGame);
  const gameData = useCasinoStore(s => s.gameData);
  const loading = useCasinoStore(s => s.loading);
  const error = useCasinoStore(s => s.error);
  const phase = useCasinoStore(s => s.phase);

  const [currentCard, setCurrentCard] = useState(0);
  const [streak, setStreak] = useState(0);
  const [pot, setPot] = useState(0);
  const [gameOver, setGameOver] = useState(false);
  const [resultText, setResultText] = useState('');
  const [showHelp, setShowHelp] = useState(false);
  const [previousCard, setPreviousCard] = useState<number | null>(null);
  const [settling, setSettling] = useState(false);

  // Parse initial state from gameData
  useEffect(() => {
    if (!gameData) return;
    // Client-visible: V1|KORVA|phase|wager|currentCard|streakCount|pot
    const parts = gameData.split('|');
    if (parts.length >= 7 && parts[1] === 'KORVA') {
      setCurrentCard(parseInt(parts[4]) || 0);
      setStreak(parseInt(parts[5]) || 0);
      setPot(parseInt(parts[6]) || 0);
      if (parts[2] === 'GAME_OVER') {
        setGameOver(true);
      }
    }
  }, [gameData]);

  const handleChoice = async (choice: 'HIGHER' | 'LOWER') => {
    const result = await sendCommand(choice);
    if (!result) return;

    const parts = result.split('|');
    if (parts[0] === 'CORRECT') {
      const newCard = parseInt(parts[1]) || 0;
      const newStreak = parseInt(parts[2]) || 0;
      const newPot = parseInt(parts[3]) || 0;
      setPreviousCard(currentCard);
      setCurrentCard(newCard);
      setStreak(newStreak);
      setPot(newPot);
      setResultText(`CORRECT! Streak: ${newStreak} — Pot: $${newPot.toLocaleString()}`);
    } else if (parts[0] === 'WRONG' || parts[0] === 'TIE') {
      setSettling(true);
      const newCard = parseInt(parts[1]) || 0;
      setPreviousCard(currentCard);
      setCurrentCard(newCard);
      setResultText(
        parts[0] === 'TIE'
          ? 'TIE! The Vault always wins ties.'
          : 'WRONG! The Vault claims your wager.',
      );
      // Let the player see the card and result text before the game-over overlay
      await new Promise(r => setTimeout(r, 2500));
      setGameOver(true);
      await settleGame(0);
    } else if (parts[0] === 'CASHOUT') {
      const payout = parseInt(parts[1]) || 0;
      setSettling(true);
      setResultText(`AUTO CASH OUT! Won $${payout.toLocaleString()}`);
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
      const payout = parseInt(parts[1]) || 0;
      setGameOver(true);
      setResultText(`Cashed out! Won $${payout.toLocaleString()}`);
      await settleGame(payout);
    }
  };

  const handleForfeit = async () => {
    const result = await sendCommand('FORFEIT');
    if (!result) return;
    setGameOver(true);
    setResultText('Forfeited. Wager lost.');
    await settleGame(0);
  };

  const multIdx = Math.min(streak, MULTIPLIERS.length - 1);
  const currentMultiplier = MULTIPLIERS[multIdx];

  const isLossText = resultText.includes('WRONG') || resultText.includes('TIE') || resultText.includes('Forfeit');

  return (
    <div className="casino-game korva-game">
      {/* Streak bar */}
      <div className="korva-streak-bar">
        {MULTIPLIERS.slice(1).map((m, i) => (
          <div
            key={i}
            className={`korva-streak-segment ${i + 1 <= streak ? 'korva-streak-active' : ''}`}
          >
            <span className="korva-streak-num">{m}x</span>
          </div>
        ))}
      </div>

      {/* Card display */}
      <div className="korva-card-area">
        {previousCard !== null && previousCard > 0 && (
          <div className="korva-card-wrap">
            <span className="korva-card-label">PREVIOUS</span>
            <div className="korva-card korva-card-prev">
              <span className="korva-card-value">{cardName(previousCard)}</span>
              <span className="korva-card-sub">({previousCard})</span>
            </div>
          </div>
        )}

        <div className="korva-card-wrap">
          <span className="korva-card-label">{previousCard !== null ? 'CURRENT' : 'VAULT CARD'}</span>
          <div className={`korva-card ${gameOver ? 'korva-card-over' : 'korva-card-current'}`}>
            <span className="korva-card-value">{currentCard > 0 ? cardName(currentCard) : '?'}</span>
            {currentCard > 0 && (
              <span className="korva-card-sub">({currentCard})</span>
            )}
          </div>
        </div>
      </div>

      {/* Status text */}
      {resultText && (
        <p className={`casino-status-text ${isLossText ? 'casino-status-loss' : 'casino-status-win'}`}>
          {resultText}
        </p>
      )}

      {pot > 0 && !gameOver && (
        <p className="casino-pot-display">
          Running Pot: ${pot.toLocaleString()} ({currentMultiplier}x)
        </p>
      )}

      {error && <p className="casino-error">{error}</p>}

      {/* Action buttons */}
      {phase !== 'result' && (
        <div className="casino-action-buttons">
          <SectorumButton
            size="sm"
            variant="primary"
            onClick={() => handleChoice('HIGHER')}
            disabled={loading || settling}
          >
            ▲ HIGHER
          </SectorumButton>
          <SectorumButton
            size="sm"
            variant="primary"
            onClick={() => handleChoice('LOWER')}
            disabled={loading || settling}
          >
            ▼ LOWER
          </SectorumButton>
          {streak > 0 && (
            <SectorumButton size="sm" variant="secondary" onClick={handleCashOut} disabled={loading || settling}>
              💰 CASH OUT (${pot.toLocaleString()})
            </SectorumButton>
          )}
          <SectorumButton size="sm" variant="quiet" onClick={handleForfeit} disabled={loading || settling}>
            FORFEIT
          </SectorumButton>
        </div>
      )}

      {/* Help toggle */}
      <button className="casino-help-toggle" onClick={() => setShowHelp(!showHelp)}>
        {showHelp ? 'HIDE RULES' : 'HOW TO PLAY'}
      </button>
      {showHelp && (
        <div className="casino-help-box">
          <p>Guess if the next card (1–13) will be higher or lower.</p>
          <p>Equal cards count as a <strong>loss</strong>.</p>
          <p>Build streaks for higher multipliers (up to 10x).</p>
          <p>Cash out at any time to keep your running pot.</p>
        </div>
      )}
    </div>
  );
};
