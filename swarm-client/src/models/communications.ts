export interface Email {
  emailID: number;
  galaxyID?: number;
  currentInboxID?: number;
  folder: string;
  fromPlayerID: number;
  toPlayerID: number;
  toCorporationID?: number;
  subject: string;
  text: string;
  opened: boolean;
  sendDate: string; // ISO string
  openedDate?: string;
  fromPlayerName: string;
  toPlayerName: string;
  toCorporationName?: string;
}

export interface HailMessage {
  id: string; // React-generated unique ID for transcript iteration
  direction: 'incoming' | 'outgoing' | 'system';
  senderShipID?: number;
  senderPlayerID?: number;
  senderName: string;
  text: string;
  timestamp: number; // For sorting and bounds
}

export interface CompactContact {
  shipID: number;
  ownerID: number;
  name: string;
  isNpc: boolean;
  isAlien: boolean;
  alienClassKey?: string;
  artworkKey?: string;
}

export interface RadioMessage {
  msgID: number;
  fromPlayerID: number;
  toPlayerID: number;
  fromPlayerName: string;
  toPlayerName: string;
  text: string;
  createDateString: string;
}

export interface TavernPost {
  tavernWallMessageID: number;
  tavernPortID: number;
  tavernSource: number;
  authorPlayerID: number;
  authorPlayerName: string;
  message: string;
  postDate?: string;
}


