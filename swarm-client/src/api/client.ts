import {
  APP_SOURCE,
  TW_SEPARATOR,
  buildPostCommandBody,
  isProtocolCode,
  parseJsonPayload,
  unwrapResponseBody,
} from './protocol';
import { ProtocolCodes, isFailureResponse, isSessionExpired } from './protocolCodes';
import { MovementApi } from './movementApi';
import { PortApi } from './portApi';
import { PlanetApi } from './planetApi';
import { MapApi } from './mapApi';
import { MessageApi } from './messageApi';
import { CombatApi } from './combatApi';
import { ShipApi } from './shipApi';
import { DeploymentApi } from './deploymentApi';
import { QuestApi } from './questApi';
import { CommunicationsApi } from './communicationsApi';
import { CorporationApi } from './corporationApi';
import { SectorActionsApi } from './sectorActionsApi';
import { AdminApi } from './adminApi';
import { AdventureApi } from './adventureApi';
import { AuthApi } from './authApi';
import { CasinoApi } from './casinoApi';
import { BillingApi } from './billingApi';
import {
  parseGalaxy,
  parseGalaxyActivity,
  parsePlayer,
  parseSector,
  parseShip,
  parseShipClasses,
  parseUser,
  parsePlanetClassInfo,
  parseAlienClass,
  type Galaxy,
  type GalaxyActivity,
  type Player,
  type Sector,
  type Ship,
  type ShipClass,
  type SectorumUser,
  type PlanetClassInfo,
  type AlienClass,
} from '../models';

const DEFAULT_API_BASE = '/api/';
const CLASSIC_PASSWORD_MAX_LENGTH = 25;
const ACCOUNT_PASSWORD_MAX_LENGTH = 100;

function buildGalaxyLogSearchDate(daysBack: number): string {
  const date = new Date();
  date.setDate(date.getDate() - Math.max(0, Math.floor(daysBack)));
  const yyyy = date.getFullYear();
  const mm = String(date.getMonth() + 1).padStart(2, '0');
  const dd = String(date.getDate()).padStart(2, '0');
  const hh = String(date.getHours()).padStart(2, '0');
  const min = String(date.getMinutes()).padStart(2, '0');
  const sec = String(date.getSeconds()).padStart(2, '0');
  return `${yyyy}-${mm}-${dd} ${hh}:${min}:${sec}`;
}

function parseAuthenticatedUserResponse(response: string, message: string): SectorumUser {
  const payload = parseJsonPayload<unknown>(response);
  if (payload === null || typeof payload !== 'object' || Array.isArray(payload)) {
    throw new SectorumApiError(message, response);
  }

  const user = parseUser(payload as Record<string, unknown>);
  if (user.userID <= 0 || !user.sessionGUID) {
    throw new SectorumApiError(message, response);
  }
  return user;
}

export const API_BASE_URL = import.meta.env.VITE_API_BASE_URL || DEFAULT_API_BASE;

export class SectorumApiError extends Error {
  readonly code?: string;
  readonly status?: number;

  constructor(message: string, code?: string, status?: number) {
    super(message);
    this.name = 'SectorumApiError';
    this.code = code;
    this.status = status;
  }
}

export interface UploadResult {
  body: string;
  status: number;
}

type FetchLike = typeof fetch;

export class SectorumApi {
  private readonly fetchImpl: FetchLike;
  readonly movement: MovementApi;
  readonly port: PortApi;
  readonly planet: PlanetApi;
  readonly map: MapApi;
  readonly message: MessageApi;
  readonly combat: CombatApi;
  readonly ship: ShipApi;
  readonly deployment: DeploymentApi;
  readonly quest: QuestApi;
  readonly communications: CommunicationsApi;
  readonly corporation: CorporationApi;
  readonly sectorActions: SectorActionsApi;
  readonly admin: AdminApi;
  readonly adventure: AdventureApi;
  readonly auth: AuthApi;
  readonly casino: CasinoApi;
  readonly billing: BillingApi;

  constructor(
    private readonly baseUrl = API_BASE_URL,
    fetchImpl: FetchLike = globalThis.fetch.bind(globalThis),
  ) {
    this.fetchImpl = fetchImpl;
    this.movement = new MovementApi(this);
    this.port = new PortApi(this);
    this.planet = new PlanetApi(this);
    this.map = new MapApi(this);
    this.message = new MessageApi(this);
    this.combat = new CombatApi(this);
    this.ship = new ShipApi(this);
    this.deployment = new DeploymentApi(this);
    this.quest = new QuestApi(this);
    this.communications = new CommunicationsApi(this);
    this.corporation = new CorporationApi(this);
    this.sectorActions = new SectorActionsApi(this);
    this.admin = new AdminApi(this);
    this.adventure = new AdventureApi(this);
    this.auth = new AuthApi(this);
    this.casino = new CasinoApi(this);
    this.billing = new BillingApi(this);
  }

  private headers(sessionGuid?: string, requestId?: string): HeadersInit {
    return {
      'Content-Type': 'text/json',
      'App-Source': APP_SOURCE,
      ...(sessionGuid ? { 'X-Sectorum-Session': sessionGuid } : {}),
      ...(requestId ? { 'X-Sectorum-Request-Id': requestId } : {}),
    };
  }

  private async send(path: string, init: RequestInit = {}): Promise<string> {
    const controller = new AbortController();
    const timeoutId = globalThis.setTimeout(() => controller.abort(), 30_000);

    try {
      const requestInit: RequestInit = {
        ...init,
        credentials: 'omit',
        signal: init.signal ?? controller.signal,
      };

      // GET requests are public, cacheable endpoints. Authenticated game
      // commands are always sent as POST below.
      if (!requestInit.method || requestInit.method.toUpperCase() === 'GET') {
        requestInit.cache = 'no-store';
      }

      const response = await this.fetchImpl(path, requestInit);

      const body = await response.text();
      if (!response.ok) {
        throw new SectorumApiError(
          `Sectorum request failed with HTTP ${response.status}.`,
          ProtocolCodes.FAILURE,
          response.status,
        );
      }

      return unwrapResponseBody(body);
    } catch (error) {
      if (error instanceof SectorumApiError) {
        throw error;
      }
      throw new SectorumApiError(
        error instanceof Error && error.name === 'AbortError'
          ? 'The Sectorum server did not respond within 30 seconds.'
          : 'The Sectorum server could not be reached.',
        ProtocolCodes.INTERNET_CONNECTION_UNAVAILABLE,
      );
    } finally {
      globalThis.clearTimeout(timeoutId);
    }
  }

  private readonly activeRequests = new Map<string, string>();
  private readonly inFlightRequests = new Map<string, Promise<string>>();

  private requestKey(type: string, args: readonly unknown[], sessionGuid: string): string {
    return JSON.stringify({ type: type.toLowerCase(), args, sessionGuid });
  }

  private getRequestId(key: string): string {
    if (this.activeRequests.has(key)) {
      return this.activeRequests.get(key)!;
    }
    const newId = globalThis.crypto?.randomUUID
      ? globalThis.crypto.randomUUID().replace(/-/g, '')
      : `${Date.now().toString(36)}${Math.random().toString(36).slice(2)}`;
    this.activeRequests.set(key, newId);
    return newId;
  }

  private executeCommand(
    type: string,
    args: readonly unknown[],
    sessionGuid: string,
    requestId?: string,
  ): Promise<string> {
    const key = this.requestKey(type, args, sessionGuid);
    const inFlightKey = `${key}|${requestId ?? 'automatic'}`;
    const existingRequest = this.inFlightRequests.get(inFlightKey);
    if (existingRequest) {
      return existingRequest;
    }

    const effectiveRequestId = requestId || this.getRequestId(key);
    const path = `${this.baseUrl.replace(/\/+$/, '')}/server/Command`;
    const request = (async () => {
      try {
        const result = await this.send(path, {
          method: 'POST',
          headers: this.headers(sessionGuid, effectiveRequestId),
          body: buildPostCommandBody(type, args),
        });

        this.activeRequests.delete(key);
        if (isSessionExpired(result)) {
          throw new SectorumApiError('Your Sectorum session has expired.', result);
        }
        if (result === ProtocolCodes.ADVANCED_INTERFACE_UNAUTHORIZED) {
          throw new SectorumApiError(this.messageForCode(result), result);
        }
        return result;
      } catch (error) {
        if (!(error instanceof SectorumApiError && error.code === ProtocolCodes.INTERNET_CONNECTION_UNAVAILABLE)) {
          this.activeRequests.delete(key);
        }
        throw error;
      } finally {
        this.inFlightRequests.delete(inFlightKey);
      }
    })();

    this.inFlightRequests.set(inFlightKey, request);
    return request;
  }

  async command(
    type: string,
    args: readonly unknown[] = [],
    sessionGuid = '',
    throttle = 0,
    bypassCache = false,
    requestId?: string
  ): Promise<string> {
    void throttle;
    void bypassCache;
    return this.executeCommand(type, args, sessionGuid, requestId);
  }

  async postCommand(
    type: string,
    sessionGuid: string,
    args: readonly unknown[] = [],
    requestId?: string
  ): Promise<string> {
    return this.executeCommand(type, args, sessionGuid, requestId);
  }

  async getSeedForLoginId(loginId: string): Promise<string> {
    const response = await this.command('getseedforloginid', [loginId.toLowerCase()]);
    if (
      response === ProtocolCodes.FAILURE ||
      response === ProtocolCodes.INVALID_APP_SOURCE ||
      response === ProtocolCodes.INTERNET_CONNECTION_UNAVAILABLE
    ) {
      throw new SectorumApiError('Invalid login credentials.', response);
    }
    return response;
  }

  async login(loginId: string, password: string): Promise<SectorumUser> {
    const normalizedLoginId = loginId.trim();
    const path = `${this.baseUrl.replace(/\/+$/, '')}/server/Login`;
    const sendLogin = (candidatePassword: string) => this.send(path, {
      method: 'POST',
      headers: this.headers(),
      body: `${normalizedLoginId}${TW_SEPARATOR}${candidatePassword}`,
    });

    let response = await sendLogin(password);

    // Flutter's classic login field enforced a 25-character maximum. Accounts
    // historically created or changed there may therefore use only the first
    // 25 characters,
    // even when a longer generated value was pasted into the field. Always try
    // the complete password first so modern long passwords retain full entropy.
    if (
      response === ProtocolCodes.FAILURE &&
      password.length > CLASSIC_PASSWORD_MAX_LENGTH &&
      password.length <= ACCOUNT_PASSWORD_MAX_LENGTH
    ) {
      response = await sendLogin(password.slice(0, CLASSIC_PASSWORD_MAX_LENGTH));
    }

    if (isProtocolCode(response)) {
      throw new SectorumApiError(this.messageForCode(response), response);
    }
    return parseAuthenticatedUserResponse(response, 'Login returned an invalid session.');
  }

  async resumeSession(sessionGuid: string): Promise<SectorumUser> {
    const response = await this.command('resumesession', [], sessionGuid);
    if (response === ProtocolCodes.FAILURE || response === ProtocolCodes.SESSION_EXPIRED) {
      throw new SectorumApiError('Your Sectorum session has expired.', response);
    }
    if (response === ProtocolCodes.ADVANCED_INTERFACE_UNAUTHORIZED) {
      throw new SectorumApiError(this.messageForCode(response), response);
    }
    return parseAuthenticatedUserResponse(response, 'Session resume returned invalid user data.');
  }

  async attemptGoogleLogin(idToken: string): Promise<SectorumUser> {
    const path = `${this.baseUrl.replace(/\/+$/, '')}/server/GoogleLogin`;
    const response = await this.send(path, {
      method: 'POST',
      headers: this.headers(),
      body: idToken,
    });

    if (response === ProtocolCodes.INTERNET_CONNECTION_UNAVAILABLE) {
      throw new SectorumApiError('Unable to complete transaction. Server may be down.', response);
    }
    if (response === ProtocolCodes.GOOGLE_SIGN_IN_NOT_CONFIGURED) {
      throw new SectorumApiError('Google sign-in is not configured yet.', response);
    }
    if (response === ProtocolCodes.ACCOUNT_BANNED) {
      throw new SectorumApiError('Your account has been banned.', response);
    }
    if (response === ProtocolCodes.INVALID_GOOGLE_TOKEN) {
      throw new SectorumApiError('Google could not verify this sign-in. Please try again.', response);
    }
    if (response === ProtocolCodes.GOOGLE_ACCOUNT_SETUP_FAILED) {
      throw new SectorumApiError('Google was verified, but Sectorum could not finish setting up your account.', response);
    }
    if (response === ProtocolCodes.ADVANCED_INTERFACE_UNAUTHORIZED) {
      throw new SectorumApiError(this.messageForCode(response), response);
    }
    if (response === ProtocolCodes.FAILURE || response === ProtocolCodes.INVALID_APP_SOURCE) {
      throw new SectorumApiError('Google sign-in could not be completed by the server.', response);
    }

    return parseAuthenticatedUserResponse(response, 'Google sign-in failed. Please try again.');
  }

  async getGalaxies(sessionGuid = ''): Promise<Galaxy[]> {
    const response = await this.command('getgalaxynames', [], sessionGuid);
    if (isFailureResponse(response) || isProtocolCode(response.trim())) {
      throw new SectorumApiError('The galaxy list could not be loaded.', response);
    }
    return parseJsonPayload<unknown[]>(response).map(parseGalaxy);
  }

  /** Load the active galaxy configuration, including turn-cost properties. */
  async getGalaxy(galaxyId: number, sessionGuid: string): Promise<Galaxy> {
    const response = await this.command('getgalaxy', [galaxyId, 1], sessionGuid);
    if (isFailureResponse(response) || isProtocolCode(response.trim())) {
      throw new SectorumApiError('Galaxy configuration could not be loaded.', response);
    }

    const galaxy = parseGalaxy(parseJsonPayload<unknown>(response));
    if (galaxy.galaxyID !== galaxyId) {
      throw new SectorumApiError('Galaxy configuration response was invalid.', response);
    }
    return galaxy;
  }

  /** Record the commander's public arrival activity and refresh active-player state. */
  async playerLaunchedGalaxy(galaxyId: number, sessionGuid: string): Promise<string> {
    return this.command('playerlaunchedgalaxy', [galaxyId], sessionGuid);
  }

  /** Remove the commander from the server's active-player cache before leaving. */
  async playerLeftGalaxy(galaxyId: number, sessionGuid: string): Promise<string> {
    return this.command('playerleftgalaxy', [galaxyId], sessionGuid);
  }

  async getPublicGalaxyActivity(sessionGuid = ''): Promise<GalaxyActivity[]> {
    const activities: GalaxyActivity[] = [];
    let lastMessageSeen = 0;

    // Older API deployments return the first 50 unseen rows, while the
    // corrected endpoint returns the newest 50 for an initial request. Page
    // through both shapes so the beta client can recover the current feed
    // before the backend deployment is refreshed.
    for (let page = 0; page < 20; page += 1) {
      const response = await this.command(
        'getgalaxylogmessages',
        [0, lastMessageSeen, 0],
        sessionGuid,
        0,
        true,
      );
      if (response === ProtocolCodes.FAILURE) {
        throw new SectorumApiError('Recent activity could not be loaded.', response);
      }

      const pageActivities = parseJsonPayload<unknown[]>(response).map(parseGalaxyActivity);
      activities.push(...pageActivities);

      if (pageActivities.length < 50) break;

      const nextLastMessageSeen = Math.max(...pageActivities.map((activity) => activity.galaxyLogID));
      if (nextLastMessageSeen <= lastMessageSeen) break;
      lastMessageSeen = nextLastMessageSeen;
    }

    return activities;
  }

  async getServerVersion(): Promise<string> {
    try {
      return await this.command('getserverversion');
    } catch {
      return '';
    }
  }

  async validateGalaxyPassword(
    galaxyId: number,
    encryptedPassword: string,
    sessionGuid: string,
  ): Promise<string> {
    return this.postCommand('validategalaxypassword', sessionGuid, [galaxyId, encryptedPassword]);
  }

  async joinGalaxy(
    galaxyId: number,
    playerName: string,
    shipName: string,
    encryptedPassword: string,
    originStory: string,
    sessionGuid: string,
  ): Promise<string> {
    return this.postCommand('joingalaxy', sessionGuid, [
      galaxyId,
      `${playerName}${TW_SEPARATOR}${playerName}`,
      shipName,
      encryptedPassword,
      originStory,
    ]);
  }

  async getPlayer(galaxyId: number, sessionGuid: string): Promise<Player> {
    const response = await this.command('getplayer', [galaxyId], sessionGuid);
    if (!response || response.toLowerCase() === 'failure') {
      throw new SectorumApiError('Player data could not be loaded.', response);
    }
    return parsePlayer(parseJsonPayload<Record<string, unknown>>(response));
  }

  async getNewsSinceLastLogin(galaxyId: number, sessionGuid: string): Promise<GalaxyActivity[]> {
    const response = await this.postCommand('newssincelastlogin', sessionGuid, [galaxyId]);
    if (isFailureResponse(response)) {
      throw new SectorumApiError('Login activity could not be loaded.', response);
    }

    const payload = parseJsonPayload<unknown>(response);
    return Array.isArray(payload) ? payload.map(parseGalaxyActivity) : [];
  }

  async getPersonalNews(galaxyId: number, daysBack: number, sessionGuid: string): Promise<GalaxyActivity[]> {
    const response = await this.postCommand('searchgalaxylog', sessionGuid, [
      galaxyId,
      buildGalaxyLogSearchDate(daysBack),
      'PersonalNews',
    ]);
    if (isFailureResponse(response)) {
      throw new SectorumApiError('Personal news could not be loaded.', response);
    }

    const payload = parseJsonPayload<unknown>(response);
    return Array.isArray(payload) ? payload.map(parseGalaxyActivity) : [];
  }

  async getPlayerPlanets(galaxyId: number, sessionGuid: string): Promise<string> {
    return this.command('getplayerplanets', [galaxyId], sessionGuid);
  }

  async getPlayerFightersAndMines(galaxyId: number, sessionGuid: string): Promise<string> {
    return this.command('getplayerfightersandmines', [galaxyId], sessionGuid);
  }

  async getPlayerList(galaxyId: number, sessionGuid = ''): Promise<Player[]> {
    const response = await this.command('getplayerlist', [galaxyId], sessionGuid);
    if (!response || response.toLowerCase() === 'failure') {
      return [];
    }
    const data = parseJsonPayload<Record<string, unknown>[]>(response);
    return data.map((p) => parsePlayer(p));
  }

  async getShipClasses(galaxyId: number, sessionGuid: string): Promise<Record<string, ShipClass>> {
    const response = await this.command('getshipclasses', [galaxyId], sessionGuid);
    if (response === ProtocolCodes.FAILURE) {
      throw new SectorumApiError('Ship class data could not be loaded.', response);
    }
    return parseShipClasses(parseJsonPayload<Record<string, unknown>>(response));
  }

  async getAlienClasses(galaxyId: number, sessionGuid: string): Promise<Record<string, AlienClass>> {
    const response = await this.command('getalienclasses', [galaxyId], sessionGuid);
    if (response === ProtocolCodes.FAILURE) {
      throw new SectorumApiError('Alien class data could not be loaded.', response);
    }
    const dataObj = parseJsonPayload<Record<string, unknown>>(response);
    const result: Record<string, AlienClass> = {};
    for (const data of Object.values(dataObj)) {
      if (typeof data !== 'object' || data === null) continue;
      const ac = parseAlienClass(data as Record<string, unknown>);
      result[ac.alienClassKey] = ac;
    }
    return result;
  }

  async getPlanetClasses(galaxyId: number, sessionGuid: string): Promise<Record<string, PlanetClassInfo>> {
    const response = await this.command('getplanetclasses', [galaxyId], sessionGuid);
    if (response === ProtocolCodes.FAILURE) {
      throw new SectorumApiError('Planet class data could not be loaded.', response);
    }
    const dataObj = parseJsonPayload<Record<string, unknown>>(response);
    const result: Record<string, PlanetClassInfo> = {};
    for (const data of Object.values(dataObj)) {
      if (typeof data !== 'object' || data === null) continue;
      const pc = parsePlanetClassInfo(data as Record<string, unknown>);
      result[pc.classKey] = pc;
    }
    return result;
  }

  async getSector(
    galaxyId: number,
    sectorNumber: number,
    sessionGuid: string,
  ): Promise<Sector> {
    const response = await this.command('getsector', [galaxyId, sectorNumber], sessionGuid);
    if (response === ProtocolCodes.FAILURE) {
      throw new SectorumApiError('Sector data could not be loaded.', response);
    }
    return parseSector(parseJsonPayload<Record<string, unknown>>(response));
  }

  async getShipsInSector(
    galaxyId: number,
    sectorNumber: number,
    includeShipsAtPort: boolean,
    includeShipsOnPlanets: boolean,
    includeShipsInSpace: boolean,
    sessionGuid: string,
  ): Promise<Ship[]> {
    const response = await this.command(
      'getshipsinsector',
      [
        galaxyId,
        sectorNumber,
        includeShipsAtPort ? 1 : 0,
        includeShipsOnPlanets ? 1 : 0,
        includeShipsInSpace ? 1 : 0,
      ],
      sessionGuid,
    );
    if (response === ProtocolCodes.FAILURE) {
      throw new SectorumApiError('Failed to load ships in sector.', response);
    }
    const list = parseJsonPayload<unknown[]>(response);
    return Array.isArray(list) ? list.map(parseShip).filter((ship) => !ship.cloaked) : [];
  }

  async runGravityScanner(
    galaxyId: number,
    shipId: number,
    targetSectorNumber: number,
    sessionGuid: string,
  ): Promise<string> {
    return this.command(
      'rungravityscanner',
      [galaxyId, shipId, targetSectorNumber],
      sessionGuid,
    );
  }

  async scanShip(
    galaxyId: number,
    sourceShipId: number,
    targetShipId: number,
    sessionGuid: string,
  ): Promise<string> {
    return this.command(
      'scanship',
      [galaxyId, sourceShipId, targetShipId],
      sessionGuid,
    );
  }

  async buyShipInventoryItem(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    itemKey: string,
    amountToBuy: number,
    sessionGuid: string,
  ): Promise<string> {
    return this.command(
      'buyshipinventoryitem',
      [galaxyId, shipId, sectorNumber, itemKey, amountToBuy],
      sessionGuid,
    );
  }

  async sellShipInventoryItem(
    galaxyId: number,
    shipId: number,
    inventoryId: number,
    sellPrice: number,
    amountToSell: number,
    sessionGuid: string,
  ): Promise<string> {
    return this.command(
      'sellshipinventoryitem',
      [galaxyId, shipId, inventoryId, sellPrice, amountToSell],
      sessionGuid,
    );
  }

  async alienTradeGoodPurchased(
    galaxyId: number,
    playerShipId: number,
    alienShipId: number,
    sessionGuid: string,
  ): Promise<string> {
    return this.command(
      'alientradegoodpurchased',
      [galaxyId, playerShipId, alienShipId],
      sessionGuid,
    );
  }

  async jettisonCargo(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    itemKey: 'fuel' | 'organics' | 'equipment' | 'colonists',
    amount: number,
    sessionGuid: string,
  ): Promise<string> {
    return this.command(
      'jettisoncargo',
      [galaxyId, shipId, sectorNumber, itemKey, 0, amount],
      sessionGuid,
    );
  }

  async upload(path: string, file: File, sessionGuid: string): Promise<UploadResult> {
    const form = new FormData();
    form.append('file', file, file.name);
    const response = await this.fetchImpl(`${this.baseUrl.replace(/\/+$/, '')}/${path.replace(/^\/+/, '')}`, {
      method: 'POST',
      credentials: 'omit',
      headers: { 'App-Source': APP_SOURCE, 'X-Sectorum-Session': sessionGuid },
      body: form,
    });
    return { body: await response.text(), status: response.status };
  }

  private messageForCode(code: string): string {
    switch (code) {
      case ProtocolCodes.ACCOUNT_BANNED:
        return 'Your account has been banned.';
      case ProtocolCodes.EMAIL_NOT_VERIFIED:
        return 'Please verify your email before logging in.';
      case ProtocolCodes.PASSWORD_LOCKED_OUT:
        return 'Too many password attempts. Try again in five minutes.';
      case ProtocolCodes.INVALID_APP_SOURCE:
        return 'The beta client was rejected by the server application-source check.';
      case ProtocolCodes.ADVANCED_INTERFACE_UNAUTHORIZED:
        return 'This account is not authorized to use the SWARM interface.';
      case ProtocolCodes.LOGIN_ALREADY_EXISTS:
        return 'Login ID already exists.';
      default:
        return 'Invalid login credentials.';
    }
  }
}

export const sectorumApi = new SectorumApi();
