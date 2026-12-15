import React, { useEffect } from 'react';
import { isEmptyZetronaAwaitingBets, useCasinoStore, CASINO_GAMES } from '../../stores/useCasinoStore';
import { usePlayerStore } from '../../state/stores';
import { SectorumModal } from '../../components/ui';
import { CasinoGameSelector } from './CasinoGameSelector';
import { CasinoWagerPanel } from './CasinoWagerPanel';
import { CasinoResultModal } from './CasinoResultModal';
import { KorvasVaultGame } from './games/KorvasVaultGame';
import { ZygonsGambitGame } from './games/ZygonsGambitGame';
import { DriftRacerGame } from './games/DriftRacerGame';
import { BlorkFlorkScimitarsGame } from './games/BlorkFlorkScimitarsGame';
import { ZetronaWheelGame } from './games/ZetronaWheelGame';
import { ProcyonGame } from './games/ProcyonGame';
import { currentShipFor } from '../../models';

export interface CasinoViewProps {
  onGoToBank: () => void;
}

export const CasinoView: React.FC<CasinoViewProps> = ({ onGoToBank }) => {
  const phase = useCasinoStore(s => s.phase);
  const activeGame = useCasinoStore(s => s.activeGame);
  const player = usePlayerStore(s => s.player);
  const abandoningEmptyZetronaRef = React.useRef(false);

  // Restore an active game whenever the authoritative player payload arrives.
  // The store guard prevents normal player refreshes from resetting a game
  // that is already being played in this view.
  useEffect(() => {
    if (player?.activeCasinoGame && player.casinoGameData) {
      const casinoState = useCasinoStore.getState();
      const activeGame = player.activeCasinoGame.toLowerCase();

      // Zetrona creates its server session before the first bet. An untouched
      // session is not a game to resume, and older React sessions may have
      // left one behind when QUIT only cleared local state.
      if (
        activeGame === 'zetronawheel'
        && isEmptyZetronaAwaitingBets(player.casinoGameData)
        && (casinoState.activeGame !== activeGame || casinoState.phase === 'selector')
      ) {
        if (!abandoningEmptyZetronaRef.current) {
          abandoningEmptyZetronaRef.current = true;
          void casinoState.abandonActiveGame().finally(() => {
            abandoningEmptyZetronaRef.current = false;
          });
        }
        return;
      }

      if (casinoState.activeGame !== activeGame || !casinoState.gameData) {
        casinoState.restoreFromPlayer(player);
      }
    }
  }, [player]);

  if (!player) return null;
  const ship = currentShipFor(player);
  if (!ship) return null;

  const renderGame = () => {
    switch (activeGame) {
      case 'korvasvault': return <KorvasVaultGame />;
      case 'zygonsgambit': return <ZygonsGambitGame />;
      case 'driftracer': return <DriftRacerGame />;
      case 'blorkflorkscimitars': return <BlorkFlorkScimitarsGame />;
      case 'zetronawheel': return <ZetronaWheelGame />;
      case 'procyon': return <ProcyonGame />;
      default: return null;
    }
  };

  const isGameActive = phase !== 'selector';
  const gameName = activeGame ? CASINO_GAMES.find(g => g.key === activeGame)?.name : 'Casino';

  return (
    <div className="casino-view">
      {/* Selector is always the base layer */}
      <CasinoGameSelector onGoToBank={onGoToBank} />

      <SectorumModal
        isOpen={isGameActive}
        onClose={() => {}} // Empty function: User MUST use in-game quit/cashout
        disableBackdropClose={true}
        title={gameName}
        maxWidth={activeGame === 'procyon' ? '1560px' : '1200px'}
        hideHeader={activeGame === 'procyon'}
      >
        {activeGame !== 'procyon' && (
          <div className="casino-header">
            <span className="casino-credits">
              CREDITS: ${ship.credits.toLocaleString()}
            </span>
            {player.outstandingLoanBalance > 0 && (
              <span className="casino-loans">
                LOANS: ${player.outstandingLoanBalance.toLocaleString()}
              </span>
            )}
          </div>
        )}

        {phase === 'wager' && activeGame && (
          <CasinoWagerPanel />
        )}

        {(phase === 'playing' || phase === 'result') && activeGame && renderGame()}

        {phase === 'result' && (
          <CasinoResultModal />
        )}
      </SectorumModal>
    </div>
  );
};
