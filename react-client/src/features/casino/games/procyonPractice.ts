export interface ProcyonCard {
  InstanceId: number;
  Type: number;
  Value: number;
  Owner: number;
  ValidTargets: number[];
}

interface PracticeProcyonData {
  PlayerDeck: ProcyonCard[];
  HouseDeck: ProcyonCard[];
  HouseHand: ProcyonCard[];
}

export interface ProcyonState {
  Phase: string;
  Revision: number;
  Wager: number;
  Payout: number;
  PlayerTurn: number;
  CommanderOwner: number;
  SupernovasPlayed: number;
  PlayerHand: ProcyonCard[];
  PlayerScorePile: ProcyonCard[];
  PlayerDeckCount: number;
  HouseScorePile: ProcyonCard[];
  HouseHandCount: number;
  HouseDeckCount: number;
  BoardStacks: Record<string, ProcyonCard[]>;
  PracticeData?: PracticeProcyonData;
}

const HOLDING_STACK = -99;
const STACK_IDS = [1, 2, 3, 4, 5, 6, 7, 8, 9, HOLDING_STACK];
const HOUSE_EDGE_ROLL_THRESHOLD = 7;
const HOUSE_EDGE_SCORE_PENALTY = -6;
const CARD_DISTRIBUTION = [
  11, 11, 11, 11, 12,
  21, 21, 22, 22, 23, 23, 24,
  31, 31, 32, 32,
  42, 43, 43, 44,
  51, 51, 51, 51, 52, 52,
  61, 62, 63,
  71, 71, 71, 71, 71, 71, 72, 72, 72, 73,
  82, 82, 82, 82, 82,
  90, 90, 90, 90, 90, 90,
];

type RandomSource = () => number;

const createEmptyStacks = (): Record<string, ProcyonCard[]> =>
  Object.fromEntries(STACK_IDS.map(stackId => [String(stackId), []]));

const scoreCards = (cards: ProcyonCard[]) => cards.reduce((sum, card) => sum + card.Value, 0);
const stackCount = (state: ProcyonState, stackId: number) => state.BoardStacks[String(stackId)]?.length ?? 0;
const stackPoints = (state: ProcyonState, stackId: number) => scoreCards(state.BoardStacks[String(stackId)] ?? []);
const hasCardType = (cards: ProcyonCard[], type: number) => cards.some(card => card.Type === type);
const randomIndex = (length: number, random: RandomSource) => Math.min(length - 1, Math.floor(random() * length));

function generateDeck(owner: number, random: RandomSource): ProcyonCard[] {
  const encodedCards = [...CARD_DISTRIBUTION];
  for (let index = encodedCards.length - 1; index > 0; index--) {
    const swapIndex = Math.min(index, Math.floor(random() * (index + 1)));
    [encodedCards[index], encodedCards[swapIndex]] = [encodedCards[swapIndex], encodedCards[index]];
  }

  const idBase = owner === 1 ? 10000 : 20000;
  return encodedCards.map((encodedCard, index) => ({
    InstanceId: idBase + index,
    Type: Math.floor(encodedCard / 10),
    Value: encodedCard % 10,
    Owner: owner,
    ValidTargets: [],
  }));
}

function drawCard(deck: ProcyonCard[], hand: ProcyonCard[]) {
  const card = deck.shift();
  if (card) hand.push(card);
}

function getValidTargets(cardType: number, boardStacks: Record<string, ProcyonCard[]>): number[] {
  const ownStackCount = boardStacks[String(cardType)]?.length ?? 0;
  const targets: number[] = [];
  const addTargetIfPresent = (stackId: number) => {
    if ((boardStacks[String(stackId)]?.length ?? 0) > 0) targets.push(stackId);
  };

  if (cardType === 1 && ownStackCount === 1) {
    addTargetIfPresent(3);
    addTargetIfPresent(6);
  } else if (cardType === 3) {
    addTargetIfPresent(2);
    addTargetIfPresent(8);
  } else if (cardType === 4) {
    addTargetIfPresent(2);
  } else if (cardType === 5 && ownStackCount === 2) {
    addTargetIfPresent(4);
  } else if (cardType === 6) {
    addTargetIfPresent(3);
  }

  return targets.length > 0 ? targets : [0];
}

function refreshClientFields(state: ProcyonState) {
  const practice = state.PracticeData;
  if (!practice) return;

  state.PlayerDeckCount = practice.PlayerDeck.length;
  state.HouseDeckCount = practice.HouseDeck.length;
  state.HouseHandCount = practice.HouseHand.length;
  state.Payout = 0;
  state.PlayerHand = state.PlayerHand.map(card => ({
    ...card,
    ValidTargets: state.Phase === 'PLAYING' && state.PlayerTurn === 2
      ? getValidTargets(card.Type, state.BoardStacks)
      : [],
  }));
}

function cloneState(state: ProcyonState): ProcyonState {
  const cloneCard = (card: ProcyonCard) => ({ ...card, ValidTargets: [...card.ValidTargets] });
  return {
    ...state,
    PlayerHand: state.PlayerHand.map(cloneCard),
    PlayerScorePile: state.PlayerScorePile.map(cloneCard),
    HouseScorePile: state.HouseScorePile.map(cloneCard),
    BoardStacks: Object.fromEntries(
      Object.entries(state.BoardStacks).map(([stackId, cards]) => [stackId, cards.map(cloneCard)]),
    ),
    PracticeData: state.PracticeData ? {
      PlayerDeck: state.PracticeData.PlayerDeck.map(cloneCard),
      HouseDeck: state.PracticeData.HouseDeck.map(cloneCard),
      HouseHand: state.PracticeData.HouseHand.map(cloneCard),
    } : undefined,
  };
}

/** Returns the local board state immediately after a card reaches its array. */
export function createPracticeProcyonPlayPreview(
  state: ProcyonState,
  cardId: number,
  targetId: number,
): ProcyonState {
  const cardIndex = state.PlayerHand.findIndex(card => card.InstanceId === cardId);
  const card = state.PlayerHand[cardIndex];
  if (!card || !card.ValidTargets.includes(targetId)) return state;

  const preview = cloneState(state);
  const [playedCard] = preview.PlayerHand.splice(cardIndex, 1);
  preview.BoardStacks[String(playedCard.Type)].unshift({ ...playedCard, ValidTargets: [] });
  return preview;
}

function captureStack(state: ProcyonState, stackId: number, destination: ProcyonCard[]) {
  const source = state.BoardStacks[String(stackId)];
  if (!source?.length) return;
  destination.push(...source);
  state.BoardStacks[String(stackId)] = [];
}

function transferCommander(state: ProcyonState, newOwner: number, random: RandomSource) {
  const practice = state.PracticeData;
  if (!practice) return;

  const oldOwner = state.CommanderOwner;
  const ownerChanged = oldOwner !== newOwner;
  state.CommanderOwner = newOwner;

  if (oldOwner !== 0 && ownerChanged) {
    const oldHand = oldOwner === 1 ? practice.HouseHand : state.PlayerHand;
    if (oldHand.length > 0) oldHand.splice(randomIndex(oldHand.length, random), 1);
  }
  if (ownerChanged) {
    drawCard(
      newOwner === 1 ? practice.HouseDeck : practice.PlayerDeck,
      newOwner === 1 ? practice.HouseHand : state.PlayerHand,
    );
  }
}

function applyMove(state: ProcyonState, card: ProcyonCard, targetId: number, ownerId: number, random: RandomSource) {
  const practice = state.PracticeData;
  if (!practice) return;

  const scorePile = ownerId === 1 ? state.HouseScorePile : state.PlayerScorePile;
  const ownStack = state.BoardStacks[String(card.Type)];
  ownStack.unshift({ ...card, ValidTargets: [] });

  if (targetId !== 0) captureStack(state, targetId, scorePile);
  if (card.Type === 8 || targetId === 8) transferCommander(state, ownerId, random);

  if (card.Type === 1 && ownStack.length >= 2) {
    captureStack(state, 1, state.BoardStacks[String(HOLDING_STACK)]);
  } else if (card.Type === 5 && ownStack.length >= 3) {
    captureStack(state, 5, state.BoardStacks[String(HOLDING_STACK)]);
  } else if (card.Type === 7 && ownStack.length >= 4) {
    captureStack(state, 7, scorePile);
  } else if (card.Type === 9) {
    state.SupernovasPlayed++;
    if (state.SupernovasPlayed % 3 === 0) {
      captureStack(state, HOLDING_STACK, scorePile);
      captureStack(state, 9, scorePile);
    }
    if (state.SupernovasPlayed >= 9) {
      state.Phase = 'GAME_OVER';
      return;
    }
  }

  const hand = ownerId === 1 ? practice.HouseHand : state.PlayerHand;
  const deck = ownerId === 1 ? practice.HouseDeck : practice.PlayerDeck;
  drawCard(deck, hand);
  if (hand.length === 0) state.Phase = 'GAME_OVER';
}

function counterAwareBonus(state: ProcyonState, baseScore: number, counterType: number, houseBonus: number, random: RandomSource) {
  const houseHand = state.PracticeData?.HouseHand ?? [];
  if (hasCardType(state.PlayerHand, counterType)) {
    return random() * 10 < HOUSE_EDGE_ROLL_THRESHOLD
      ? baseScore + HOUSE_EDGE_SCORE_PENALTY
      : baseScore;
  }
  return hasCardType(houseHand, counterType) ? baseScore + houseBonus : baseScore;
}

function scoreSecondSupernova(
  holdingPoints: number,
  collectedSupernovas: number,
  houseWinning: boolean,
  houseWouldWinWithHolding: boolean,
  playerHasSupernova: boolean,
) {
  if (playerHasSupernova) return -2000;
  const setupValue = Math.floor(holdingPoints / 2) + 5;
  if (collectedSupernovas === 0) return setupValue;
  const favorableEndgame = houseWinning
    || houseWouldWinWithHolding
    || (holdingPoints > 5 && collectedSupernovas < 2);
  return setupValue + (favorableEndgame ? 999 : -999);
}

function evaluateHouseMove(state: ProcyonState, card: ProcyonCard, targetId: number, random: RandomSource) {
  const houseHand = state.PracticeData?.HouseHand ?? [];
  const houseWinning = scoreCards(state.HouseScorePile) >= scoreCards(state.PlayerScorePile);
  let score = 0;

  switch (card.Type) {
    case 1:
      score = targetId === 3 || targetId === 6
        ? stackPoints(state, targetId)
        : 1 + counterAwareBonus(state, 0, 1, 5, random);
      break;
    case 2:
      if (hasCardType(houseHand, 3) || hasCardType(houseHand, 4)) {
        score = card.Value + 2;
        if (hasCardType(state.PlayerHand, 3) || hasCardType(state.PlayerHand, 4)) {
          if (random() * 10 < HOUSE_EDGE_ROLL_THRESHOLD) score += HOUSE_EDGE_SCORE_PENALTY;
        } else score += 5;
      }
      break;
    case 3:
      if (targetId === 2) score = stackPoints(state, 2) + counterAwareBonus(state, 0, 6, 5, random);
      else if (targetId === 8) {
        score = stackPoints(state, 8) + (state.CommanderOwner === 2 ? 5 : 2);
        score += counterAwareBonus(state, 0, 6, 5, random);
      } else score = counterAwareBonus(state, 0, 6, 0, random);
      break;
    case 4:
      score = targetId === 2 ? stackPoints(state, 2) * 2 : 0;
      break;
    case 5:
      if (targetId === 4) score = Math.trunc(stackPoints(state, 4) * 1.5);
      else if (stackCount(state, 5) === 1) {
        if (hasCardType(state.PlayerHand, 5)) {
          score = random() * 10 < HOUSE_EDGE_ROLL_THRESHOLD ? HOUSE_EDGE_SCORE_PENALTY : 0;
        } else score = hasCardType(houseHand, 5) ? 5 : 2;
      } else score = 1;
      break;
    case 6:
      score = targetId === 3 ? stackPoints(state, 3) : 0;
      score += hasCardType(state.PlayerHand, 1)
        ? (random() * 10 < HOUSE_EDGE_ROLL_THRESHOLD ? HOUSE_EDGE_SCORE_PENALTY / 2 : 0)
        : 2;
      break;
    case 7:
      if (stackCount(state, 7) === 3) score = stackPoints(state, 7) + card.Value;
      else if (stackCount(state, 7) === 2) {
        score = hasCardType(houseHand, 7) ? stackPoints(state, 7) + card.Value : 0;
        score += counterAwareBonus(state, 0, 7, 5, random);
      } else score = 1;
      break;
    case 8:
      score = (hasCardType(houseHand, 3) ? stackPoints(state, 8) + 2 : 1)
        + counterAwareBonus(state, 0, 3, 5, random);
      break;
    case 9: {
      const holdingPoints = stackPoints(state, HOLDING_STACK);
      const houseWouldWinWithHolding = scoreCards(state.HouseScorePile) + holdingPoints >= scoreCards(state.PlayerScorePile);
      if (stackCount(state, 9) === 2) {
        score = holdingPoints + (state.SupernovasPlayed > 0
          ? (houseWinning || houseWouldWinWithHolding ? 999 : -999)
          : 0);
      } else if (stackCount(state, 9) === 1) {
        score = scoreSecondSupernova(
          holdingPoints,
          state.SupernovasPlayed,
          houseWinning,
          houseWouldWinWithHolding,
          hasCardType(state.PlayerHand, 9),
        );
      } else {
        score = (holdingPoints * 2)
          + (state.SupernovasPlayed > 0 ? (houseWinning ? state.SupernovasPlayed * 2 : state.SupernovasPlayed * -2) : 0);
      }
      break;
    }
  }
  return score;
}

function doHouseTurn(state: ProcyonState, random: RandomSource) {
  const houseHand = state.PracticeData?.HouseHand;
  if (state.Phase === 'GAME_OVER' || !houseHand) return;

  const moves = houseHand.flatMap(card =>
    getValidTargets(card.Type, state.BoardStacks).map(targetId => ({
      card,
      targetId,
      score: evaluateHouseMove(state, card, targetId, random),
    })),
  );
  if (moves.length === 0) {
    state.Phase = 'GAME_OVER';
    return;
  }

  const highestScore = Math.max(...moves.map(move => move.score));
  const bestMoves = moves.filter(move => move.score === highestScore);
  const selectedMove = bestMoves[randomIndex(bestMoves.length, random)];
  const cardIndex = houseHand.findIndex(card => card.InstanceId === selectedMove.card.InstanceId);
  const [card] = houseHand.splice(cardIndex, 1);
  applyMove(state, card, selectedMove.targetId, 1, random);
  if (state.Phase === 'PLAYING') state.PlayerTurn = 2;
}

/** Creates a complete local-only match. It never contacts the casino API or mutates credits. */
export function createPracticeProcyonState(random: RandomSource = Math.random): ProcyonState {
  const playerDeck = generateDeck(2, random);
  const houseDeck = generateDeck(1, random);
  const playerHand: ProcyonCard[] = [];
  const houseHand: ProcyonCard[] = [];
  for (let cardIndex = 0; cardIndex < 5; cardIndex++) {
    drawCard(houseDeck, houseHand);
    drawCard(playerDeck, playerHand);
  }

  const state: ProcyonState = {
    Phase: 'PLAYING',
    Revision: 1,
    Wager: 0,
    Payout: 0,
    PlayerTurn: 2,
    CommanderOwner: 0,
    SupernovasPlayed: 0,
    PlayerHand: playerHand,
    PlayerScorePile: [],
    PlayerDeckCount: playerDeck.length,
    HouseScorePile: [],
    HouseHandCount: houseHand.length,
    HouseDeckCount: houseDeck.length,
    BoardStacks: createEmptyStacks(),
    PracticeData: { PlayerDeck: playerDeck, HouseDeck: houseDeck, HouseHand: houseHand },
  };
  refreshClientFields(state);
  return state;
}

/** Applies one player move, one automatic House response, and both replacement draws. */
export function applyPracticeProcyonMove(
  state: ProcyonState,
  cardId: number,
  targetId: number,
  random: RandomSource = Math.random,
): ProcyonState {
  if (state.Phase !== 'PLAYING' || state.PlayerTurn !== 2 || !state.PracticeData) return state;

  const cardIndex = state.PlayerHand.findIndex(candidate => candidate.InstanceId === cardId);
  const selectedCard = state.PlayerHand[cardIndex];
  if (!selectedCard || !selectedCard.ValidTargets.includes(targetId)) return state;

  const nextState = cloneState(state);
  const [card] = nextState.PlayerHand.splice(cardIndex, 1);
  applyMove(nextState, card, targetId, 2, random);
  if (nextState.Phase === 'PLAYING') {
    nextState.PlayerTurn = 1;
    doHouseTurn(nextState, random);
  }
  nextState.Revision++;
  refreshClientFields(nextState);
  return nextState;
}
