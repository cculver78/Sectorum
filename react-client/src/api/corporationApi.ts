import { API_BASE_URL, type SectorumApi } from './client';
import { parseJsonPayload } from './protocol';
import type { AccountLogoStatus } from '../models';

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

  async getAccountLogoStatus(galaxyId?: number, playerId?: number, sessionGuid = ''): Promise<AccountLogoStatus> {
    const args: (string | number)[] = [];
    if (galaxyId !== undefined && galaxyId > 0) {
      args.push(galaxyId);
      if (playerId !== undefined && playerId > 0) {
        args.push(playerId);
      }
    }
    const response = await this.api.command('getaccountlogostatus', args, sessionGuid);
    return parseJsonPayload<AccountLogoStatus>(response);
  }

  async applyLogoToCorporation(galaxyId: number, corporationId: number, sessionGuid = ''): Promise<string> {
    return this.api.command('applylogotocorporation', [galaxyId, corporationId], sessionGuid);
  }

  async removeLogoFromCorporation(galaxyId: number, corporationId: number, sessionGuid = ''): Promise<string> {
    return this.api.command('removelogofromcorporation', [galaxyId, corporationId], sessionGuid);
  }

  async deleteAccountLogo(galaxyId?: number, playerId?: number, sessionGuid = ''): Promise<string> {
    const args: (string | number)[] = [];
    if (galaxyId !== undefined && galaxyId > 0) {
      args.push(galaxyId);
      if (playerId !== undefined && playerId > 0) {
        args.push(playerId);
      }
    }
    return this.api.command('deleteaccountlogo', args, sessionGuid);
  }

  async uploadLogo(file: File, galaxyId: number, sessionGuid = ''): Promise<{ success: boolean; message?: string; moderationStatus?: string }> {
    const formData = new FormData();
    formData.append('file', file);
    formData.append('galaxyId', String(galaxyId));

    const response = await fetch(`${API_BASE_URL}logos/upload?galaxyId=${encodeURIComponent(String(galaxyId))}`, {
      method: 'POST',
      headers: {
        'X-Sectorum-Session': sessionGuid,
        'X-Sectorum-GalaxyID': String(galaxyId),
      },
      body: formData,
    });

    if (!response.ok) {
      const body = await response.text();
      const contentType = response.headers.get('content-type')?.toLowerCase() || '';
      const isHtml = contentType.includes('text/html') || /<(?:!doctype\s+html|html)\b/i.test(body);

      if (isHtml) {
        const message = response.status === 404
          ? 'Logo upload endpoint was not found. Check the API address and make sure the matching backend is deployed.'
          : `Logo upload failed with HTTP ${response.status}; the server returned an HTML error page.`;
        return { success: false, message };
      }

      let message = body.trim();
      if (contentType.includes('application/json') && message) {
        try {
          const data = JSON.parse(message);
          message = data.message || data.Message || data.error || message;
        } catch {
          // Keep a bounded plain-text message if the server sent malformed JSON.
        }
      }
      return {
        success: false,
        message: message.slice(0, 300) || `Upload failed with status ${response.status}`,
      };
    }

    const data = await response.json();
    return {
      success: true,
      moderationStatus: data.moderationStatus,
      message: data.message,
    };
  }

  async getUserLogoBlob(galaxyId?: number, sessionGuid = ''): Promise<Blob | null> {
    const headers: Record<string, string> = {
      'X-Sectorum-Session': sessionGuid,
    };
    if (galaxyId && galaxyId > 0) {
      headers['X-Sectorum-GalaxyID'] = String(galaxyId);
    }
    const url = galaxyId ? `${API_BASE_URL}logos/user/logo?galaxyId=${encodeURIComponent(String(galaxyId))}` : `${API_BASE_URL}logos/user/logo`;
    const response = await fetch(url, {
      method: 'GET',
      headers,
    });
    if (!response.ok) {
      return null;
    }
    return response.blob();
  }
}
