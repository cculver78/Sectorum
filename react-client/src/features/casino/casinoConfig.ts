import type { CasinoGameKey } from '../../stores/useCasinoStore';

/**
 * Server-authoritative wager limits.
 * These mirror the backend CasinoGame.MaximumWager overrides.
 * The server is the final enforcer — these are for client-side UX only.
 */
export const CASINO_WAGER_LIMITS: Record<CasinoGameKey | 'procyon', { min: number; max: number }> = {
  korvasvault: { min: 100, max: 250_000 },
  zygonsgambit: { min: 100, max: 250_000 },
  driftracer: { min: 100, max: 500_000 },
  blorkflorkscimitars: { min: 100, max: 100_000 },
  zetronawheel: { min: 0, max: 0 }, // Zetrona uses aggregate bet limit, not initial wager
  procyon: { min: 100, max: 50_000 },
};

/** Zetrona aggregate table limit: max total across all active segment bets per spin */
export const ZETRONA_TABLE_LIMIT = 500_000;

/**
 * Returns the effective maximum wager for a game,
 * capped by the player's available credits.
 */
export function getEffectiveMaxWager(gameKey: CasinoGameKey, credits: number): number {
  const limits = CASINO_WAGER_LIMITS[gameKey];
  if (!limits || limits.max === 0) return 0;
  return Math.min(credits, limits.max);
}
