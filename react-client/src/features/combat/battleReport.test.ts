import { describe, it, expect } from 'vitest';
import { parseBattleReport } from './battleReport';
import { ShipActionResult } from '../../models';

describe('battleReport parser', () => {
  it('should parse the fully featured Nyx payload correctly', () => {
    const payload = {
      rawJson: "SPACEBALL 1 ATTACKS NYX SHIP\n-- FIGHTERS: SPACEBALL 1(250000) VS NYX SHIP(2500)\n-- SHIELDS: SPACEBALL 1(200000) VS NYX SHIP(400)\n-- ATTACK STRENGTH: SPACEBALL 1(250000 x 5.5 = 1375000) VS NYX SHIP(2500 x 1.0 = 2500)\n-- SPACEBALL 1 LOSES 0 FIGHTERS AND 455 SHIELDS! \n-- NYX SHIP LOSES 2500 FIGHTERS AND 400 SHIELDS! \n-- NYX SHIP IS DESTROYED! ___TW___{\"sectorNumber\":890,\"shipID\":1389,\"podded\":false,\"killed\":false,\"disabled\":false,\"destroyed\":false,\"turnsLeft\":-1,\"fuelHolds\":-1,\"lastSectorNumber\":0,\"sectorEntryStatus\":0,\"stoppingSector\":0,\"tollDemanded\":0,\"attackerResult\":\"SAFE\",\"defenderResult\":\"KILLED\",\"portID\":0,\"planetID\":0,\"targetShipID\":0,\"actionTerminated\":false,\"actionSuccess\":false,\"cargoCacheRetrieved\":false,\"raidCooldownSecondsRemaining\":0,\"discoveredHomeworldKey\":\"\",\"data\":\"\"}",
      attackerResult: "SAFE",
      defenderResult: "KILLED",
      success: true,
      message: "Combat occurred"
    } as unknown as ShipActionResult;

    const result = parseBattleReport(payload, true, "SPACEBALL 1", "NYX SHIP");

    expect(result.outcome).toBe('victory');
    expect(result.attackerName).toBe('SPACEBALL 1');
    expect(result.defenderName).toBe('NYX SHIP');

    // Attacker parsed stats
    expect(result.parsedData?.attacker?.name).toBe('SPACEBALL 1');
    expect(result.parsedData?.attacker?.fighters).toBe(250000);
    expect(result.parsedData?.attacker?.fightersLost).toBe(0);
    expect(result.parsedData?.attacker?.shields).toBe(200000);
    expect(result.parsedData?.attacker?.shieldsLost).toBe(455);
    expect(result.parsedData?.attacker?.multiplier).toBe(5.5);
    expect(result.parsedData?.attacker?.attackStrength).toBe(1375000);
    expect(result.parsedData?.attacker?.status).toBe('SAFE');

    // Defender parsed stats
    expect(result.parsedData?.defender?.name).toBe('NYX SHIP');
    expect(result.parsedData?.defender?.fighters).toBe(2500);
    expect(result.parsedData?.defender?.fightersLost).toBe(2500);
    expect(result.parsedData?.defender?.shields).toBe(400);
    expect(result.parsedData?.defender?.shieldsLost).toBe(400);
    expect(result.parsedData?.defender?.multiplier).toBe(1.0);
    expect(result.parsedData?.defender?.attackStrength).toBe(2500);
    expect(result.parsedData?.defender?.status).toBe('KILLED');

    // Telemetry stats
    expect(result.parsedData?.telemetry?.sectorNumber).toBe(890);
    expect(result.parsedData?.telemetry?.shipID).toBe(1389);
    expect(result.parsedData?.telemetry?.turnsLeft).toBe(-1);
    expect(result.parsedData?.telemetry?.raidCooldownSecondsRemaining).toBe(0);

    // Log should be clean of JSON
    expect(result.parsedData?.log?.some(l => l.includes('___TW___'))).toBe(false);
    expect(result.parsedData?.log?.length).toBeGreaterThan(0);
  });

  it('should gracefully handle partial payload without attack strength and telemetry', () => {
    const payload = {
      rawJson: "YOU ATTACKS ENEMY\n-- FIGHTERS: YOU(100) VS ENEMY(50)\n-- SHIELDS: YOU(100) VS ENEMY(50)\n-- YOU LOSES 10 FIGHTERS AND 20 SHIELDS! \n-- ENEMY LOSES 50 FIGHTERS AND 50 SHIELDS! \n-- ENEMY IS DESTROYED!",
      attackerResult: "SAFE",
      defenderResult: "DESTROYED",
      success: true,
      message: "Combat occurred"
    } as unknown as ShipActionResult;

    const result = parseBattleReport(payload, true, "YOU", "ENEMY");

    expect(result.outcome).toBe('victory');
    expect(result.parsedData?.attacker?.name).toBe('YOU');
    expect(result.parsedData?.attacker?.fighters).toBe(100);
    expect(result.parsedData?.attacker?.fightersLost).toBe(10);
    expect(result.parsedData?.attacker?.multiplier).toBeUndefined();
    expect(result.parsedData?.attacker?.attackStrength).toBeUndefined();

    expect(result.parsedData?.telemetry).toBeUndefined();
    expect(result.parsedData?.log?.length).toBe(6);
  });
});
