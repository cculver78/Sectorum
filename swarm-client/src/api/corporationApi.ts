import { SectorumApi } from './client';

export class CorporationApi {
  constructor(private readonly api: SectorumApi) {}

  async formCorporation(galaxyId: number, name: string, sessionGuid = ''): Promise<string> {
    return this.api.command('formcorporation', [galaxyId, name], sessionGuid);
  }

  async getCorporationsList(galaxyId: number, sessionGuid = ''): Promise<string> {
    return this.api.command('getcorporationslist', [galaxyId], sessionGuid);
  }

  async sendShareholderInvite(galaxyId: number, corporationId: number, playerName: string, sessionGuid = ''): Promise<string> {
    return this.api.command('sendshareholderinvite', [galaxyId, corporationId, playerName], sessionGuid);
  }

  async getPlayerShareholderInvites(galaxyId: number, sessionGuid = ''): Promise<string> {
    return this.api.command('getplayershareholderinvites', [galaxyId], sessionGuid);
  }

  async answerShareholderInvite(galaxyId: number, corporationId: number, accept: boolean, sessionGuid = ''): Promise<string> {
    return this.api.command('answershareholderinvite', [galaxyId, corporationId, accept ? 1 : 0], sessionGuid);
  }

  async clearShareholderInvite(galaxyId: number, corporationId: number, playerName: string, sessionGuid = ''): Promise<string> {
    return this.api.command('clearshareholderinvite', [galaxyId, corporationId, playerName], sessionGuid);
  }

  async leaveCorporation(galaxyId: number, corporationId: number, playerId: number, sessionGuid = ''): Promise<string> {
    return this.api.command('leavecorporation', [galaxyId, corporationId, playerId], sessionGuid);
  }

  async getCorporationMembers(galaxyId: number, corporationId: number, sessionGuid = ''): Promise<string> {
    return this.api.command('getcorporationmembers', [galaxyId, corporationId], sessionGuid);
  }

  async getCorporationPlanets(galaxyId: number, corporationId: number, sessionGuid = ''): Promise<string> {
    return this.api.command('getcorporationplanets', [galaxyId, corporationId], sessionGuid);
  }

  async getCorporationSectorAssets(galaxyId: number, corporationId: number, sessionGuid = ''): Promise<string> {
    return this.api.command('getcorpfightersandmines', [galaxyId, 0, corporationId], sessionGuid);
  }

  async electNewCeo(galaxyId: number, corporationId: number, newCeoPlayerId: number, sessionGuid = ''): Promise<string> {
    return this.api.command('electnewceo', [galaxyId, corporationId, newCeoPlayerId], sessionGuid);
  }

  async dissolveCorporation(galaxyId: number, corporationId: number, sessionGuid = ''): Promise<string> {
    return this.api.command('dissolvecorporation', [galaxyId, corporationId], sessionGuid);
  }

  async getShipOwnershipApprovals(galaxyId: number, sessionGuid = ''): Promise<string> {
    return this.api.command('getshipownershipapprovals', [galaxyId], sessionGuid);
  }

  async decideShipOwnershipApproval(galaxyId: number, approvalId: number, accept: boolean, sessionGuid = ''): Promise<string> {
    return this.api.command('decideshipownershipapproval', [galaxyId, approvalId, accept ? 1 : 0], sessionGuid);
  }

  async cancelShipOwnershipApproval(galaxyId: number, approvalId: number, sessionGuid = ''): Promise<string> {
    return this.api.command('cancelshipownershipapproval', [galaxyId, approvalId], sessionGuid);
  }
}
