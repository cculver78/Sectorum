import { afterEach, describe, expect, it } from 'vitest';
import { applyPracticeProcyonMove, createPracticeProcyonState } from '../features/casino/games/procyonPractice';
import { useCasinoStore } from '../stores/useCasinoStore';

describe('Procyon practice mode', () => {
  afterEach(() => {
    useCasinoStore.getState().reset();
  });

  it('creates a no-wager local board with the same empty opening table as a live game', () => {
    const state = createPracticeProcyonState();

    expect(state.Wager).toBe(0);
    expect(state.Phase).toBe('PLAYING');
    expect(state.PlayerHand).toHaveLength(5);
    expect(state.CommanderOwner).toBe(0);
    expect(state.PlayerHand.every(card => card.ValidTargets.length === 1 && card.ValidTargets[0] === 0)).toBe(true);
    expect(Object.values(state.BoardStacks).every(stack => stack.length === 0)).toBe(true);
  });

  it('applies a local capture without changing credits or contacting the server', () => {
    const state = createPracticeProcyonState(() => 0.5);
    const playerCardId = state.PlayerHand[0].InstanceId;
    state.BoardStacks['2'] = [{ InstanceId: 92002, Type: 2, Value: 4, Owner: 1, ValidTargets: [] }];
    state.PlayerHand[0] = { ...state.PlayerHand[0], Type: 3, Value: 2, ValidTargets: [2] };
    const nextState = applyPracticeProcyonMove(state, playerCardId, 2, () => 0.5);

    expect(nextState.PlayerHand.some(card => card.InstanceId === playerCardId)).toBe(false);
    expect(nextState.PlayerScorePile.map(card => card.InstanceId)).toContain(92002);
    expect(nextState.PlayerDeckCount).toBe(44);
    expect(nextState.HouseDeckCount).toBe(44);
    expect(nextState.PlayerTurn).toBe(2);
    expect(nextState.Revision).toBe(2);
  });

  it('keeps both hands replenished while alternating one player and one House move', () => {
    const state = createPracticeProcyonState(() => 0.5);
    const card = state.PlayerHand[0];
    const nextState = applyPracticeProcyonMove(state, card.InstanceId, card.ValidTargets[0], () => 0.5);

    expect(nextState.Phase).toBe('PLAYING');
    expect(nextState.PlayerTurn).toBe(2);
    expect(nextState.PlayerHand).toHaveLength(5);
    expect(nextState.HouseHandCount).toBe(5);
    expect(nextState.PlayerDeckCount).toBe(44);
    expect(nextState.HouseDeckCount).toBe(44);
    expect(Object.values(nextState.BoardStacks).flat()).toHaveLength(2);
  });

  it('transfers the Commander badge when an Enforcer captures the Commander stack', () => {
    const state = createPracticeProcyonState(() => 0.5);
    const playerCardId = state.PlayerHand[0].InstanceId;
    state.CommanderOwner = 1;
    state.BoardStacks['8'] = [{ InstanceId: 92008, Type: 8, Value: 2, Owner: 1, ValidTargets: [] }];
    state.PlayerHand[0] = { ...state.PlayerHand[0], Type: 3, Value: 1, ValidTargets: [8] };
    state.PracticeData!.HouseHand = [];
    state.PracticeData!.HouseDeck = [];

    const nextState = applyPracticeProcyonMove(state, playerCardId, 8, () => 0.5);

    expect(nextState.CommanderOwner).toBe(2);
    expect(nextState.PlayerScorePile.map(card => card.InstanceId)).toContain(92008);
    expect(nextState.PlayerHand).toHaveLength(6);
    expect(nextState.PlayerDeckCount).toBe(43);
  });

  it('resolves Assassin, Bounty Hunter, and Miner thresholds correctly', () => {
    const makeThresholdState = (type: number, value: number, targets: number[]) => {
      const state = createPracticeProcyonState(() => 0.5);
      const cardId = state.PlayerHand[0].InstanceId;
      state.PlayerHand[0] = { ...state.PlayerHand[0], Type: type, Value: value, ValidTargets: targets };
      state.PracticeData!.HouseHand = [];
      state.PracticeData!.HouseDeck = [];
      return { state, cardId };
    };

    const assassin = makeThresholdState(1, 2, [3]);
    assassin.state.BoardStacks['1'] = [{ InstanceId: 93001, Type: 1, Value: 1, Owner: 1, ValidTargets: [] }];
    assassin.state.BoardStacks['3'] = [{ InstanceId: 93003, Type: 3, Value: 2, Owner: 1, ValidTargets: [] }];
    const afterAssassin = applyPracticeProcyonMove(assassin.state, assassin.cardId, 3, () => 0.5);
    expect(afterAssassin.BoardStacks['-99']).toHaveLength(2);
    expect(afterAssassin.BoardStacks['-99'].map(card => card.InstanceId)).toEqual([assassin.cardId, 93001]);
    expect(afterAssassin.PlayerScorePile.map(card => card.InstanceId)).toContain(93003);

    const bounty = makeThresholdState(5, 2, [4]);
    bounty.state.BoardStacks['5'] = [
      { InstanceId: 93051, Type: 5, Value: 1, Owner: 1, ValidTargets: [] },
      { InstanceId: 93052, Type: 5, Value: 1, Owner: 2, ValidTargets: [] },
    ];
    bounty.state.BoardStacks['4'] = [{ InstanceId: 93004, Type: 4, Value: 4, Owner: 1, ValidTargets: [] }];
    const afterBounty = applyPracticeProcyonMove(bounty.state, bounty.cardId, 4, () => 0.5);
    expect(afterBounty.BoardStacks['-99']).toHaveLength(3);
    expect(afterBounty.BoardStacks['-99'].map(card => card.InstanceId)).toEqual([bounty.cardId, 93051, 93052]);
    expect(afterBounty.PlayerScorePile.map(card => card.InstanceId)).toContain(93004);

    const miner = makeThresholdState(7, 3, [0]);
    miner.state.BoardStacks['7'] = [
      { InstanceId: 93071, Type: 7, Value: 1, Owner: 1, ValidTargets: [] },
      { InstanceId: 93072, Type: 7, Value: 1, Owner: 2, ValidTargets: [] },
      { InstanceId: 93073, Type: 7, Value: 2, Owner: 1, ValidTargets: [] },
    ];
    const afterMiner = applyPracticeProcyonMove(miner.state, miner.cardId, 0, () => 0.5);
    expect(afterMiner.BoardStacks['7']).toEqual([]);
    expect(afterMiner.PlayerScorePile.map(card => card.InstanceId)).toEqual([miner.cardId, 93071, 93072, 93073]);
    expect(afterMiner.PlayerScorePile.reduce((sum, card) => sum + card.Value, 0)).toBe(7);
  });

  it('resolves every third Supernova and ends on the ninth', () => {
    const state = createPracticeProcyonState(() => 0.5);
    const cardId = state.PlayerHand[0].InstanceId;
    state.PlayerHand[0] = { ...state.PlayerHand[0], Type: 9, Value: 0, ValidTargets: [0] };
    state.PracticeData!.HouseHand = [];
    state.PracticeData!.HouseDeck = [];
    state.SupernovasPlayed = 2;
    state.BoardStacks['9'] = [
      { InstanceId: 94091, Type: 9, Value: 0, Owner: 1, ValidTargets: [] },
      { InstanceId: 94092, Type: 9, Value: 0, Owner: 2, ValidTargets: [] },
    ];
    state.BoardStacks['-99'] = [{ InstanceId: 94005, Type: 5, Value: 2, Owner: 1, ValidTargets: [] }];

    const third = applyPracticeProcyonMove(state, cardId, 0, () => 0.5);
    expect(third.SupernovasPlayed).toBe(3);
    expect(third.BoardStacks['9']).toEqual([]);
    expect(third.BoardStacks['-99']).toEqual([]);
    expect(third.PlayerScorePile.map(card => card.InstanceId)).toContain(94005);

    const endState = createPracticeProcyonState(() => 0.5);
    const finalCardId = endState.PlayerHand[0].InstanceId;
    endState.PlayerHand[0] = { ...endState.PlayerHand[0], Type: 9, Value: 0, ValidTargets: [0] };
    endState.SupernovasPlayed = 8;
    endState.BoardStacks['9'] = [
      { InstanceId: 94191, Type: 9, Value: 0, Owner: 1, ValidTargets: [] },
      { InstanceId: 94192, Type: 9, Value: 0, Owner: 2, ValidTargets: [] },
    ];
    const ninth = applyPracticeProcyonMove(endState, finalCardId, 0, () => 0.5);
    expect(ninth.SupernovasPlayed).toBe(9);
    expect(ninth.Phase).toBe('GAME_OVER');
  });

  it('plays through a complete no-wager match without stalling', () => {
    let state = createPracticeProcyonState(() => 0.37);
    let playerMoves = 0;

    while (state.Phase === 'PLAYING' && playerMoves < 60) {
      const card = state.PlayerHand[0];
      expect(card).toBeDefined();
      state = applyPracticeProcyonMove(state, card.InstanceId, card.ValidTargets[0], () => 0.37);
      playerMoves++;
    }

    expect(state.Phase).toBe('GAME_OVER');
    expect(playerMoves).toBeLessThanOrEqual(50);
    expect(state.Wager).toBe(0);
    expect(state.Payout).toBe(0);
    expect(state.PlayerDeckCount).toBeGreaterThanOrEqual(0);
    expect(state.HouseDeckCount).toBeGreaterThanOrEqual(0);
  });

  it('enters practice immediately when Procyon is selected', () => {
    useCasinoStore.getState().selectGame('procyon');
    const casino = useCasinoStore.getState();

    expect(casino.activeGame).toBe('procyon');
    expect(casino.phase).toBe('playing');
    expect(casino.practiceMode).toBe(true);
    expect(casino.wager).toBe(0);
    expect(JSON.parse(casino.gameData).Wager).toBe(0);
  });

  it('redirects direct wager starts into local practice', async () => {
    useCasinoStore.setState({ activeGame: 'procyon', phase: 'wager' });

    const result = await useCasinoStore.getState().startGame(500);
    const casino = useCasinoStore.getState();

    expect(result).toBeNull();
    expect(casino.phase).toBe('playing');
    expect(casino.practiceMode).toBe(true);
    expect(casino.wager).toBe(0);
  });
});
