import { SectorumApi } from './client';
import { isSuccessResponse } from './protocolCodes';
import type { OuterRimRegion, OuterRimSector, OuterRimGateway, OuterRimMapData } from '../models';

export class OuterRimApi {
  constructor(private readonly api: SectorumApi) {}

  async getRegion(galaxyId: number, regionId: number, sessionGuid = ''): Promise<OuterRimRegion> {
    const raw = await this.api.command('getouterrimregion', [galaxyId, regionId], sessionGuid);
    return JSON.parse(raw);
  }
  
  async getSector(galaxyId: number, regionId: number, sectorNumber: number, sessionGuid = ''): Promise<OuterRimSector> {
    const raw = await this.api.command('getouterrimsector', [galaxyId, regionId, sectorNumber], sessionGuid);
    return JSON.parse(raw);
  }

  async getGateways(galaxyId: number, sessionGuid = ''): Promise<OuterRimGateway[]> {
    const raw = await this.api.command('getouterrimgateways', [galaxyId], sessionGuid);
    return JSON.parse(raw);
  }

  async traverseGateway(galaxyId: number, gatewayId: number, direction: 'Enter' | 'Exit', sessionGuid = ''): Promise<void> {
    const result = await this.api.command('traversegateway', [galaxyId, gatewayId, direction], sessionGuid);
    if (!isSuccessResponse(result)) throw new Error('Gateway traversal failed.');
  }

  async moveToSector(galaxyId: number, destinationSectorNumber: number, sessionGuid = ''): Promise<void> {
    const result = await this.api.command('moveouterrimship', [galaxyId, destinationSectorNumber], sessionGuid);
    if (!isSuccessResponse(result)) throw new Error('Outer Rim warp failed. Check that the destination is connected by an open warp and that you have enough turns.');
  }

  async surveyCurrentSector(galaxyId: number, localSectorNumber: number, sessionGuid = ''): Promise<void> {
    const result = await this.api.command('surveyouterrimsector', [galaxyId, localSectorNumber], sessionGuid);
    if (!isSuccessResponse(result)) throw new Error('Sector survey failed.');
  }

  async getMap(galaxyId: number, regionId: number, sessionGuid = ''): Promise<OuterRimMapData> {
    const raw = await this.api.command('getouterrimmap', [galaxyId, regionId], sessionGuid);
    return JSON.parse(raw);
  }
}
