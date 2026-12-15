import { ProtocolCodes, type ProtocolCode } from './protocolCodes';

export const TW_SEPARATOR = '___TW___';
export const TWALT_SEPARATOR = '___TWALT___';
export const APP_VERSION = '2.4.1';
export const APP_SOURCE = `TW v${APP_VERSION} P(SWARM)`;

export function sanitizeArgument(value: unknown): string {
  return String(value).replaceAll('|', '');
}

export function joinArguments(args: readonly unknown[]): string {
  return args
    .filter((value) => value !== null && value !== undefined)
    .map(sanitizeArgument)
    .join('|');
}

export function buildPostCommandBody(type: string, args: readonly unknown[]): string {
  return [type, joinArguments(args)].join(TWALT_SEPARATOR);
}

export function unwrapResponseBody(body: string): string {
  if (typeof body !== 'string') return body;
  try {
    const parsed: unknown = JSON.parse(body);
    return typeof parsed === 'string' ? parsed : body;
  } catch {
    return body;
  }
}

export function parseJsonPayload<T>(body: string): T {
  if (!body) return [] as unknown as T;
  const unwrapped = unwrapResponseBody(body);
  try {
    const parsed: unknown = JSON.parse(unwrapped);
    if (typeof parsed === 'string') {
      return JSON.parse(parsed) as T;
    }
    return parsed as T;
  } catch {
    return [] as unknown as T;
  }
}

export function isProtocolCode(body: string): boolean {
  return Object.values(ProtocolCodes).includes(body as ProtocolCode);
}
