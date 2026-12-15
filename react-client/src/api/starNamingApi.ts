import type { SectorumApi } from './client';
import { ProtocolCodes } from './protocolCodes';
import { parseJsonPayload } from './protocol';

export interface NamedStar {
  NamedStarID: number;
  DecorativeStarID: number;
  CustomName: string;
  ModerationStatus: string;
  OriginalName: string;
  Col: number;
  Row: number;
  SubColOffset: number;
  SubRowOffset: number;
  SpectralClass: string;
  CreatedDate: string;
}

export interface StarNamingStatus {
  creditsAvailable: number;
  activeNamedStars: NamedStar[];
}

export class StarNamingApi {
  constructor(private readonly api: SectorumApi) {}

  async getStatus(galaxyId: number, sessionGuid: string): Promise<StarNamingStatus> {
    const response = await this.api.postCommand('getstarnamingstatus', sessionGuid, [galaxyId]);
    if (response === ProtocolCodes.FAILURE) {
      throw new Error('Failed to load star naming status.');
    }
    return parseJsonPayload<StarNamingStatus>(response);
  }

  async nameAStar(
    galaxyId: number,
    decorativeStarId: number,
    customName: string,
    sessionGuid: string,
    idempotentId?: string,
  ): Promise<void> {
    const response = await this.api.postCommand(
      'nameastar',
      sessionGuid,
      [galaxyId, decorativeStarId, customName],
      idempotentId,
    );

    if (response === ProtocolCodes.INSUFFICIENT_STAR_NAMING_CREDITS) {
      throw new Error('Insufficient star naming credits.');
    } else if (response === ProtocolCodes.STAR_ALREADY_CLAIMED) {
      throw new Error('This star has already been named.');
    } else if (response === ProtocolCodes.STAR_NAME_ALREADY_EXISTS) {
      throw new Error('A star in this galaxy already has that name.');
    } else if (response === ProtocolCodes.INVALID_STAR_NAME) {
      throw new Error('Invalid star name.');
    } else if (response === ProtocolCodes.STAR_NAMING_GALAXY_CLOSED) {
      throw new Error('Star naming is unavailable in this galaxy.');
    } else if (response === ProtocolCodes.GALAXY_LOCKED_FOR_BILLING) {
      throw new Error('Star naming is paused while this galaxy is locked for billing.');
    } else if (response === ProtocolCodes.STAR_NOT_FOUND) {
      throw new Error('This decorative star is no longer available.');
    } else if (response === ProtocolCodes.SYSTEM_BUSY) {
      throw new Error('Star naming is busy. Please try again.');
    } else if (response !== ProtocolCodes.SUCCESS) {
      throw new Error('Failed to name star.');
    }
  }
}
