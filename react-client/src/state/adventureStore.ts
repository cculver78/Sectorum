import { create } from 'zustand';
import { sectorumApi, SectorumApiError } from '../api/client';
import { ProtocolCodes } from '../api/protocolCodes';
import { TW_SEPARATOR } from '../api/protocol';
import { usePlayerStore, useSessionStore, useGalaxyStore } from './stores';
import { useNoticeStore } from './noticeStore';

/**
 * Adventure type display names — ported from Flutter constants.dart.
 */
export const ADVENTURE_TYPE_NAMES: Record<string, string> = {
  abandonedship: 'Abandoned Ship',
  abandonedport: 'Abandoned Port',
  alienartifact: 'Alien Artifact',
  blackhole: 'Black Hole',
  derelictresearchstation: 'Derelict Research Station',
  blackcloud: 'Black Cloud',
  stasispod: 'Stasis Pod',
  derelictship: 'Derelict Ship',
  derelictspacestation: 'Derelict Space Station',
  nebula: 'Nebula',
  navhaz: 'Nav Haz',
};

/**
 * Adventure type descriptions — ported from Flutter adventure_widget.dart.
 */
export const ADVENTURE_TYPE_DESCRIPTIONS: Record<string, string> = {
  blackhole: 'You have found a black hole! Who knows what secrets of the universe you might find by exploring closer!',
  stasispod: 'You find what appears to be a still functioning stasis pod floating in space. Who might be floating out here? And for how long?',
  nebula: 'A mysterious nebula stretches before you, its swirling colors hiding untold mysteries. What cosmic tales are woven within its gaseous veil?',
  blackcloud: 'You encounter a dense, enigmatic black cloud, shrouding unknown phenomena. What could be concealed in its dark embrace?',
  abandonedship: 'Drifting silently in the void, an abandoned ship beckons. Its hull may hold lost secrets or forgotten dangers.',
  derelictship: 'A derelict ship floats eerily in space. Its ghostly corridors whisper stories of the past. Dare you board and unveil its history?',
  abandonedport: 'An abandoned port looms in the silence of space. Once a bustling hub, what stories of commerce and conflict does it silently keep?',
  derelictport: 'You discover a derelict port, its structures battered by time and space. What tales of lost civilizations and ancient travelers might it reveal?',
  derelictresearchstation: 'A forsaken research station orbits a distant star. Its abandoned labs could hold groundbreaking scientific discoveries or untold dangers.',
  derelictspacestation: 'The remains of a derelict space station float before you. Its silent halls may offer valuable resources or hidden perils.',
  alienartifact: 'You stumble upon an enigmatic alien artifact, pulsating with unknown energy. Its origins and purpose are shrouded in mystery. Could it be a key to advanced knowledge or a gateway to unforeseen perils?',
  navhaz: 'You come across a vast debris field containing the scattered remains of once great interstellar vessels, or perhaps the final resting place of a once prosperous planet that has been destroyed by unknown forces. Did a great battle happen here?',
};

const NOTHING_MESSAGES = [
  'You looked high and low, but nada, zilch, zip!',
  'You searched far and wide, but all you got was a big fat zero!',
  'You dug deep and hard, but found nothing but dust and disappointment!',
  'You hunted everywhere, but the only thing you caught was frustration!',
];

function notifyAdventureFailure(adventureType: string): void {
  const title = (ADVENTURE_TYPE_NAMES[adventureType] ?? adventureType).toUpperCase();
  useNoticeStore.getState().addNotice({
    type: 'danger',
    title: 'EXPLORATION FAILED',
    message: `UNABLE TO EXPLORE ${title}. NO TURNS WERE CHARGED.`,
  });
}

export function formatVariableName(name: string): string {
  // Convert camelCase to Title Case with spaces (e.g. "crewScienceOfficer" → "Science Officer")
  return name
    .replace(/^crew/, '')
    .replace(/^item/, '')
    .replace(/^artifact/, '')
    .replace(/([A-Z])/g, ' $1')
    .trim()
    .replace(/^Artifact\s+/i, '')
    .replace(/^\w/, c => c.toUpperCase());
}

/**
 * Parse the server result string into a human-readable reward description.
 * This is presentation-only — no state mutation.
 */
export function parseAdventureRewardText(
  adventureType: string,
  rewardType: string,
  rewardData: string,
): string {
  const title = ADVENTURE_TYPE_NAMES[adventureType] ?? adventureType;

  switch (rewardType) {
    case 'warptoanewlocation':
      return 'Your ship has been warped to a random sector!';
    case 'credits':
      return `You searched the ${title} and found $${Number(rewardData).toLocaleString()} credits!`;
    case 'crew': {
      const parts = rewardData.split(TW_SEPARATOR);
      const crewRole = formatVariableName(parts[0] ?? '');
      const itemDetails = parts[2] ?? '';
      const detailParts = itemDetails.split('|');
      const crewName = detailParts[0] ?? 'Unknown';
      const crewDescription = detailParts[1] ?? '';
      let crewRace = detailParts[2] ?? 'Unknown';
      crewRace = crewRace.charAt(0).toUpperCase() + crewRace.slice(1);
      return `The stasis pod hisses open, revealing the silhouette of your newest crew member.\n\nWelcome aboard, ${crewName}, a distinguished ${crewRace} who will serve as your ${crewRole}.\n\n${crewDescription}`;
    }
    case 'artifact': {
      const parts = rewardData.split(TW_SEPARATOR);
      const itemDetails = parts[2] ?? '';
      const detailParts = itemDetails.split('|');
      const artifactName = (detailParts[0] ?? 'Unknown Artifact').replace(/^Artifact\s+/i, '');
      const artifactDescription = detailParts[1] ?? '';
      const artifactPower = detailParts[2] ?? '';
      const artifactPowerDescription = (detailParts[3] ?? '').replaceAll('_', ' ');
      return `With careful hands, you unearth:\n${artifactName}\n\n${artifactDescription}\n\n${artifactPower}\n\n${artifactPowerDescription}`;
    }
    case 'tradegood':
    case 'circuit': {
      const parts = rewardData.split(TW_SEPARATOR);
      const itemKey = parts[0] ?? '';
      const itemName = formatVariableName(itemKey);
      return `Exploring the ${title}, you stumbled upon:\n${itemName}!`;
    }
    case 'shipgoods': {
      const parts = rewardData.split(TW_SEPARATOR);
      const itemKey = parts[0] ?? '';
      const quantity = Number(parts[1] ?? 0);
      return `Exploring the ${title}, you stumbled upon:\n${quantity} ${itemKey}!`;
    }
    case 'stolen': {
      const parts = rewardData.split(TW_SEPARATOR);
      const itemKey = parts[0] ?? '';
      const quantity = Number(parts[1] ?? 0);
      const itemName = itemKey.startsWith('item')
        ? formatVariableName(itemKey) + '(s)'
        : itemKey;
      return `While you were out exploring, your ship was ransacked by pirates lying in wait!\n\nThey stole: ${quantity} ${itemName}!`;
    }
    case 'nothing': {
      const idx = Math.floor(Math.random() * NOTHING_MESSAGES.length);
      return NOTHING_MESSAGES[idx];
    }
    default:
      return 'Exploration complete.';
  }
}

interface AdventureState {
  /** The adventure type being explored (e.g. 'blackhole', 'navhaz') */
  adventureType: string;
  /** 'start' = pre-acceptance, 'result' = showing reward */
  adventureContext: 'start' | 'result';
  /** The reward type returned by the server (for presentation logic) */
  rewardType: string;
  /** The raw reward data string from the server */
  rewardData: string;
  /** Human-readable result text */
  resultText: string;
  /** True while the adventure command is in flight */
  inProgress: boolean;
  /** Nav haz sector numbers explored this session (client-side only, not persisted) */
  navHazExploredSession: Set<number>;

  openAdventure: (type: string) => void;
  startAdventure: () => Promise<boolean>;
  close: () => void;
  isNavHazExploredThisSession: (sectorNumber: number) => boolean;
  reset: () => void;
}

export const useAdventureStore = create<AdventureState>((set, get) => ({
  adventureType: '',
  adventureContext: 'start',
  rewardType: '',
  rewardData: '',
  resultText: '',
  inProgress: false,
  navHazExploredSession: new Set(),

  openAdventure(type: string) {
    set({
      adventureType: type,
      adventureContext: 'start',
      rewardType: '',
      rewardData: '',
      resultText: '',
      inProgress: false,
    });
  },

  async startAdventure() {
    if (get().inProgress || get().adventureContext !== 'start' || !get().adventureType) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;
    if (!session.sessionGuid || !galaxyId || !player) return false;

    const ship = player.ships[String(player.currentShipID)];
    if (!ship) return false;

    const { adventureType } = get();
    const isNavHaz = adventureType === 'navhaz';
    const sectorNumber = player.currentSectorNumber;

    set({ inProgress: true });
    try {
      const result = await sectorumApi.adventure.goOnAdventure(
        galaxyId,
        ship.shipID,
        sectorNumber,
        isNavHaz,
        session.sessionGuid,
      );

      if (result === '0' || result === ProtocolCodes.FAILURE) {
        set({ inProgress: false });
        notifyAdventureFailure(adventureType);
        return false;
      }

      // Parse reward for presentation only
      const sepIdx = result.indexOf(TW_SEPARATOR);
      const rewardType = sepIdx >= 0 ? result.substring(0, sepIdx) : result;
      const rewardData = sepIdx >= 0 ? result.substring(sepIdx + TW_SEPARATOR.length) : '';
      const resultText = parseAdventureRewardText(adventureType, rewardType, rewardData);

      // Track navhaz exploration in session (not persisted)
      if (isNavHaz) {
        const newSet = new Set(get().navHazExploredSession);
        newSet.add(sectorNumber);
        set({ navHazExploredSession: newSet });
      }

      // The server has already confirmed the fixed adventure cost. Reflect that
      // result immediately, then let the authoritative reload reconcile the rest
      // of the player and sector state.
      usePlayerStore.setState((state) => {
        const currentPlayer = state.player;
        if (!currentPlayer || currentPlayer.playerID !== player.playerID) return state;
        return {
          player: {
            ...currentPlayer,
            turnsLeft: Math.max(0, currentPlayer.turnsLeft - 50),
            experience: currentPlayer.experience + 100,
          },
        };
      });

      set({
        adventureContext: 'result',
        rewardType,
        rewardData,
        resultText,
        inProgress: false,
      });

      // Authoritative reload reconciles the optimistic turn/XP display and
      // refreshes the current sector so NavHaz/adventure markers change now.
      await usePlayerStore.getState().load(galaxyId);

      return true;
    } catch (err) {
      if (err instanceof SectorumApiError && err.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      } else {
        notifyAdventureFailure(adventureType);
      }
      set({ inProgress: false });
      return false;
    }
  },

  close() {
    set({
      adventureType: '',
      adventureContext: 'start',
      rewardType: '',
      rewardData: '',
      resultText: '',
      inProgress: false,
    });
  },

  isNavHazExploredThisSession(sectorNumber: number) {
    return get().navHazExploredSession.has(sectorNumber);
  },

  reset() {
    set({
      adventureType: '',
      adventureContext: 'start',
      rewardType: '',
      rewardData: '',
      resultText: '',
      inProgress: false,
      navHazExploredSession: new Set(),
    });
  },
}));
