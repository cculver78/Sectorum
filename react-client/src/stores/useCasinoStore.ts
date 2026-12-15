import { create } from 'zustand';
import { SectorumApiError, sectorumApi } from '../api/client';
import { usePlayerStore, useSessionStore, useGalaxyStore } from '../state/stores';
import { ProtocolCodes } from '../api/protocolCodes';
import { currentShipFor, type Player } from '../models';
import { createPracticeProcyonState } from '../features/casino/games/procyonPractice';

/** All casino game keys supported by the server */
export type CasinoGameKey =
  | 'korvasvault'
  | 'zygonsgambit'
  | 'driftracer'
  | 'blorkflorkscimitars'
  | 'zetronawheel'
  | 'procyon';

export type CasinoPhase =
  | 'selector'    // choosing a game
  | 'wager'       // entering wager amount
  | 'playing'     // game in progress
  | 'result';     // game over, showing result

export interface CasinoGameMeta {
  key: CasinoGameKey;
  name: string;
  description: string;
  skipWager: boolean; // true for Zetrona (bypasses wager panel)
  practiceOnly?: boolean;
}

export const CASINO_GAMES: CasinoGameMeta[] = [
  { key: 'korvasvault', name: "Korva's Vault", description: 'Higher or lower? Build streaks up to 10x.', skipWager: false },
  { key: 'zygonsgambit', name: "Zygon's Gambit", description: 'Navigate the minefield. 5 mines, 20 multipliers.', skipWager: false },
  { key: 'driftracer', name: 'Drift Racer', description: 'Pick a ship, place your bet, watch the race.', skipWager: false },
  { key: 'blorkflorkscimitars', name: 'Blork Flork Scimitars', description: 'Blork beats Scimitars. Scimitars beats Flork. Classic.', skipWager: false },
  { key: 'zetronawheel', name: 'Zetrona Wheel', description: 'Place bets on segments, spin the wheel.', skipWager: true },
  { key: 'procyon', name: 'Procyon', description: 'Practice-only head-to-head card battles.', skipWager: false, practiceOnly: true },
];

/** Returns true for an untouched Zetrona session that has no bets to resume. */
export function isEmptyZetronaAwaitingBets(gameData: string): boolean {
  const parts = gameData.split('|');
  if (parts.length < 4 || parts[0] !== 'V1' || parts[1] !== 'ZETRONA' || parts[2] !== 'AWAITING_BETS') {
    return false;
  }

  // Server payloads normally hide the outcome and put bets in parts[3].
  // Accept the full server form too so stale sessions can still be cleared
  // if an older player serializer exposed the hidden outcome.
  const bets = (parts.length >= 5 ? parts[4] : parts[3]).split(',');
  return bets.length === 7 && bets.every(value => value.trim() !== '' && Number(value) === 0);
}

export interface CasinoState {
  phase: CasinoPhase;
  activeGame: CasinoGameKey | null;
  gameData: string;   // client-visible state from server
  wager: number;
  practiceMode: boolean;
  lastResult: { creditsWon: number; game: CasinoGameKey; outcome: string; customText?: string } | null;
  loading: boolean;
  error: string | null;

  selectGame: (game: CasinoGameKey) => void;
  startGame: (wager: number) => Promise<string | null>;
  startPractice: () => void;
  sendCommand: (arg1: string, ...rest: string[]) => Promise<string | null>;
  settleGame: (creditsWon: number, customText?: string) => Promise<boolean>;
  abandonActiveGame: () => Promise<boolean>;
  quitToSelector: () => void;
  restoreFromPlayer: (player: Player) => void;
  reset: () => void;
}

export const useCasinoStore = create<CasinoState>((set, get) => ({
  phase: 'selector',
  activeGame: null,
  gameData: '',
  wager: 0,
  practiceMode: false,
  lastResult: null,
  loading: false,
  error: null,

  selectGame: (game: CasinoGameKey) => {
    const meta = CASINO_GAMES.find(g => g.key === game);
    if (meta?.practiceOnly) {
      set({ activeGame: game, phase: 'wager', wager: 0, practiceMode: false, error: null, lastResult: null });
      get().startPractice();
    } else if (meta?.skipWager) {
      // Zetrona bypasses wager panel — start with wager 0 directly
      set({ activeGame: game, phase: 'playing', wager: 0, practiceMode: false, error: null, lastResult: null });
      // Fire startGame(0) in background
      void get().startGame(0);
    } else {
      set({ activeGame: game, phase: 'wager', wager: 0, practiceMode: false, error: null, lastResult: null });
    }
  },

  startGame: async (wager: number) => {
    const { activeGame } = get();
    if (!activeGame) return null;
    if (activeGame === 'procyon') {
      get().startPractice();
      return null;
    }

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    if (!galaxyId) return null;

    // A previous React build could leave an untouched Zetrona session on the
    // server. Clear that harmless zero-bet session before trying to start a
    // new one, including when the cleanup request raced CASINO entry.
    const player = usePlayerStore.getState().player;
    if (
      activeGame === 'zetronawheel'
      && player?.activeCasinoGame?.toLowerCase() === activeGame
      && isEmptyZetronaAwaitingBets(player.casinoGameData)
    ) {
      const cleared = await get().abandonActiveGame();
      if (!cleared) {
        set({
          phase: 'selector',
          activeGame: null,
          gameData: '',
          wager: 0,
          loading: false,
          error: 'Unable to clear the previous Zetrona session.',
        });
        return null;
      }
      // abandonActiveGame resets the local casino state; restore the game
      // selection before continuing with the new start request.
      set({ activeGame, phase: 'playing', wager: 0, practiceMode: false, error: null });
    }

    set({ loading: true, practiceMode: false, error: null });
    try {
      const result = await sectorumApi.casino.startGame(
        galaxyId,
        activeGame,
        wager,
        session.sessionGuid,
      );

      if (result === ProtocolCodes.FAILURE) {
        set({
          phase: 'selector',
          activeGame: null,
          gameData: '',
          wager: 0,
          loading: false,
          error: 'Failed to start game.',
        });
        return null;
      }

      set({ phase: 'playing', wager, gameData: result, loading: false });
      // Reload player to reflect credit deduction
      await usePlayerStore.getState().load(galaxyId);
      return result;
    } catch (e: any) {
      set({ loading: false, error: e.message || 'Network error' });
      return null;
    }
  },

  startPractice: () => {
    const { activeGame } = get();
    if (activeGame !== 'procyon') return;

    set({
      phase: 'playing',
      gameData: JSON.stringify(createPracticeProcyonState()),
      wager: 0,
      practiceMode: true,
      lastResult: null,
      loading: false,
      error: null,
    });
  },

  sendCommand: async (arg1: string, ...rest: string[]) => {
    const { activeGame, practiceMode } = get();
    if (!activeGame || practiceMode) return null;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;
    if (!galaxyId || !player) return null;

    const ship = player.ships[String(player.currentShipID)];
    if (!ship) return null;

    set({ loading: true, error: null });
    try {
      const result = await sectorumApi.casino.sendCommand(
        galaxyId,
        ship.shipID,
        ship.currentSectorNumber,
        activeGame,
        [arg1, ...rest],
        session.sessionGuid,
      );

      if (result === ProtocolCodes.FAILURE) {
        set({ loading: false, error: 'Command failed.' });
        return null;
      }

      if (result === ProtocolCodes.STALE) {
        await usePlayerStore.getState().load(galaxyId);
        const refreshedPlayer = usePlayerStore.getState().player;
        if (refreshedPlayer?.activeCasinoGame?.toLowerCase() === activeGame && refreshedPlayer.casinoGameData) {
          set({
            gameData: refreshedPlayer.casinoGameData,
            phase: 'playing',
            loading: false,
            error: 'Game state refreshed. Please retry your move.',
          });
        } else {
          set({ loading: false, error: 'This casino game is no longer active.' });
        }
        return result;
      }

      if (result === ProtocolCodes.IDEMPOTENCY_CONFLICT || result === ProtocolCodes.INVALID_REQUEST_ID) {
        set({ loading: false, error: 'The game command could not be accepted.' });
        return null;
      }

      set({
        loading: false,
        ...(activeGame === 'procyon' ? { gameData: result, phase: 'playing' as const } : {}),
      });
      // Reload player to reflect any credit changes (e.g. Zetrona BET)
      await usePlayerStore.getState().load(galaxyId);
      return result;
    } catch (e: any) {
      set({ loading: false, error: e.message || 'Network error' });
      return null;
    }
  },

  settleGame: async (creditsWon: number, customText?: string) => {
    const { activeGame, practiceMode } = get();
    if (!activeGame || practiceMode) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;
    if (!galaxyId || !player) return false;

    const ship = player.ships[String(player.currentShipID)];
    if (!ship) return false;

    set({ loading: true, error: null });
    try {
      const result = await sectorumApi.casino.endGame(
        galaxyId,
        ship.shipID,
        activeGame,
        creditsWon,
        session.sessionGuid,
      );

      if (result !== ProtocolCodes.SUCCESS) {
        // Recover gracefully if already cleared by a duplicate or lost request.
        await usePlayerStore.getState().load(galaxyId);
        const updatedPlayer = usePlayerStore.getState().player;
        if (!updatedPlayer || updatedPlayer.activeCasinoGame?.toLowerCase() !== activeGame) {
          set({
            phase: 'selector',
            activeGame: null,
            gameData: '',
            wager: 0,
            lastResult: null,
            error: null,
            loading: false,
          });
          return false;
        }
        set({ loading: false, error: 'Settlement failed.' });
        return false;
      }

      // Determine outcome for display
      const { wager } = get();
      let outcome: string;
      if (creditsWon === 0) {
        outcome = 'loss';
      } else if (creditsWon === wager) {
        outcome = 'tie';
      } else {
        outcome = 'win';
      }

      // Reload player to reflect credit changes
      await usePlayerStore.getState().load(galaxyId);

      set({
        phase: 'result',
        loading: false,
        lastResult: { creditsWon, game: activeGame, outcome, customText },
      });
      return true;
    } catch (e: any) {
      // A timeout can occur after the server commits the settlement. Refresh
      // player state before deciding whether the game is still active.
      try {
        await usePlayerStore.getState().load(galaxyId);
        const updatedPlayer = usePlayerStore.getState().player;
        if (!updatedPlayer || updatedPlayer.activeCasinoGame?.toLowerCase() !== activeGame) {
          set({
            phase: 'selector',
            activeGame: null,
            gameData: '',
            wager: 0,
            lastResult: null,
            error: null,
            loading: false,
          });
          return false;
        }
      } catch {
        // Preserve the original network error below if the refresh also fails.
      }
      set({ loading: false, error: e.message || 'Network error' });
      return false;
    }
  },

  abandonActiveGame: async () => {
    const player = usePlayerStore.getState().player;
    const activeGame = player?.activeCasinoGame?.toLowerCase();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId || player?.galaxyID;
    const sessionGuid = useSessionStore.getState().sessionGuid;
    const ship = player ? currentShipFor(player) : null;

    if (!player || !activeGame || !galaxyId || !ship) return false;

    set({ loading: true, error: null });
    try {
      const result = await sectorumApi.casino.endGame(
        galaxyId,
        ship.shipID,
        activeGame,
        0,
        sessionGuid,
      );

      if (result !== ProtocolCodes.SUCCESS) {
        set({ loading: false, error: 'Unable to leave the casino game.' });
        return false;
      }

      set({
        phase: 'selector',
        activeGame: null,
        gameData: '',
        wager: 0,
        practiceMode: false,
        lastResult: null,
        loading: false,
        error: null,
      });

      // Keep the player payload in sync so reopening the casino does not
      // restore the game that was just abandoned.
      await usePlayerStore.getState().load(galaxyId);
      return true;
    } catch (e: any) {
      if (e instanceof SectorumApiError && e.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ loading: false, error: e.message || 'Network error' });
      return false;
    }
  },

  quitToSelector: () => {
    set({
      phase: 'selector',
      activeGame: null,
      gameData: '',
      wager: 0,
      practiceMode: false,
      lastResult: null,
      error: null,
    });
  },

  restoreFromPlayer: (player: Player) => {
    if (player.activeCasinoGame && player.casinoGameData) {
      const parsedGame = player.activeCasinoGame.toLowerCase();
      const isValidGame = parsedGame !== 'none' && CASINO_GAMES.some(g => g.key === parsedGame);

      if (isValidGame) {
        let restoredWager = 0;
        if (parsedGame === 'procyon') {
          try {
            const restoredState = JSON.parse(player.casinoGameData) as { Wager?: unknown };
            if (typeof restoredState.Wager === 'number' && Number.isFinite(restoredState.Wager)) {
              restoredWager = restoredState.Wager;
            }
          } catch {
            // The game component will show its normal invalid-state handling.
          }
        }

        set({
          phase: 'playing',
          activeGame: parsedGame as CasinoGameKey,
          gameData: player.casinoGameData,
          wager: restoredWager,
          practiceMode: false,
          error: null,
          lastResult: null,
        });
      }
    }
  },

  reset: () => set({
    phase: 'selector',
    activeGame: null,
    gameData: '',
    wager: 0,
    practiceMode: false,
    lastResult: null,
    loading: false,
    error: null,
  }),
}));
