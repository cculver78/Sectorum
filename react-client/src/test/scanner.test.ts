import { describe, expect, it } from 'vitest';
import { parseGravityScanResult } from '../utils/scanner';

describe('Gravity Scanner result parsing', () => {
  it('parses anomaly with density signature', () => {
    const report = parseGravityScanResult('Sector #908,ANOMALY13954');
    expect(report.items).toHaveLength(1);
    expect(report.items[0].target).toBe('Sector #908');
    expect(report.items[0].sectorNumber).toBe(908);
    expect(report.items[0].hasAnomaly).toBe(true);
    expect(report.items[0].density).toBe(13954);
    expect(report.items[0].isEmpty).toBe(false);
    expect(report.items[0].statusText).toBe('13,954 D');
  });

  it('parses standard non-anomaly density response', () => {
    const report = parseGravityScanResult('Sector #55,1240');
    expect(report.items).toHaveLength(1);
    expect(report.items[0].sectorNumber).toBe(55);
    expect(report.items[0].hasAnomaly).toBe(false);
    expect(report.items[0].density).toBe(1240);
    expect(report.items[0].isEmpty).toBe(false);
  });

  it('parses EMPTY and ANOMALYEMPTY signatures', () => {
    const emptyReport = parseGravityScanResult('Sector #100,EMPTY');
    expect(emptyReport.items[0].isEmpty).toBe(true);
    expect(emptyReport.items[0].hasAnomaly).toBe(false);

    const anomalyEmpty = parseGravityScanResult('Sector #101,ANOMALYEMPTY');
    expect(anomalyEmpty.items[0].isEmpty).toBe(true);
    expect(anomalyEmpty.items[0].hasAnomaly).toBe(true);
  });

  it('parses multi-target scanner output', () => {
    const multi = parseGravityScanResult('Sol Prime,ANOMALY520\nSector #12,EMPTY\nSector #14,88');
    expect(multi.items).toHaveLength(3);
    expect(multi.items[0].target).toBe('Sol Prime');
    expect(multi.items[0].hasAnomaly).toBe(true);
    expect(multi.items[0].density).toBe(520);
    expect(multi.items[1].isEmpty).toBe(true);
    expect(multi.items[2].density).toBe(88);
  });

  it('handles error or fallback protocol strings safely', () => {
    const errorReport = parseGravityScanResult('Not enough turns');
    expect(errorReport.items).toHaveLength(1);
    expect(errorReport.items[0].target).toBe('System');
    expect(errorReport.items[0].statusText).toBe('Not enough turns');
  });
});
