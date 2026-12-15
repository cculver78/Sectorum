import { describe, expect, it } from 'vitest';
import {
  APP_SOURCE,
  TWALT_SEPARATOR,
  buildCommandPath,
  buildPostCommandBody,
  createAppSource,
  parseJsonPayload,
  unwrapResponseBody,
} from '../api/protocol';
import {
  isFailureResponse,
  isPositiveIntegerResponse,
  isSuccessResponse,
} from '../api/protocolCodes';
import { isCorporationCreationSuccess } from '../state/useCorporationStore';

describe('Sectorum protocol formatting', () => {
  it('sanitizes pipe characters and skips null arguments', () => {
    expect(buildPostCommandBody('test', [1, 'a|b', null, undefined, 'c'])).toBe(
      `test${TWALT_SEPARATOR}1|ab|c`,
    );
  });

  it('builds command URLs with the existing placeholder rules', () => {
    expect(buildCommandPath('/api/', 'getgalaxynames')).toBe('/api/server/Command/getgalaxynames');
    expect(buildCommandPath('/api/', 'getplayer', [42], 'guid')).toBe('/api/server/Command/getplayer/42/guid');
    expect(buildCommandPath('/api/', 'resumesession', [], 'guid')).toBe('/api/server/Command/resumesession/_/guid');
    expect(buildCommandPath('/api/', 'search', ['a b|c'], 'guid', 250)).toBe('/api/server/Command/search/a%20bc/guid/250');
  });

  it('unwraps JSON-encoded protocol strings without changing JSON objects', () => {
    expect(unwrapResponseBody(JSON.stringify('1'))).toBe('1');
    expect(parseJsonPayload<{ userID: number }>(JSON.stringify({ userID: 4 }))).toEqual({ userID: 4 });
  });

  it('keeps the React app-source marker distinct and server-compatible', () => {
    expect(APP_SOURCE).toMatch(/^TW v\d+\.\d+\.\d+ P\(REACT\)$/);
    expect(APP_SOURCE).toContain('TW v');
    expect(APP_SOURCE).toContain('P(REACT)');
    expect(createAppSource('2.1.7', false)).toBe('TW v2.1.7 P(REACT)');
    expect(createAppSource('2.1.7', true)).toBe('TW v2.1.7 P(STEAM)');
  });

  it('normalizes legacy success and failure responses without treating zero as success', () => {
    expect(isFailureResponse('0')).toBe(true);
    expect(isFailureResponse('FAILURE')).toBe(true);
    expect(isSuccessResponse('1')).toBe(true);
    expect(isSuccessResponse('SUCCESS')).toBe(true);
    expect(isPositiveIntegerResponse('12')).toBe(true);
    expect(isPositiveIntegerResponse('0')).toBe(false);
    expect(isSuccessResponse('NOTENOUGHTURNS')).toBe(false);
  });

  it('accepts any positive corporation ID as a successful registration', () => {
    expect(isCorporationCreationSuccess('1')).toBe(true);
    expect(isCorporationCreationSuccess('27')).toBe(true);
    expect(isCorporationCreationSuccess('0')).toBe(false);
    expect(isCorporationCreationSuccess('NAMEALREADYUSED')).toBe(false);
  });
});
