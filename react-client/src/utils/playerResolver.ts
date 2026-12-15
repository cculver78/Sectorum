import { sectorumApi } from '../api/client';

export async function resolvePlayerName(galaxyId: number, partialName: string): Promise<string> {
  if (!partialName) return '';
  try {
    const players = await sectorumApi.getPlayerList(galaxyId);
    if (!players || !Array.isArray(players)) return partialName;
    
    const lowerPartial = partialName.toLowerCase();
    const exactMatch = players.find(p => p.playerName.toLowerCase() === lowerPartial);
    if (exactMatch) return exactMatch.playerName;
    
    const partialMatches = players.filter(p => p.playerName.toLowerCase().includes(lowerPartial));
    if (partialMatches.length === 1) {
      return partialMatches[0].playerName;
    } else if (partialMatches.length > 1) {
      throw new Error(`Multiple commanders match "${partialName}". Please be more specific.`);
    }
    
  } catch (e: any) {
    if (e.message?.includes('Multiple commanders match')) {
      throw e;
    }
    console.error('Failed to resolve player name', e);
  }
  return partialName;
}
