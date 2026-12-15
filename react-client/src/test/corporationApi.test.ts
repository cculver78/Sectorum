import { afterEach, describe, expect, it, vi } from 'vitest';
import { API_BASE_URL, type SectorumApi } from '../api/client';
import { CorporationApi } from '../api/corporationApi';

describe('CorporationApi logo uploads', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('normalizes the API base path and summarizes an HTML 404 response', async () => {
    const html404 = '<!DOCTYPE html><html><body><h2>404 - File or directory not found.</h2></body></html>';
    const fetchMock = vi.fn().mockResolvedValue({
      ok: false,
      status: 404,
      headers: new Headers({ 'content-type': 'text/html' }),
      text: async () => html404,
    } as Response);
    vi.stubGlobal('fetch', fetchMock);

    const api = new CorporationApi({} as SectorumApi);
    const result = await api.uploadLogo(new File(['logo'], 'logo.png', { type: 'image/png' }), 5, 'session');

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL.replace(/\/+$/, '')}/logos/upload?galaxyId=5`);
    expect(result.success).toBe(false);
    expect(result.message).toContain('Logo upload endpoint was not found');
    expect(result.message).not.toContain('<!DOCTYPE html>');
  });
});
