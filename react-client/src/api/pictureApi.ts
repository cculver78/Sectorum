import { API_BASE_URL, type SectorumApi } from './client';
import { parseJsonPayload } from './protocol';
import type { PlayerPictureStatus } from '../models';

export class PictureApi {
  constructor(private readonly api: SectorumApi) {}

  async getPlayerPictureStatus(sessionGuid = ''): Promise<PlayerPictureStatus> {
    const response = await this.api.command('getplayerpicturestatus', [], sessionGuid);
    return parseJsonPayload<PlayerPictureStatus>(response);
  }

  async cancelPendingPicture(sessionGuid = ''): Promise<{ success: boolean; message: string }> {
    const response = await this.api.command('cancelpendingpicture', [], sessionGuid);
    return parseJsonPayload<{ success: boolean; message: string }>(response);
  }

  async uploadPicture(file: File, sessionGuid = ''): Promise<{ success: boolean; message?: string }> {
    const formData = new FormData();
    formData.append('file', file);

    const response = await fetch(`${API_BASE_URL}pictures/upload`, {
      method: 'POST',
      headers: {
        'X-Sectorum-Session': sessionGuid,
      },
      body: formData,
    });

    if (!response.ok) {
      const text = await response.text();
      return { success: false, message: text || `Upload failed with status ${response.status}` };
    }

    try {
      const data = await response.json();
      return data;
    } catch {
      return { success: true };
    }
  }

  getPlayerPictureUrl(userId: number, revision = 0): string {
    return `${API_BASE_URL}pictures/users/${userId}/picture?rev=${revision}`;
  }

  getPrivatePicturePreviewUrl(pictureId: number): string {
    return `${API_BASE_URL}pictures/user/picture/${pictureId}`;
  }

  async getPrivatePictureBlob(pictureId: number, sessionGuid: string): Promise<Blob> {
    const response = await fetch(this.getPrivatePicturePreviewUrl(pictureId), {
      headers: { 'X-Sectorum-Session': sessionGuid },
    });
    if (!response.ok) {
      throw new Error(response.status === 403 ? 'You cannot preview this picture.' : 'Unable to load the private picture preview.');
    }
    return response.blob();
  }
}
