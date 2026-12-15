import { SectorumApi } from './client';
import { parseJsonPayload } from './protocol';
import { parsePveContractBoardData, type PveContractBoardData } from '../models/pveContract';

export class PortApi {
  constructor(private readonly api: SectorumApi) {}

  async dockShip(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    portId: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command('dockship', [galaxyId, shipId, sectorNumber, portId], sessionGuid);
  }

  async disembarkShip(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    portId: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command('disembarkship', [galaxyId, shipId, sectorNumber, portId], sessionGuid);
  }

  async grantCommission(galaxyId: number, sessionGuid = ''): Promise<string> {
    return this.api.command('grantcommission', [galaxyId], sessionGuid);
  }

  async getPortTradeQuote(
    galaxyId: number,
    shipId: number,
    portId: number,
    sectorNumber: number,
    goodsType: string,
    quantity: number,
    buying: boolean,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'getporttradequote',
      [galaxyId, shipId, portId, sectorNumber, goodsType, quantity, buying ? 1 : 0],
      sessionGuid,
    );
  }

  async makeBuyFromPortOffer(
    galaxyId: number,
    shipId: number,
    portId: number,
    sectorNumber: number,
    goodsType: string,
    quantity: number,
    totalPrice: number,
    sessionGuid = '',
    requestId?: string,
    quoteVersion = '',
  ): Promise<string> {
    return this.api.command(
      'makebuyfromportoffer',
      [galaxyId, shipId, portId, sectorNumber, goodsType, quantity, totalPrice, requestId ?? '', quoteVersion],
      sessionGuid,
      0,
      false,
      requestId,
    );
  }

  async makeSellToPortOffer(
    galaxyId: number,
    shipId: number,
    portId: number,
    sectorNumber: number,
    goodsType: string,
    quantity: number,
    totalPrice: number,
    sessionGuid = '',
    requestId?: string,
    quoteVersion = '',
  ): Promise<string> {
    return this.api.command(
      'makeselltoportoffer',
      [galaxyId, shipId, portId, sectorNumber, goodsType, quantity, totalPrice, requestId ?? '', quoteVersion],
      sessionGuid,
      0,
      false,
      requestId,
    );
  }

  async buyInventoryItem(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    itemKey: string,
    amountToBuy: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'buyinventoryitem',
      [galaxyId, shipId, sectorNumber, itemKey, amountToBuy],
      sessionGuid,
    );
  }

  async sellInventoryItem(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    portId: number,
    inventoryId: number,
    amountToSell: number,
    sessionGuid = '',
    requestId?: string,
  ): Promise<string> {
    return this.api.command(
      'sellinventoryitem',
      [galaxyId, shipId, sectorNumber, portId, inventoryId, amountToSell],
      sessionGuid,
      0,
      false,
      requestId,
    );
  }

  async buyShip(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    shipClassKey: string,
    withTradeIn: boolean,
    newShipName: string,
    sessionGuid = '',
    transferItems = true,
  ): Promise<string> {
    return this.api.command(
      'buyship',
      [galaxyId, shipId, sectorNumber, shipClassKey, withTradeIn ? 1 : 0, newShipName, transferItems ? 1 : 0],
      sessionGuid,
    );
  }

  async sellShip(
    galaxyId: number,
    shipIdToSell: number,
    sectorNumber: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'sellship',
      [galaxyId, shipIdToSell, sectorNumber],
      sessionGuid,
    );
  }

  async repairShip(
    galaxyId: number,
    shipIdToRepair: number,
    sectorNumber: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'repairship',
      [galaxyId, shipIdToRepair, sectorNumber],
      sessionGuid,
    );
  }

  // --- Void Market ---

  async voidMarketGetData(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'voidmarketgetdata',
      [galaxyId, shipId, sectorNumber],
      sessionGuid,
    );
  }

  async voidMarketCreateListing(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    inventoryId: number,
    quantity: number,
    price: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'voidmarketcreatelisting',
      [galaxyId, shipId, sectorNumber, inventoryId, quantity, price],
      sessionGuid,
    );
  }

  async voidMarketPurchaseListing(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    listingId: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'voidmarketpurchaselisting',
      [galaxyId, shipId, sectorNumber, listingId],
      sessionGuid,
    );
  }

  async voidMarketCollectPayouts(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'voidmarketcollectpayouts',
      [galaxyId, shipId, sectorNumber],
      sessionGuid,
    );
  }

  async voidMarketLeaveTip(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    message: string,
    isAnonymous: boolean,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'voidmarketleavetip',
      [galaxyId, shipId, sectorNumber, message, isAnonymous ? 1 : 0],
      sessionGuid,
    );
  }

  // --- Repo Depot ---

  async getRepoItems(
    galaxyId: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'getrepoitems',
      [galaxyId],
      sessionGuid,
    );
  }

  async buyRepoItem(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    portId: number,
    itemKey: string,
    amountToBuy: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'buyrepoitem',
      [galaxyId, shipId, sectorNumber, portId, itemKey, amountToBuy],
      sessionGuid,
    );
  }

  // --- Artifact Exchange ---

  async getArtifactExchangeInventory(
    galaxyId: number,
    shipId: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'getartifactexchangeinventory',
      [galaxyId, shipId],
      sessionGuid,
    );
  }

  async sellArtifact(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    portId: number,
    inventoryId: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'sellartifact',
      [galaxyId, shipId, sectorNumber, portId, inventoryId],
      sessionGuid,
    );
  }

  async getItemRecoveries(
    galaxyId: number,
    shipId: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'getitemrecoveries',
      [galaxyId, shipId],
      sessionGuid,
    );
  }

  async purchaseItemRecovery(
    galaxyId: number,
    shipId: number,
    recoveryId: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'purchaseitemrecovery',
      [galaxyId, shipId, recoveryId],
      sessionGuid,
    );
  }

  // --- Bank (Beetleguse Savings) ---

  async transactWithBank(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    portId: number,
    action: string,
    amountToMove: number,
    destinationPlayerId: number = 0,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'transactwithbank',
      [galaxyId, shipId, sectorNumber, portId, action, amountToMove, destinationPlayerId],
      sessionGuid,
    );
  }

  // --- Police (Imperial Police HQ) ---

  async getActiveBounties(
    galaxyId: number,
    myBountiesOnly: boolean,
    targettingMeOnly: boolean,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'getactivebounties',
      [galaxyId, myBountiesOnly ? 1 : 0, targettingMeOnly ? 1 : 0],
      sessionGuid,
    );
  }

  async postBounty(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    bountySource: number,
    bountyType: number,
    reward: number,
    targetName: string,
    expireDays: number,
    jobDetails: string,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'postbounty',
      [galaxyId, shipId, sectorNumber, bountySource, bountyType, reward, targetName, expireDays, jobDetails],
      sessionGuid,
    );
  }

  async claimBounty(
    galaxyId: number,
    bountyId: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'claimbounty',
      [galaxyId, bountyId],
      sessionGuid,
    );
  }

  async withdrawBounty(
    galaxyId: number,
    bountyId: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'withdrawbounty',
      [galaxyId, bountyId],
      sessionGuid,
    );
  }

  async takeLoan(galaxyId: number, loanAmountRequested: number, sessionGuid = ''): Promise<string> {
    return this.api.command('takeloan', [galaxyId, loanAmountRequested], sessionGuid);
  }

  async repayLoan(galaxyId: number, paybackAmount: number, sessionGuid = ''): Promise<string> {
    return this.api.command('repayloan', [galaxyId, paybackAmount], sessionGuid);
  }

  async buyPort(
    galaxyId: number,
    shipId: number,
    portId: number,
    sectorNumber: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'buyport',
      [galaxyId, shipId, portId, sectorNumber],
      sessionGuid
    );
  }

  async withdrawPortOwnerProfit(
    galaxyId: number,
    shipId: number,
    portId: number,
    sectorNumber: number,
    amount: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'withdrawportownerprofit',
      [galaxyId, shipId, portId, sectorNumber, amount],
      sessionGuid
    );
  }

  async upgradePort(
    galaxyId: number,
    shipId: number,
    portId: number,
    sectorNumber: number,
    fuelUpgrades: number,
    organicsUpgrades: number,
    equipmentUpgrades: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'upgradeport',
      [galaxyId, shipId, portId, sectorNumber, fuelUpgrades, organicsUpgrades, equipmentUpgrades],
      sessionGuid
    );
  }

  async upgradePortSecurity(
    galaxyId: number,
    shipId: number,
    portId: number,
    sectorNumber: number,
    upgrades: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'upgradeportsecurity',
      [galaxyId, shipId, portId, sectorNumber, upgrades],
      sessionGuid
    );
  }

  async upgradePortDefense(
    galaxyId: number,
    shipId: number,
    portId: number,
    sectorNumber: number,
    upgrades: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'upgradeportdefense',
      [galaxyId, shipId, portId, sectorNumber, upgrades],
      sessionGuid
    );
  }

  async robPortCredits(
    galaxyId: number,
    shipId: number,
    portId: number,
    sectorNumber: number,
    creditsToRob: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command('robportcredits', [galaxyId, shipId, portId, sectorNumber, creditsToRob], sessionGuid);
  }

  async stealPortHolds(
    galaxyId: number,
    shipId: number,
    portId: number,
    sectorNumber: number,
    fuelToSteal: number,
    organicsToSteal: number,
    equipmentToSteal: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command('stealportholds', [galaxyId, shipId, portId, sectorNumber, fuelToSteal, organicsToSteal, equipmentToSteal], sessionGuid);
  }

  async sellPort(
    galaxyId: number,
    shipId: number,
    portId: number,
    sectorNumber: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command('sellport', [galaxyId, shipId, portId, sectorNumber], sessionGuid);
  }

  async renamePort(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    portId: number,
    newPortName: string,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.postCommand('renameport', sessionGuid, [galaxyId, shipId, sectorNumber, portId, newPortName]);
  }

  // ─── PvE Contracts ──────────────────────────────────────────────

  async pveContractGetData(
    galaxyId: number,
    shipId: number,
    portId: number,
    sessionGuid = '',
  ): Promise<PveContractBoardData> {
    const response = await this.api.command(
      'pvecontractgetdata',
      [galaxyId, shipId, portId],
      sessionGuid,
    );
    return parsePveContractBoardData(parseJsonPayload<Record<string, unknown>>(response));
  }

  async pveContractAccept(
    galaxyId: number,
    shipId: number,
    contractId: number,
    sessionGuid = '',
    requestId?: string,
  ): Promise<string> {
    return this.api.command(
      'pvecontractaccept',
      [galaxyId, shipId, contractId],
      sessionGuid,
      0,
      false,
      requestId,
    );
  }

  async pveContractClaim(
    galaxyId: number,
    shipId: number,
    contractId: number,
    sessionGuid = '',
    requestId?: string,
  ): Promise<string> {
    return this.api.command(
      'pvecontractclaim',
      [galaxyId, shipId, contractId],
      sessionGuid,
      0,
      false,
      requestId,
    );
  }

  async pveContractCancel(
    galaxyId: number,
    shipId: number,
    contractId: number,
    sessionGuid = '',
    requestId?: string,
  ): Promise<string> {
    return this.api.command(
      'pvecontractcancel',
      [galaxyId, shipId, contractId],
      sessionGuid,
      0,
      false,
      requestId,
    );
  }
}
