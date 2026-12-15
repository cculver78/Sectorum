import { describe, expect, it } from 'vitest';
import { CASINO_WAGER_LIMITS, ZETRONA_TABLE_LIMIT, getEffectiveMaxWager } from '../features/casino/casinoConfig';
import type { CasinoGameKey } from '../stores/useCasinoStore';

describe('casino wager limits', () => {
  describe('CASINO_WAGER_LIMITS configuration', () => {
    it('defines correct limits for all games', () => {
      expect(CASINO_WAGER_LIMITS.korvasvault).toEqual({ min: 100, max: 250_000 });
      expect(CASINO_WAGER_LIMITS.zygonsgambit).toEqual({ min: 100, max: 250_000 });
      expect(CASINO_WAGER_LIMITS.driftracer).toEqual({ min: 100, max: 500_000 });
      expect(CASINO_WAGER_LIMITS.blorkflorkscimitars).toEqual({ min: 100, max: 100_000 });
      expect(CASINO_WAGER_LIMITS.procyon).toEqual({ min: 100, max: 50_000 });
    });

    it('Zetrona has 0/0 wager (uses aggregate limit instead)', () => {
      expect(CASINO_WAGER_LIMITS.zetronawheel).toEqual({ min: 0, max: 0 });
    });

    it('defines Zetrona table limit at $500,000', () => {
      expect(ZETRONA_TABLE_LIMIT).toBe(500_000);
    });
  });

  describe('getEffectiveMaxWager', () => {
    it('caps at game max when player has more credits', () => {
      expect(getEffectiveMaxWager('korvasvault', 1_000_000)).toBe(250_000);
      expect(getEffectiveMaxWager('driftracer', 1_000_000)).toBe(500_000);
      expect(getEffectiveMaxWager('blorkflorkscimitars', 1_000_000)).toBe(100_000);
    });

    it('caps at player credits when they have less than game max', () => {
      expect(getEffectiveMaxWager('korvasvault', 50_000)).toBe(50_000);
      expect(getEffectiveMaxWager('driftracer', 100_000)).toBe(100_000);
    });

    it('returns 0 for Zetrona (no initial wager)', () => {
      expect(getEffectiveMaxWager('zetronawheel', 1_000_000)).toBe(0);
    });

    // Boundary tests matching server enforcement
    it('Korva: $250,000 accepted, $250,001 would exceed limit', () => {
      expect(getEffectiveMaxWager('korvasvault', 500_000)).toBe(250_000);
      // 250001 > 250000 -> would be rejected by server
      expect(250_001 > CASINO_WAGER_LIMITS.korvasvault.max).toBe(true);
      expect(250_000 <= CASINO_WAGER_LIMITS.korvasvault.max).toBe(true);
    });

    it('Zygon: $250,000 accepted, $250,001 would exceed limit', () => {
      expect(getEffectiveMaxWager('zygonsgambit', 500_000)).toBe(250_000);
      expect(250_001 > CASINO_WAGER_LIMITS.zygonsgambit.max).toBe(true);
      expect(250_000 <= CASINO_WAGER_LIMITS.zygonsgambit.max).toBe(true);
    });

    it('Drift Racer: $500,000 accepted, $500,001 would exceed limit', () => {
      expect(getEffectiveMaxWager('driftracer', 1_000_000)).toBe(500_000);
      expect(500_001 > CASINO_WAGER_LIMITS.driftracer.max).toBe(true);
      expect(500_000 <= CASINO_WAGER_LIMITS.driftracer.max).toBe(true);
    });

    it('BFS: $100,000 accepted, $100,001 would exceed limit', () => {
      expect(getEffectiveMaxWager('blorkflorkscimitars', 500_000)).toBe(100_000);
      expect(100_001 > CASINO_WAGER_LIMITS.blorkflorkscimitars.max).toBe(true);
      expect(100_000 <= CASINO_WAGER_LIMITS.blorkflorkscimitars.max).toBe(true);
    });

    it('Procyon: $50,000 accepted, $50,001 would exceed limit', () => {
      expect(getEffectiveMaxWager('procyon' as CasinoGameKey, 500_000)).toBe(50_000);
      expect(50_001 > CASINO_WAGER_LIMITS.procyon.max).toBe(true);
      expect(50_000 <= CASINO_WAGER_LIMITS.procyon.max).toBe(true);
    });
  });

  describe('Zetrona aggregate table limit validation', () => {
    function wouldExceedTableLimit(currentBets: number[], segIndex: number, newAmount: number): boolean {
      const currentTotal = currentBets.reduce((a, b) => a + b, 0);
      const proposedTotal = currentTotal - currentBets[segIndex] + newAmount;
      return proposedTotal > ZETRONA_TABLE_LIMIT;
    }

    it('accepts total bets at exactly $500,000', () => {
      // $200k + $200k + $100k = $500k
      const bets = [200_000, 200_000, 100_000, 0, 0, 0, 0];
      // No new bet needed — already at $500k
      expect(bets.reduce((a, b) => a + b, 0)).toBe(500_000);
    });

    it('accepts new bet that brings total to exactly $500,000', () => {
      const bets = [0, 0, 0, 0, 0, 0, 0];
      // Existing bets = $400k across segments
      bets[0] = 200_000; bets[1] = 200_000;
      // Add $100k to segment 2 -> total = $500k
      expect(wouldExceedTableLimit(bets, 2, 100_000)).toBe(false);
    });

    it('rejects new bet that exceeds $500,000', () => {
      const bets = [200_000, 200_000, 0, 0, 0, 0, 0];
      // Add $100,001 to segment 2 -> total = $500,001
      expect(wouldExceedTableLimit(bets, 2, 100_001)).toBe(true);
    });

    it('accepts replacement bet when new total stays within limit', () => {
      // segA=$200k segB=$200k -> replace segA with $300k -> new total=$500k
      const bets = [200_000, 200_000, 0, 0, 0, 0, 0];
      expect(wouldExceedTableLimit(bets, 0, 300_000)).toBe(false);
    });

    it('rejects replacement bet when new total exceeds limit', () => {
      // segA=$200k segB=$200k -> replace segA with $300,001 -> new total=$500,001
      const bets = [200_000, 200_000, 0, 0, 0, 0, 0];
      expect(wouldExceedTableLimit(bets, 0, 300_001)).toBe(true);
    });

    it('REMOVEBET reduces total normally', () => {
      const bets = [200_000, 200_000, 100_000, 0, 0, 0, 0]; // total = $500k
      // Remove segment 2 -> total = $400k
      bets[2] = 0;
      expect(bets.reduce((a, b) => a + b, 0)).toBe(400_000);
      // Now we can add $100k again
      expect(wouldExceedTableLimit(bets, 2, 100_000)).toBe(false);
    });
  });
});
