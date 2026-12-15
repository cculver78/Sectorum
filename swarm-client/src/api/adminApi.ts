import type { Galaxy } from '../models';
import { parseGalaxy } from '../models';
import { parseJsonPayload } from './protocol';
import type { SectorumApi } from './client';
import { isFailureResponse } from './protocolCodes';

export class AdminApi {
  constructor(private readonly api: SectorumApi) {}

  /**
   * Execute an admin debug menu command via the 'eadmc' backend endpoint.
   * Server-side gated by IsPrivilegedAdmin (chuck/mike + isAdmin).
   */
  async executeDebugCommand(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    command: string,
    data: string,
    sessionGuid: string,
  ): Promise<string> {
    return this.api.command('eadmc', [galaxyId, shipId, sectorNumber, command, data], sessionGuid);
  }

  /**
   * Teleport the current ship to a specific sector (admin only).
   */
  async placeShip(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    sessionGuid: string,
  ): Promise<string> {
    return this.api.command('placeship', [galaxyId, shipId, sectorNumber], sessionGuid);
  }

  /**
   * Assume another player's identity (super-admin only).
   */
  async assumePlayer(
    galaxyId: number,
    loginId: string,
    sessionGuid: string,
  ): Promise<string> {
    return this.api.command('apl', [galaxyId, loginId], sessionGuid);
  }

  /**
   * Check the most recent exturn log.
   */
  async checkExturn(
    galaxyId: number,
    sessionGuid: string,
  ): Promise<string> {
    return this.api.command('checkexturn', [galaxyId], sessionGuid);
  }

  /**
   * Fetch the server error log for a date range.
   */
  async getErrorLog(
    startDate: string,
    endDate: string,
    sessionGuid: string,
  ): Promise<string> {
    return this.api.command('geterrorlog', [startDate, endDate], sessionGuid);
  }

  /**
   * Create a new galaxy.
   */
  async createGalaxy(
    name: string,
    sessionGuid: string,
  ): Promise<string> {
    return this.api.command('creategalaxy', [name], sessionGuid);
  }

  /**
   * Reset the server cache.
   */
  async resetServerCache(
    sessionGuid: string,
  ): Promise<string> {
    return this.api.command('resetservercache', [], sessionGuid);
  }

  /**
   * Load the complete galaxy configuration for the admin editor.
   */
  async getGalaxy(
    galaxyId: number,
    sessionGuid: string,
  ): Promise<Galaxy> {
    const response = await this.api.command('getgalaxy', [galaxyId, 1], sessionGuid);
    if (isFailureResponse(response)) {
      throw new Error('The galaxy configuration could not be loaded.');
    }
    const galaxy = parseGalaxy(parseJsonPayload<unknown>(response));
    if (galaxy.galaxyID !== galaxyId) {
      throw new Error('The galaxy configuration response was invalid.');
    }
    return galaxy;
  }

  /**
   * Update galaxy settings.
   */
  async updateGalaxy(
    data: string,
    sessionGuid: string,
  ): Promise<string> {
    return this.api.command('updategalaxy', [data], sessionGuid);
  }

  /**
   * Clear a specific galaxy's cache.
   */
  async clearGalaxyCache(
    galaxyId: number,
    sessionGuid: string,
  ): Promise<string> {
    return this.api.command('cleargalaxycache', [galaxyId], sessionGuid);
  }

  /**
   * Run an exturn manually for a galaxy.
   */
  async runExturn(
    galaxyId: number,
    sessionGuid: string,
  ): Promise<string> {
    return this.api.command('runexturn', [galaxyId], sessionGuid);
  }

  /**
   * Generate the configured galaxy.
   */
  async runBigBang(
    galaxyId: number,
    sessionGuid: string,
  ): Promise<string> {
    return this.api.command('runbigbang', [galaxyId], sessionGuid);
  }

  /**
   * Delete a galaxy.
   */
  async deleteGalaxy(
    galaxyId: number,
    sessionGuid: string,
  ): Promise<string> {
    return this.api.command('deletegalaxy', [galaxyId], sessionGuid);
  }
}
