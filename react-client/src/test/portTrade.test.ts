import { describe, expect, it } from 'vitest';
import { parsePortTradeQuote, generateEconomicRequestId } from '../models';

describe('Port Quote and Economic Trade System', () => {
  it('parses FULL_QUOTE authoritative response', () => {
    const rawQuote = 'FULL_QUOTE|500|500|125000|250|BUY|2026-08-14|QV_12345';
    const quote = parsePortTradeQuote(rawQuote);

    expect(quote.type).toBe('FULL_QUOTE');
    expect(quote.requestedQuantity).toBe(500);
    expect(quote.maximumQuantity).toBe(500);
    expect(quote.totalPrice).toBe(125000);
    expect(quote.averageUnitPrice).toBe(250);
    expect(quote.direction).toBe('BUY');
    expect(quote.quoteVersion).toBe('QV_12345');
  });

  it('parses REDUCED_QUOTE with restriction reason', () => {
    const rawQuote = 'REDUCED_QUOTE|1000|250|75000|300|PORT_INVENTORY_LIMIT|BUY|2026-08-14|QV_999';
    const quote = parsePortTradeQuote(rawQuote);

    expect(quote.type).toBe('REDUCED_QUOTE');
    expect(quote.requestedQuantity).toBe(1000);
    expect(quote.maximumQuantity).toBe(250);
    expect(quote.totalPrice).toBe(75000);
    expect(quote.reductionReason).toBe('PORT_INVENTORY_LIMIT');
    expect(quote.direction).toBe('BUY');
  });

  it('parses PRICE_CHANGED response during concurrent market shifts', () => {
    const rawQuote = 'PRICE_CHANGED|500|500|130000|260|QUOTE_TOTAL_CHANGED|BUY|2026-08-14|QV_9999';
    const quote = parsePortTradeQuote(rawQuote);

    expect(quote.type).toBe('PRICE_CHANGED');
    expect(quote.totalPrice).toBe(130000);
    expect(quote.averageUnitPrice).toBe(260);
    expect(quote.reductionReason).toBe('QUOTE_TOTAL_CHANGED');
  });

  it('generates non-empty unique economic request IDs for idempotency', () => {
    const id1 = generateEconomicRequestId();
    const id2 = generateEconomicRequestId();

    expect(id1).toBeTruthy();
    expect(id2).toBeTruthy();
    expect(id1).not.toBe(id2);
  });
});
