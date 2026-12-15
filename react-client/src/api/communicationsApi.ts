import { SectorumApi } from './client';

export class CommunicationsApi {
  constructor(private readonly api: SectorumApi) {}

  async sendHail(
    galaxyId: number,
    sourceShipId: number,
    targetShipId: number,
    text: string,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'sendhail',
      [galaxyId, sourceShipId, targetShipId, text],
      sessionGuid
    );
  }

  async sendEmail(
    galaxyId: number,
    toPlayerName: string,
    toCorporationName: string,
    subject: string,
    text: string,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'sendemail',
      [galaxyId, toPlayerName, toCorporationName, subject, text],
      sessionGuid
    );
  }

  async getEmailForPlayer(
    galaxyId: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command('getemailforplayer', [galaxyId], sessionGuid);
  }

  async deleteEmail(
    galaxyId: number,
    emailId: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command('deleteemail', [galaxyId, emailId], sessionGuid);
  }

  async setEmailOpenStatus(
    galaxyId: number,
    emailId: number,
    opened: boolean,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'setemailopenstatus',
      [galaxyId, emailId, opened ? 1 : 0],
      sessionGuid
    );
  }

  // --- Subspace Radio / Chat ---

  async sendChatMessage(
    galaxyId: number,
    fromPlayerId: number,
    toPlayerId: number,
    text: string,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'sendchatmessage',
      [galaxyId, fromPlayerId, toPlayerId, text],
      sessionGuid
    );
  }

  async getChatMessages(
    galaxyId: number,
    lastChatMessageSeenId: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'getchatmessages',
      [galaxyId, lastChatMessageSeenId],
      sessionGuid
    );
  }

  // --- Tavern Wall ---

  async getTavernWallMessages(
    galaxyId: number,
    tavernPortId: number,
    tavernSource: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'gettavernwallmessages',
      [galaxyId, tavernPortId, tavernSource],
      sessionGuid
    );
  }

  async postTavernWallMessage(
    galaxyId: number,
    tavernPortId: number,
    tavernSource: number,
    message: string,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'posttavernwallmessage',
      [galaxyId, tavernPortId, tavernSource, message],
      sessionGuid
    );
  }

  async deleteTavernWallMessage(
    galaxyId: number,
    tavernWallMessageId: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'deletetavernwallmessage',
      [galaxyId, tavernWallMessageId],
      sessionGuid
    );
  }
}

