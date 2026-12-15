import { SectorumApi } from './client';
import { ProtocolCodes } from './protocolCodes';
import { MapNote, PveKnownObjective, VisitedSectorData } from '../models';

export class MapApi {
  constructor(private readonly api: SectorumApi) {}

  async getVisitedSectorData(galaxyID: number, sessionGuid = ''): Promise<VisitedSectorData[]> {
    const result = await this.api.command('getvisitedsectordata', [galaxyID], sessionGuid);
    if (result === ProtocolCodes.FAILURE) throw new Error('Failed to load map data');
    if (!result) return [];
    const parts = result.split('|');
    return parts.filter(p => p.length > 0).map(p => VisitedSectorData.parse(p));
  }

  async getShortestPath(
    galaxyID: number,
    startSector: number,
    endSector: number,
    hasQuantumTunneler: boolean,
    sessionGuid = '',
    allowRedSectors = false,
  ): Promise<string> {
    return this.api.command(
      'getshortestpath',
      [
        galaxyID,
        startSector,
        endSector,
        hasQuantumTunneler ? 1 : 0,
        allowRedSectors ? 1 : 0,
      ],
      sessionGuid
    );
  }

  async getMapNotes(galaxyID: number, sessionGuid = ''): Promise<MapNote[]> {
    const result = await this.api.command('getmapnotes', [galaxyID], sessionGuid);
    if (result === ProtocolCodes.FAILURE) throw new Error('Failed to get map notes');
    if (!result) return [];
    return JSON.parse(result);
  }

  async saveMapNote(
    mapNoteID: number,
    galaxyID: number,
    sectorNumber: number,
    goodSector: boolean,
    warningSector: boolean,
    badSector: boolean,
    notes: string,
    sessionGuid = ''
  ): Promise<string> {
    const result = await this.api.command(
      'savemapnote',
      [
        mapNoteID,
        galaxyID,
        sectorNumber,
        goodSector ? 1 : 0,
        warningSector ? 1 : 0,
        badSector ? 1 : 0,
        notes,
      ],
      sessionGuid
    );
    if (result === ProtocolCodes.FAILURE) throw new Error('Failed to save map note');
    return result;
  }

  async deleteMapNote(mapNoteID: number, galaxyID: number, sessionGuid = ''): Promise<void> {
    const result = await this.api.command('deletemapnote', [mapNoteID, galaxyID], sessionGuid);
    if (result === ProtocolCodes.FAILURE) throw new Error('Failed to delete map note');
  }

  async getPlayerKnownObjectives(galaxyID: number, sessionGuid = ''): Promise<PveKnownObjective[]> {
    const result = await this.api.command('getplayerknownobjectives', [galaxyID], sessionGuid);
    if (result === ProtocolCodes.FAILURE) throw new Error('Failed to get known objectives');
    if (!result) return [];
    try {
      const payload = JSON.parse(result);
      if (payload && Array.isArray(payload.objectives)) {
        return payload.objectives;
      }
      return [];
    } catch {
      return [];
    }
  }
}
