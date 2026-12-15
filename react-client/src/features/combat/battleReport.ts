import { ShipActionResult } from '../../models';

export type BattleOutcome =
  | 'victory'
  | 'defeat'
  | 'disabled'
  | 'destroyed'
  | 'escaped'
  | 'retreated'
  | 'survived'
  | 'inconclusive'
  | 'mutual_destruction';

export interface CombatLosses {
  shields?: number;
  fighters?: number;
  hull?: number;
}

export interface CombatantReport {
  name: string;
  fighters?: number;
  fightersLost?: number;
  shields?: number;
  shieldsLost?: number;
  status: CombatStatus;
  attackStrength?: number;
  multiplier?: number;
}

export type CombatStatus = 'SAFE' | 'DESTROYED' | 'DISABLED' | 'PODDED' | 'KILLED';

export interface CombatTelemetry {
  sectorNumber?: number;
  shipID?: number;
  turnsLeft?: number;
  raidCooldownSecondsRemaining?: number;
  attackerResult?: string;
  defenderResult?: string;
}

export interface CombatParsedData {
  attacker?: CombatantReport;
  defender?: CombatantReport;
  encounterType: 'ship' | 'raid' | 'fighter-wave' | 'unknown';
  outcome?: BattleOutcome;
  rawText: string;
  parseWarnings?: string[];
  telemetry?: CombatTelemetry;
  log?: string[];
  rewards?: string[];
}

export interface BattleReportViewModel {
  outcome: BattleOutcome;
  headline: string;
  summary?: string;
  attackerName?: string;
  defenderName?: string;
  attackerLosses?: CombatLosses;
  defenderLosses?: CombatLosses;
  experienceDelta?: number;
  alignmentDelta?: number;
  targetDisabled?: boolean;
  targetDestroyed?: boolean;
  targetCaptured?: boolean;
  playerDestroyed?: boolean;
  playerPodded?: boolean;
  isPlayerAttacker?: boolean;
  raw?: string;
  parsedData?: CombatParsedData;
}

const VALID_COMBAT_STATUSES: readonly CombatStatus[] = ['SAFE', 'DESTROYED', 'DISABLED', 'PODDED', 'KILLED'];

function normalizeCombatantName(name: string): string {
  return name.replace(/\s+\([^)]*\)\s*$/, '').trim().toUpperCase();
}

function hasExplicitDisabledStatus(lines: string[], combatantName: string): boolean {
  const normalizedName = normalizeCombatantName(combatantName);
  if (!normalizedName) return false;

  return lines.some((line) => {
    const upperLine = line.toUpperCase();
    if (!upperLine.includes('DISABLED')) return false;

    if (upperLine.includes(`${normalizedName} IS DISABLED`) || upperLine.includes(`${normalizedName} DISABLED`)) {
      return true;
    }

    // Fighter-wave reports refer to the defender as "SHIP" rather than the
    // display fallback name used by the parser.
    return normalizedName === 'YOUR SHIP' && /\bSHIP(?: IS)? DISABLED\b/.test(upperLine);
  });
}

function applyTelemetryStatus(
  combatant: CombatantReport,
  telemetryStatus: string | undefined,
  explicitlyDisabled: boolean,
): void {
  if (!telemetryStatus || !VALID_COMBAT_STATUSES.includes(telemetryStatus as CombatStatus)) return;

  // The server's SAR result describes the pilot outcome. A pilot can be
  // killed while the hull is disabled and captured, so retain the explicit
  // hull status from the combat transcript for the card presentation.
  if (explicitlyDisabled && (telemetryStatus === 'DESTROYED' || telemetryStatus === 'KILLED')) {
    combatant.status = 'DISABLED';
    return;
  }

  combatant.status = telemetryStatus as CombatStatus;
}

export function parseCombatData(rawText: string, fallbackAttackerName = 'YOU', fallbackDefenderName = 'ENEMY'): CombatParsedData {
  const warnings: string[] = [];
  
  let textToParse = rawText || '';
  let telemetry: CombatTelemetry | undefined = undefined;
  
  const twIndex = textToParse.indexOf('___TW___');
  if (twIndex !== -1) {
    try {
      const jsonStr = textToParse.substring(twIndex + 8);
      telemetry = JSON.parse(jsonStr);
    } catch {
      warnings.push('Failed to parse telemetry JSON.');
    }
    textToParse = textToParse.substring(0, twIndex);
  }

  const rawLines = textToParse.replace(/\\n/g, '\n').split('\n');
  const lines = rawLines.map(l => l.replace(/---/g, '').trim());
  const log = lines.filter(l => l.length > 0);
  const rewards: string[] = [];

  let encounterType: CombatParsedData['encounterType'] = 'unknown';
  const attacker: CombatantReport = { name: fallbackAttackerName, status: 'SAFE' };
  const defender: CombatantReport = { name: fallbackDefenderName, status: 'SAFE' };

  if (!rawText || !rawText.trim()) {
    return { encounterType, rawText: rawText || '', parseWarnings: ['Empty report text'], log: [] };
  }

  let isFighterCombat = false;
  let enemyFightersCount = 0;
  
  for (const line of lines) {
    if (line.includes('ENEMY FIGHTERS ATTACK YOUR SHIP!')) {
      isFighterCombat = true;
      encounterType = 'fighter-wave';
      const match = line.match(/(\d+)\s+ENEMY\s+FIGHTERS\s+ATTACK\s+YOUR\s+SHIP!/);
      if (match) {
        enemyFightersCount = parseInt(match[1], 10) || 0;
      }
      
      let fighterType = 'ENEMY FIGHTERS';
      if (line.includes('5B') || line.includes('4B') || textToParse.toUpperCase().includes('DEFENSIVE')) {
        fighterType = 'DEFENSIVE FIGHTERS';
      } else if (line.includes('5C') || line.includes('4C') || textToParse.toUpperCase().includes('TOLL')) {
        fighterType = 'TOLL FIGHTERS';
      }
      attacker.name = fighterType;
      if (defender.name === 'ENEMY') defender.name = 'YOUR SHIP';
      break;
    } else if (line.toUpperCase().includes(' ATTACKS ')) {
      encounterType = 'ship';
      const parts = line.split(/ attacks /i);
      attacker.name = parts[0].trim();
      defender.name = parts[1].trim();
      break;
    } else if (line.toUpperCase().includes(' RAIDS ')) {
      encounterType = 'raid';
      const parts = line.split(/ raids /i);
      attacker.name = parts[0].trim();
      defender.name = parts[1].replace('!', '').trim();
      break;
    }
  }

  if (encounterType === 'unknown') {
    warnings.push('Could not determine encounter type from report.');
  }

  let isParsingStolenItems = false;
  for (const line of lines) {
    if (line.toUpperCase().includes('ITEMS STOLEN IN RAID:')) {
      isParsingStolenItems = true;
      continue;
    }
    if (isParsingStolenItems) {
      if (line.length > 0 && !line.includes(' RAIDS ') && !line.includes(' ATTACKS ')) {
        rewards.push(`${line.trim()} Stolen`);
      } else {
        isParsingStolenItems = false;
      }
    }

    if (line.toUpperCase().includes('SALVAGE RECOVERED') || line.toUpperCase().includes('SALVAGE COLLECTED')) {
      if (!rewards.includes('Salvage recovered')) rewards.push('Salvage recovered');
    }
    const trophyMatch = line.match(/\+(\d+)\s+TROPHY/i);
    if (trophyMatch) {
      const t = `+${trophyMatch[1]} Trophy`;
      if (!rewards.includes(t)) rewards.push(t);
    }
  }

  if (isFighterCombat) {
    attacker.fighters = enemyFightersCount;
    attacker.shields = 0;
    attacker.status = 'DESTROYED';

    for (const line of lines) {
      if (line.includes('SHIP COMBAT STRENGTH')) {
        const match = line.match(/SHIP COMBAT STRENGTH\s*\({1,2}(\d+)\s*\+\s*(\d+)\)?/);
        if (match) {
          defender.fighters = parseInt(match[1], 10);
          defender.shields = parseInt(match[2], 10);
        }
      }

      if (line.includes('SHIP WINS!')) {
        attacker.status = 'DESTROYED';
        attacker.fightersLost = attacker.fighters;
        attacker.shieldsLost = 0;
        defender.status = 'SAFE';
      } else if (line.includes('SHIP LOSES!')) {
        attacker.status = 'SAFE';
        defender.status = 'SAFE';
        attacker.shieldsLost = 0;
        if (defender.fighters !== undefined) defender.fightersLost = defender.fighters;
        if (defender.shields !== undefined) defender.shieldsLost = defender.shields;
      }

      const winLossMatch = line.match(/SHIP LOSES\s+(\d+)\s+FIGHTERS\s+AND\s+(\d+)\s+SHIELDS/);
      if (winLossMatch) {
        defender.fightersLost = parseInt(winLossMatch[1], 10);
        defender.shieldsLost = parseInt(winLossMatch[2], 10);
      } else if (line.includes('WITHOUT CASUALTIES')) {
         defender.fightersLost = 0;
         defender.shieldsLost = 0;
      }

      const enemyDestMatch = line.match(/(\d+)\s+ENEMY\s+FIGHTERS\s+DESTROYED/);
      if (enemyDestMatch) {
        attacker.fightersLost = parseInt(enemyDestMatch[1], 10);
      }

      if (line.includes('SHIP IS DESTROYED') || line.includes('SHIP DESTROYED')) {
        defender.status = 'DESTROYED';
      } else if (line.includes('DISABLED')) {
        defender.status = 'DISABLED';
      } else if (line.includes('ESCAPE POD') || line.includes('PODDED')) {
        defender.status = 'PODDED';
      } else if (line.includes('KILLED')) {
        defender.status = 'KILLED';
      }
    }
  } else if (encounterType === 'ship' || encounterType === 'raid') {
    let phase = 0;

    for (const line of lines) {
      if (line.includes('FIGHTERS:') && line.includes(' VS ')) {
        const matches = [...line.matchAll(/\((.*?)\)/g)];
        if (matches.length >= 2) {
          attacker.fighters = parseInt(matches[0][1], 10);
          defender.fighters = parseInt(matches[1][1], 10);
        } else {
          warnings.push('Failed to parse fighters VS string');
        }
      }

      if (line.includes('SHIELDS:') && line.includes(' VS ')) {
        const matches = [...line.matchAll(/\((.*?)\)/g)];
        if (matches.length >= 2) {
          attacker.shields = parseInt(matches[0][1], 10);
          defender.shields = parseInt(matches[1][1], 10);
        } else {
          warnings.push('Failed to parse shields VS string');
        }
      }

      // -- ATTACK STRENGTH: SPACEBALL 1(250000 x 5.5 = 1375000) VS NYX SHIP(2500 x 1.0 = 2500)
      if (line.includes('ATTACK STRENGTH:') && line.includes(' VS ')) {
        // Matches roughly (number x number = number)
        const regex = /\(\s*([\d,]+)\s*x\s*([\d.]+)\s*=\s*([\d,]+)\s*\)/g;
        const matches = [...line.matchAll(regex)];
        if (matches.length >= 2) {
          attacker.multiplier = parseFloat(matches[0][2]);
          attacker.attackStrength = parseInt(matches[0][3].replace(/,/g, ''), 10);
          
          defender.multiplier = parseFloat(matches[1][2]);
          defender.attackStrength = parseInt(matches[1][3].replace(/,/g, ''), 10);
        } else {
          warnings.push('Failed to parse attack strength VS string');
        }
      }

      if (line.includes(`${attacker.name} LOSES `)) {
        phase = 1;
        const match = line.match(/LOSES\s+(\d+)\s+FIGHTERS\s+AND\s+(\d+)\s+SHIELDS/);
        if (match) {
          attacker.fightersLost = parseInt(match[1], 10);
          attacker.shieldsLost = parseInt(match[2], 10);
        }
      } else if (line.includes(`${defender.name} LOSES `)) {
        phase = 2;
        const match = line.match(/LOSES\s+(\d+)\s+FIGHTERS\s+AND\s+(\d+)\s+SHIELDS/);
        if (match) {
          defender.fightersLost = parseInt(match[1], 10);
          defender.shieldsLost = parseInt(match[2], 10);
        }
      } else {
        if (phase === 1) {
          if (line.includes('DESTROYED')) attacker.status = 'DESTROYED';
          else if (line.includes('DISABLED')) attacker.status = 'DISABLED';
          else if (line.includes('ESCAPE POD') || line.includes('PODDED')) attacker.status = 'PODDED';
          else if (line.includes('KILLED')) attacker.status = 'KILLED';
        } else if (phase === 2) {
          if (line.includes('DESTROYED')) defender.status = 'DESTROYED';
          else if (line.includes('DISABLED')) defender.status = 'DISABLED';
          else if (line.includes('ESCAPE POD') || line.includes('PODDED')) defender.status = 'PODDED';
          else if (line.includes('KILLED')) defender.status = 'KILLED';
        }
      }
    }
  }

  const attackerExplicitlyDisabled = hasExplicitDisabledStatus(lines, attacker.name);
  const defenderExplicitlyDisabled = hasExplicitDisabledStatus(lines, defender.name);

  if (attackerExplicitlyDisabled) attacker.status = 'DISABLED';
  if (defenderExplicitlyDisabled) defender.status = 'DISABLED';

  applyTelemetryStatus(attacker, telemetry?.attackerResult, attackerExplicitlyDisabled);
  applyTelemetryStatus(defender, telemetry?.defenderResult, defenderExplicitlyDisabled);

  return {
    attacker,
    defender,
    encounterType,
    rawText,
    parseWarnings: warnings.length > 0 ? warnings : undefined,
    telemetry,
    log,
    rewards
  };
}

export function parseBattleReport(
  sar: ShipActionResult,
  isAttacker: boolean,
  attackerName: string = 'YOU',
  defenderName: string = 'ENEMY'
): BattleReportViewModel {
  const result = isAttacker ? sar.attackerResult : sar.defenderResult;
  const opponentResult = isAttacker ? sar.defenderResult : sar.attackerResult;

  const isBad = (res: string) => ['KILLED', 'PODDED', 'DISABLED', 'DESTROYED'].includes(res);

  const weLost = isBad(result);
  const theyLost = isBad(opponentResult);
  const playerName = isAttacker ? attackerName : defenderName;
  const opponentName = isAttacker ? defenderName : attackerName;

  const parsedData = parseCombatData(sar.rawJson || '', isAttacker ? attackerName : defenderName, isAttacker ? defenderName : attackerName);
  const parsedOpponentStatus = isAttacker ? parsedData.defender?.status : parsedData.attacker?.status;
  const displayOpponentResult = parsedOpponentStatus === 'DISABLED' ? 'DISABLED' : opponentResult;

  let outcome: BattleOutcome = 'inconclusive';
  let headline = 'STALEMATE: BOTH SIDES SURVIVED';

  if (parsedData.encounterType === 'raid') {
    const success = parsedData.log?.some(l => l.includes('RAID SUCCEEDS!'));
    if (success) {
      outcome = isAttacker ? 'victory' : 'defeat';
      headline = isAttacker ? 'RAID SUCCESSFUL' : 'RAID DEFENSE FAILED';
    } else {
      outcome = isAttacker ? 'defeat' : 'victory';
      headline = isAttacker ? 'RAID FAILED' : 'RAID DEFENDED';
    }
  } else {
    if (weLost && theyLost) {
      outcome = 'mutual_destruction';
      headline = 'MUTUAL DESTRUCTION';
    } else if (theyLost) {
      outcome = 'victory';
      headline = `VICTORY: ${opponentName} DEFEATED`;
    } else if (weLost) {
      outcome = 'defeat';
      headline = `DEFEAT: ${playerName} DEFEATED`;
    }
    
    // Specific checks for disabled/destroyed beyond victory/defeat
    if (outcome === 'victory' || outcome === 'inconclusive') {
      if (displayOpponentResult === 'DISABLED') {
        outcome = 'disabled';
      }
    }
  }

  parsedData.outcome = outcome;

  return {
    outcome,
    headline,
    attackerName,
    defenderName,
    playerDestroyed: result === 'KILLED' || result === 'DESTROYED',
    playerPodded: result === 'PODDED',
    targetDisabled: displayOpponentResult === 'DISABLED',
    targetDestroyed: displayOpponentResult !== 'DISABLED' && (opponentResult === 'DESTROYED' || opponentResult === 'KILLED'),
    targetCaptured: isAttacker && parsedData.encounterType === 'ship' && displayOpponentResult === 'DISABLED' && opponentResult !== 'PODDED',
    isPlayerAttacker: isAttacker,
    raw: sar.rawJson,
    parsedData,
  };
}
