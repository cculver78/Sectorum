export interface CommodityPortCapability {
  canExport: boolean;
  canImport: boolean;
}

export function getCommodityPortCapabilities(portClassification?: string): CommodityPortCapability[] {
  const classification = (portClassification || '').toUpperCase();
  const stance = (index: number) => classification.length === 3 ? classification[index] : 'I';
  return [0, 1, 2].map(index => ({
    canExport: stance(index) === 'B',
    canImport: stance(index) === 'S',
  }));
}

export function clampPercentage(value: number): number {
  if (!Number.isFinite(value)) return 0;
  return Math.max(0, Math.min(100, Math.floor(value)));
}

export function parsePercentageInput(value: string): number {
  return clampPercentage(Number.parseInt(value, 10));
}

export function getImportPercentages(
  values: readonly number[],
  isPercentage: boolean,
  canImport: readonly boolean[],
): number[] {
  const normalized = values.map((value, index) => (
    canImport[index] ? Math.max(0, Math.floor(Number.isFinite(value) ? value : 0)) : 0
  ));
  if (isPercentage) {
    return normalized.map(clampPercentage);
  }

  const total = normalized.reduce((sum, value) => sum + value, 0);
  if (total <= 0) return normalized;

  const percentages = normalized.map((value) => Math.round(value / total * 100));
  const overflow = percentages.reduce((sum, value) => sum + value, 0) - 100;
  if (overflow > 0) {
    const largestImportIndex = percentages.reduce((largestIndex, value, index) => (
      canImport[index] && value > percentages[largestIndex] ? index : largestIndex
    ), canImport.findIndex(Boolean));
    if (largestImportIndex >= 0) {
      percentages[largestImportIndex] = Math.max(0, percentages[largestImportIndex] - overflow);
    }
  }
  return percentages;
}
