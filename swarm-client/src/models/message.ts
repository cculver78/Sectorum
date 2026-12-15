import { strongUnescape } from '../utils/unescape';

export interface ServerMessage {
  galaxyID: number;
  messageID: string;
  messageType: number;
  fromPlayerID: number;
  toPlayerID: number;
  toPlayerIDs: number[];
  corporationID: number;

  key: string;
  text: string;
  data: string;
  obj?: unknown;

  sectorNumber: number;
  fromSectorNumber: number;
  toSectorNumber: number;
  playerID: number;
  shipID: number;
  fromShipID: number;
  toShipID: number;
  quantity: number;
  price: number;
  portID: number;
  planetID: number;

  shipName: string;
  playerName: string;
  corporationName: string;
}

export function parseServerMessage(data: Record<string, unknown>): ServerMessage {
  return {
    galaxyID: Number(data.galaxyID || 0),
    messageID: String(data.messageID || ''),
    messageType: Number(data.messageType || 0),
    fromPlayerID: Number(data.fromPlayerID || 0),
    toPlayerID: Number(data.toPlayerID || 0),
    toPlayerIDs: Array.isArray(data.toPlayerIDs) ? data.toPlayerIDs.map(Number) : [],
    corporationID: Number(data.corporationID || 0),

    key: String(data.key || ''),
    text: strongUnescape(String(data.text || '')),
    data: String(data.data || ''),
    obj: data.obj,

    sectorNumber: Number(data.sectorNumber || 0),
    fromSectorNumber: Number(data.fromSectorNumber || 0),
    toSectorNumber: Number(data.toSectorNumber || 0),
    playerID: Number(data.playerID || 0),
    shipID: Number(data.shipID || 0),
    fromShipID: Number(data.fromShipID || 0),
    toShipID: Number(data.toShipID || 0),
    quantity: Number(data.quantity || 0),
    price: Number(data.price || 0),
    portID: Number(data.portID || 0),
    planetID: Number(data.planetID || 0),

    shipName: strongUnescape(String(data.shipName || '')),
    playerName: strongUnescape(String(data.playerName || '')),
    corporationName: strongUnescape(String(data.corporationName || '')),
  };
}
