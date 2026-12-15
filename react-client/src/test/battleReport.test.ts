import { describe, it, expect } from 'vitest';
import { parseCombatData, parseBattleReport } from '../features/combat/battleReport';
import { ShipActionResult } from '../models';

describe('battleReport parser', () => {
  it('Normal player-vs-player combat', () => {
    const rawText = `COMMANDER CHUCK ATTACKS BOBA FETT
FIGHTERS: (100) VS (50)
SHIELDS: (50) VS (20)
COMMANDER CHUCK LOSES 10 FIGHTERS AND 5 SHIELDS
BOBA FETT LOSES 50 FIGHTERS AND 20 SHIELDS
DESTROYED
`;
    const result = parseCombatData(rawText, 'COMMANDER CHUCK', 'BOBA FETT');
    
    expect(result.encounterType).toBe('ship');
    expect(result.attacker?.name).toBe('COMMANDER CHUCK');
    expect(result.defender?.name).toBe('BOBA FETT');
    
    expect(result.attacker?.fighters).toBe(100);
    expect(result.defender?.fighters).toBe(50);
    
    expect(result.attacker?.shields).toBe(50);
    expect(result.defender?.shields).toBe(20);
    
    expect(result.attacker?.fightersLost).toBe(10);
    expect(result.attacker?.shieldsLost).toBe(5);
    
    expect(result.defender?.fightersLost).toBe(50);
    expect(result.defender?.shieldsLost).toBe(20);
    
    expect(result.attacker?.status).toBe('SAFE');
    expect(result.defender?.status).toBe('DESTROYED');
  });

  it('Raid encounter', () => {
    const rawText = `PIRATE RAIDS TRADER!
FIGHTERS: (200) VS (0)
SHIELDS: (100) VS (0)
PIRATE LOSES 0 FIGHTERS AND 0 SHIELDS
TRADER LOSES 0 FIGHTERS AND 0 SHIELDS
DISABLED
`;
    const result = parseCombatData(rawText);
    
    expect(result.encounterType).toBe('raid');
    expect(result.attacker?.name).toBe('PIRATE');
    expect(result.defender?.name).toBe('TRADER');
    expect(result.defender?.status).toBe('DISABLED');
  });

  it('Fighter-wave attack', () => {
    const rawText = `100 ENEMY FIGHTERS ATTACK YOUR SHIP!
SHIP COMBAT STRENGTH (50 + 50)
SHIP WINS!
SHIP LOSES 20 FIGHTERS AND 10 SHIELDS
`;
    const result = parseCombatData(rawText);
    expect(result.encounterType).toBe('fighter-wave');
    expect(result.attacker?.name).toBe('ENEMY FIGHTERS');
    expect(result.attacker?.fighters).toBe(100);
    expect(result.attacker?.status).toBe('DESTROYED');
    
    expect(result.defender?.fighters).toBe(50);
    expect(result.defender?.shields).toBe(50);
    expect(result.defender?.fightersLost).toBe(20);
    expect(result.defender?.shieldsLost).toBe(10);
    expect(result.defender?.status).toBe('SAFE');
  });

  it('Fighter-wave attack loss', () => {
    const rawText = `200 ENEMY FIGHTERS ATTACK YOUR SHIP!
SHIP COMBAT STRENGTH (10 + 10)
SHIP LOSES!
10 ENEMY FIGHTERS DESTROYED
SHIP IS DESTROYED
`;
    const result = parseCombatData(rawText);
    expect(result.encounterType).toBe('fighter-wave');
    expect(result.attacker?.status).toBe('SAFE');
    expect(result.attacker?.fightersLost).toBe(10);
    
    expect(result.defender?.fighters).toBe(10);
    expect(result.defender?.shields).toBe(10);
    expect(result.defender?.fightersLost).toBe(10); // Full losses
    expect(result.defender?.shieldsLost).toBe(10);
    expect(result.defender?.status).toBe('DESTROYED');
  });

  it('Malformed/incomplete report', () => {
    const rawText = `SOMETHING WEIRD ATTACKS SOMEONE
FIGHTERS: (100) VS (
BLAH BLAH
`;
    const result = parseCombatData(rawText);
    expect(result.encounterType).toBe('ship');
    expect(result.parseWarnings).toBeDefined();
    expect(result.parseWarnings?.length).toBeGreaterThan(0);
    expect(result.attacker?.name).toBe('SOMETHING WEIRD');
    expect(result.defender?.name).toBe('SOMEONE');
  });

  it('Empty string', () => {
    const result = parseCombatData('');
    expect(result.encounterType).toBe('unknown');
    expect(result.parseWarnings?.length).toBeGreaterThan(0);
  });
});

describe('parseBattleReport outcomes', () => {
  it('Attacker destroyed (isAttacker=true)', () => {
    const sar = { attackerResult: 'KILLED', defenderResult: 'SAFE', rawJson: '' } as ShipActionResult;
    const result = parseBattleReport(sar, true, 'YOU', 'ENEMY');
    expect(result.outcome).toBe('defeat');
  });

  it('Defender destroyed (isAttacker=true)', () => {
    const sar = { attackerResult: 'SAFE', defenderResult: 'DESTROYED', rawJson: '' } as ShipActionResult;
    const result = parseBattleReport(sar, true, 'YOU', 'ENEMY');
    expect(result.outcome).toBe('victory');
  });

  it('Attacker destroyed (isAttacker=false)', () => {
    const sar = { attackerResult: 'DESTROYED', defenderResult: 'SAFE', rawJson: '' } as ShipActionResult;
    const result = parseBattleReport(sar, false, 'ENEMY', 'YOU');
    expect(result.outcome).toBe('victory');
    expect(result.headline).toBe('VICTORY: ENEMY DEFEATED');
  });

  it('Mutual destruction', () => {
    const sar = { attackerResult: 'DESTROYED', defenderResult: 'DESTROYED', rawJson: '' } as ShipActionResult;
    const result = parseBattleReport(sar, true, 'YOU', 'ENEMY');
    expect(result.outcome).toBe('mutual_destruction');
  });

  it('Disabled/captured ship', () => {
    const sar = { attackerResult: 'SAFE', defenderResult: 'DISABLED', rawJson: '' } as ShipActionResult;
    const result = parseBattleReport(sar, true, 'YOU', 'ENEMY');
    expect(result.outcome).toBe('disabled');
    expect(result.targetDisabled).toBe(true);
  });

  it('keeps a captured hull disabled when the defeated alien pilot result is killed', () => {
    const sar = {
      attackerResult: 'SAFE',
      defenderResult: 'KILLED',
      rawJson: `YOU ATTACKS THE WARP WRECKER
FIGHTERS: (100) VS (10)
SHIELDS: (100) VS (10)
YOU LOSES 0 FIGHTERS AND 0 SHIELDS
THE WARP WRECKER LOSES 10 FIGHTERS AND 10 SHIELDS
THE WARP WRECKER IS DISABLED! ___TW___{"attackerResult":"SAFE","defenderResult":"KILLED"}`,
    } as ShipActionResult;

    const result = parseBattleReport(sar, true, 'YOU', 'THE WARP WRECKER');

    expect(result.outcome).toBe('disabled');
    expect(result.targetDisabled).toBe(true);
    expect(result.targetDestroyed).toBe(false);
    expect(result.targetCaptured).toBe(true);
    expect(result.parsedData?.defender?.status).toBe('DISABLED');
  });

  it('Escape pod result', () => {
    const sar = { attackerResult: 'PODDED', defenderResult: 'SAFE', rawJson: '' } as ShipActionResult;
    const result = parseBattleReport(sar, true, 'YOU', 'ENEMY');
    expect(result.playerPodded).toBe(true);
  });
});
