import React, { useState, useEffect, useRef, useCallback } from 'react';
import { useCasinoStore } from '../../../stores/useCasinoStore';
import { SectorumButton } from '../../../components/ui/SectorumButton';
import {
  applyPracticeProcyonMove,
  createPracticeProcyonPlayPreview,
  type ProcyonCard,
  type ProcyonState,
} from './procyonPractice';
import { Coins, Gem, Trophy, Zap } from 'lucide-react';

const CARD_TYPES: Record<number, string> = {
  1: 'assassin',
  2: 'crate',
  3: 'enforcer',
  4: 'pirate',
  5: 'bounty',
  6: 'raider',
  7: 'miner',
  8: 'commander',
  9: 'supernova',
};

const TYPE_ACCESSIBLE_LABELS: Record<number, string> = {
  1: 'Assassin',
  2: 'IC Crate',
  3: 'Enforcer',
  4: 'Vanguard',
  5: 'Bounty',
  6: 'Raider',
  7: 'Miner',
  8: 'Commander',
  9: 'Supernova',
};

const ACCENTS: Record<string, string> = {
  assassin: '#ee5367',
  crate: '#54d2e5',
  enforcer: '#ef9a59',
  pirate: '#d98cff',
  bounty: '#f4c85f',
  raider: '#ff705f',
  miner: '#77e0a0',
  commander: '#ffca67',
  supernova: '#a696ff',
};

const STACK_INFO: Record<number, { title: string, subtitle: string, tone: string }> = {
  1: { title: 'ASSASSIN ARRAY', subtitle: 'DROP SLOT', tone: 'red' },
  2: { title: 'IC CRATE ARRAY', subtitle: 'DROP SLOT', tone: 'blue' },
  3: { title: 'ENFORCER ARRAY', subtitle: 'DROP SLOT', tone: 'gold' },
  4: { title: 'VANGUARD ARRAY', subtitle: 'DROP SLOT', tone: 'violet' },
  5: { title: 'BOUNTY ARRAY', subtitle: 'DROP SLOT', tone: 'gold' },
  6: { title: 'RAIDER ARRAY', subtitle: 'DROP SLOT', tone: 'red' },
  7: { title: 'MINER ARRAY', subtitle: 'DROP SLOT', tone: 'blue' },
  8: { title: 'COMMANDER ARRAY', subtitle: 'DROP SLOT', tone: 'violet' },
  9: { title: 'SUPERNOVA ARRAY', subtitle: 'DROP SLOT', tone: 'red' },
  [-99]: { title: 'SUPERNOVA HOLDING', subtitle: 'CAPTURED CARDS', tone: 'blue' },
};

const STACK_LAYOUT_ORDER = [1, 2, 3, 4, 5, 6, 7, 8, 9];

const ROUTES = [
  { from: 5, to: 4, path: 'M 13.5 47 C 13.5 42, 15 39, 17 38.5' },
  { from: 4, to: 2, path: 'M 22.5 28 L 36.8 28' },
  { from: 3, to: 2, path: 'M 60 28 L 47.2 28' },
  { from: 3, to: 8, path: 'M 70.2 28 L 83.8 28' },
  { from: 1, to: 3, path: 'M 58 47 C 59 42, 62 39, 65 38.5' },
  { from: 1, to: 6, path: 'M 59.2 55 L 70.8 55' },
  { from: 6, to: 3, path: 'M 72 47 C 71 42, 68 39, 65 38.5' },
];

const sumCardValues = (cards: ProcyonCard[]) => cards.reduce((sum, c) => sum + c.Value, 0);

const PROCYON_ASSET_BASE = `${import.meta.env.BASE_URL}assets/images/casino/procyon/`;
const getProcyonAssetPath = (filename: string) => `${PROCYON_ASSET_BASE}${filename}`;

const ORIGINAL_CARD_NAMES: Record<number, string> = {
  1: 'ninja',
  2: 'iccrate',
  3: 'enforcer',
  4: 'vanguard',
  5: 'bountyhunter',
  6: 'raider',
  7: 'miner',
  8: 'commander',
  9: 'supernova',
};

const getAssetPath = (type: number, owner: number) => {
  const name = ORIGINAL_CARD_NAMES[type];
  if (!name) return '';
  const color = owner === 1 ? 'red' : 'blue';
  return getProcyonAssetPath(`${name}${color}.png`);
};

const getWhiteAssetPath = (type: number) => {
  const name = ORIGINAL_CARD_NAMES[type];
  return name ? getProcyonAssetPath(`${name}white.png`) : '';
};

const isChromiumBasedBrowser = () => {
  if (typeof navigator === 'undefined') return false;
  return /(?:Chrome|Chromium|Edg|OPR|Opera|Vivaldi|Brave|SamsungBrowser|YaBrowser|CriOS)/i.test(navigator.userAgent)
    && !/(?:Firefox|FxiOS)/i.test(navigator.userAgent);
};

interface TravelAnimation {
  card: ProcyonCard;
  cards: ProcyonCard[];
  animationId: number;
  startX: number;
  startY: number;
  endX: number;
  endY: number;
  width: number;
  height: number;
  moving: boolean;
}

type CaptureDestination = 'holding' | 'player-score' | 'house-score';

interface CaptureMove {
  cards: ProcyonCard[];
  sourceStackId: number;
  destination: CaptureDestination;
}

interface HouseMove {
  card: ProcyonCard;
  targetStackId: number;
  captures: CaptureMove[];
  supernova: boolean;
}

interface HousePlayAnimation extends TravelAnimation {
  targetStackId: number;
}

interface SupernovaExplosionAnimation {
  animationId: number;
  left: number;
  top: number;
  width: number;
  height: number;
}

const CAPTURE_PLACEMENT_TARGET = -1;
const ANIMATION_DURATION_MS = 430;

const getMovedHouseCards = (
  before: ProcyonState,
  after: ProcyonState,
  playedCard: ProcyonCard,
): CaptureMove[] => {
  const afterBoardIds = new Set(
    Object.entries(after.BoardStacks || {})
      .filter(([stackId]) => Number(stackId) !== -99)
      .flatMap(([, cards]) => cards)
      .map(card => card.InstanceId),
  );
  const afterHoldingIds = new Set((after.BoardStacks?.['-99'] || []).map(card => card.InstanceId));
  const afterHouseScoreIds = new Set((after.HouseScorePile || []).map(card => card.InstanceId));
  const moves: CaptureMove[] = [];

  const addMove = (sourceStackId: number, cards: ProcyonCard[]) => {
    if (cards.length === 0) return;
    const destination = cards.every(card => afterHoldingIds.has(card.InstanceId))
      ? 'holding'
      : cards.every(card => afterHouseScoreIds.has(card.InstanceId))
        ? 'house-score'
        : null;
    if (!destination) return;
    moves.push({ cards, sourceStackId, destination });
  };

  Object.entries(before.BoardStacks || {}).forEach(([stackId, cards]) => {
    const sourceStackId = Number(stackId);
    const movedCards = cards.filter(card => !afterBoardIds.has(card.InstanceId));
    const playedCardMovedFromThisStack = sourceStackId === playedCard.Type && !afterBoardIds.has(playedCard.InstanceId);
    addMove(
      sourceStackId,
      playedCardMovedFromThisStack
        ? [playedCard, ...movedCards]
        : movedCards,
    );
  });

  // A threshold capture or a third Supernova can move the newly played card
  // before it exists in `before.BoardStacks`.
  if (!afterBoardIds.has(playedCard.InstanceId)) {
    const alreadyIncluded = moves.some(move => move.cards.some(card => card.InstanceId === playedCard.InstanceId));
    if (!alreadyIncluded) {
      const destination = afterHoldingIds.has(playedCard.InstanceId)
        ? 'holding'
        : afterHouseScoreIds.has(playedCard.InstanceId)
          ? 'house-score'
          : null;
      if (destination) moves.push({ cards: [playedCard], sourceStackId: playedCard.Type, destination });
    }
  }

  // Captures happen after placement. For Supernova, the holding pile goes
  // first, then the zero-point Supernova array explodes.
  return moves.sort((left, right) => {
    const leftPriority = left.sourceStackId === playedCard.Type ? 2 : left.sourceStackId === -99 ? 1 : 0;
    const rightPriority = right.sourceStackId === playedCard.Type ? 2 : right.sourceStackId === -99 ? 1 : 0;
    return leftPriority - rightPriority;
  });
};

const findNewPlayerCards = (before: ProcyonState, after: ProcyonState) => {
  const previousHandIds = new Set((before.PlayerHand || []).map(card => card.InstanceId));
  return (after.PlayerHand || []).filter(card => !previousHandIds.has(card.InstanceId));
};

const findHouseMove = (before: ProcyonState, after: ProcyonState): HouseMove | null => {
  const previousVisibleCardIds = new Set([
    ...Object.values(before.BoardStacks || {}).flat(),
    ...(before.PlayerHand || []),
    ...(before.PlayerScorePile || []),
    ...(before.HouseScorePile || []),
  ].map(card => card.InstanceId));
  const newHouseCard = [
    ...Object.values(after.BoardStacks || {}).flat(),
    ...(after.HouseScorePile || []),
  ].find(card => card.Owner === 1 && !previousVisibleCardIds.has(card.InstanceId));

  return newHouseCard
    ? {
      card: newHouseCard,
      targetStackId: newHouseCard.Type,
      captures: getMovedHouseCards(before, after, newHouseCard),
      supernova: newHouseCard.Type === 9 && after.SupernovasPlayed % 3 === 0,
    }
    : null;
};

const findPracticeCaptureMoves = (
  preview: ProcyonState,
  card: ProcyonCard,
  targetId: number,
): CaptureMove[] => {
  const moves: CaptureMove[] = [];
  const addCapture = (sourceStackId: number, destination: CaptureDestination) => {
    const source = preview.BoardStacks[String(sourceStackId)] || [];
    if (source.length > 0) {
      moves.push({ cards: [...source], sourceStackId, destination });
    }
  };

  if (targetId !== 0) addCapture(targetId, 'player-score');

  const ownStackCount = (preview.BoardStacks[String(card.Type)] || []).length;
  if (card.Type === 1 && ownStackCount >= 2) {
    addCapture(1, 'holding');
  } else if (card.Type === 5 && ownStackCount >= 3) {
    addCapture(5, 'holding');
  } else if (card.Type === 7 && ownStackCount >= 4) {
    addCapture(7, 'player-score');
  } else if (card.Type === 9 && (preview.SupernovasPlayed + 1) % 3 === 0) {
    addCapture(-99, 'player-score');
    addCapture(9, 'player-score');
  }

  return moves;
};

function GameCardView({ 
  card, 
  selected, 
  hidden = false,
  onClick, 
  onDragStart,
  onDragEnd,
  onRef,
}: { 
  card: ProcyonCard; 
  selected: boolean; 
  hidden?: boolean;
  onClick: () => void; 
  onDragStart?: (event: React.DragEvent<HTMLButtonElement>) => void;
  onDragEnd?: () => void;
  onRef?: (element: HTMLButtonElement | null) => void;
}) {
  const cType = CARD_TYPES[card.Type] || 'crate';
  const accent = ACCENTS[cType];
  
  return (
    <button 
      ref={onRef}
      className={`game-card card-${cType} ${selected ? 'selected' : ''} ${hidden ? 'card-hidden' : ''} ${onDragStart ? '' : 'click-only'}`}
      type="button" 
      draggable={!!onDragStart} 
      aria-label={`Select card ${card.InstanceId}`}
      onClick={onClick} 
      onDragStart={onDragStart} 
      onDragEnd={onDragEnd}
      style={{ '--card-accent': accent } as React.CSSProperties}
    >
      <img key={`${card.InstanceId}-${card.Type}-${card.Owner}`} className="player-card-art" src={getAssetPath(card.Type, card.Owner)} alt="" />
      {selected && <img className="card-selection-frame" src={getProcyonAssetPath('cardwhiteborder.png')} alt="selected" />}
      <span className="player-card-value value-left">{card.Value}</span>
      <span className="player-card-value value-right">{card.Value}</span>
    </button>
  );
}

function MiniCard({ card, offset, hidden = false }: { card: ProcyonCard; offset: number; hidden?: boolean }) {
  return (
    <img
      src={getAssetPath(card.Type, card.Owner)} 
      className="mini-card"
      style={{
        position: 'absolute',
        width: '74px',
        height: '104px',
        objectFit: 'contain',
        transform: `translate(${offset * 4}px, ${offset * -4}px)`,
        zIndex: offset + 1,
        filter: 'drop-shadow(0 4px 6px rgba(0,0,0,0.5))',
        opacity: hidden ? 0 : 1,
        background: 'transparent',
        border: 'none',
        boxShadow: 'none'
      }} 
      alt="" 
    />
  );
}

function TravelAnimationView({
  animation,
  className,
  alt,
  owner,
}: {
  animation: TravelAnimation;
  className: string;
  alt: string;
  owner?: number;
}) {
  return (
    <div
      className={`procyon-card-travel-animation ${className} ${animation.cards.length > 1 ? 'procyon-stack-travel-animation' : ''}`}
      role="presentation"
      style={{
        left: animation.startX,
        top: animation.startY,
        width: animation.width,
        height: animation.height,
        transform: `translate(${animation.moving ? animation.endX - animation.startX : 0}px, ${animation.moving ? animation.endY - animation.startY : 0}px)`,
      }}
    >
      {animation.cards.map((card, index) => (
        <img
          key={`${card.InstanceId}-${card.Type}-${card.Owner}`}
          src={getAssetPath(card.Type, owner ?? card.Owner)}
          alt={index === 0 ? (animation.cards.length > 1 ? alt.replace(' in transit', ' stack in transit') : alt) : ''}
          style={{
            position: 'absolute',
            inset: 0,
            width: '100%',
            height: '100%',
            transform: `translate(${index * 4}px, ${index * -4}px)`,
            zIndex: animation.cards.length - index,
          }}
        />
      ))}
      {animation.cards.length > 1 && <span className="procyon-stack-travel-count">{animation.cards.length}</span>}
    </div>
  );
}

const ProcyonGameView: React.FC = () => {
  const gameData = useCasinoStore(store => store.gameData);
  const sendCommand = useCasinoStore(store => store.sendCommand);
  const settleGame = useCasinoStore(store => store.settleGame);
  const quitToSelector = useCasinoStore(store => store.quitToSelector);
  const practiceMode = useCasinoStore(store => store.practiceMode);
  const loading = useCasinoStore(store => store.loading);
  const dragAndDropDisabled = isChromiumBasedBrowser();
  const [state, setState] = useState<ProcyonState | null>(null);
  const [selectedCardId, setSelectedCardId] = useState<number | null>(null);
  const [endGameDispatched, setEndGameDispatched] = useState(false);
  const [showForfeitModal, setShowForfeitModal] = useState(false);
  const [dragOverStackId, setDragOverStackId] = useState<number | null>(null);
  const [pendingPlacementCardId, setPendingPlacementCardId] = useState<number | null>(null);
  const [playerPlayAnimation, setPlayerPlayAnimation] = useState<HousePlayAnimation | null>(null);
  const [playerDealAnimation, setPlayerDealAnimation] = useState<HousePlayAnimation | null>(null);
  const [captureAnimation, setCaptureAnimation] = useState<HousePlayAnimation | null>(null);
  const [housePlayAnimation, setHousePlayAnimation] = useState<HousePlayAnimation | null>(null);
  const [supernovaExplosion, setSupernovaExplosion] = useState<SupernovaExplosionAnimation | null>(null);
  const requestInFlight = useRef(false);
  const draggedCardId = useRef<number | null>(null);
  const previousStateRef = useRef<ProcyonState | null>(null);
  const animationIdRef = useRef(0);
  const animationFrameRef = useRef<ReturnType<typeof setTimeout> | null>(null);
  const animationTimerRef = useRef<ReturnType<typeof setTimeout> | null>(null);
  const explosionTimerRef = useRef<ReturnType<typeof setTimeout> | null>(null);
  const tableRef = useRef<HTMLDivElement>(null);
  const houseZoneRef = useRef<HTMLDivElement>(null);
  const playerDeckRef = useRef<HTMLDivElement>(null);
  const stackRefs = useRef<Record<number, HTMLButtonElement | null>>({});
  const playerCardRefs = useRef<Record<number, HTMLButtonElement | null>>({});
  const playerScoreRef = useRef<HTMLDivElement>(null);
  const houseScoreRef = useRef<HTMLDivElement>(null);
  const holdingZoneRef = useRef<HTMLDivElement>(null);
  const sequenceTimersRef = useRef<ReturnType<typeof setTimeout>[]>([]);
  const sequenceIdRef = useRef(0);

  const clearSequenceTimers = useCallback(() => {
    sequenceTimersRef.current.forEach(timer => clearTimeout(timer));
    sequenceTimersRef.current = [];
  }, []);

  const measureTravel = useCallback((startElement: Element | null, endElement: Element | null) => {
    const table = tableRef.current;
    if (!table || !startElement || !endElement) return null;

    const tableRect = table.getBoundingClientRect();
    const startRect = startElement.getBoundingClientRect();
    const endRect = endElement.getBoundingClientRect();
    const width = endRect.width || startRect.width || 96;
    const height = endRect.height || startRect.height || 112;

    return {
      startX: startRect.left - tableRect.left + ((startRect.width - width) / 2),
      startY: startRect.top - tableRect.top + ((startRect.height - height) / 2),
      endX: endRect.left - tableRect.left + ((endRect.width - width) / 2),
      endY: endRect.top - tableRect.top + ((endRect.height - height) / 2),
      width,
      height,
    };
  }, []);

  const measureExplosion = useCallback((sourceElement: Element | null) => {
    const table = tableRef.current;
    if (!table || !sourceElement) return null;
    const tableRect = table.getBoundingClientRect();
    const sourceRect = sourceElement.getBoundingClientRect();
    const width = sourceRect.width || 96;
    const height = sourceRect.height || 112;
    return {
      left: sourceRect.left - tableRect.left + ((sourceRect.width - width) / 2),
      top: sourceRect.top - tableRect.top + ((sourceRect.height - height) / 2),
      width,
      height,
    };
  }, []);

  const startPlayerDealAnimation = useCallback((before: ProcyonState, after: ProcyonState) => {
    const [drawnCard] = findNewPlayerCards(before, after);
    if (!drawnCard) return;

    const dealTimer = setTimeout(() => {
      const travel = measureTravel(playerDeckRef.current, playerCardRefs.current[drawnCard.InstanceId]);
      if (!travel) return;
      const animationId = animationIdRef.current + 1;
      animationIdRef.current = animationId;
      setPlayerDealAnimation({
        card: drawnCard,
        cards: [drawnCard],
        targetStackId: drawnCard.Type,
        animationId,
        ...travel,
        moving: false,
      });
      const moveTimer = setTimeout(() => {
        setPlayerDealAnimation(current => current?.animationId === animationId
          ? { ...current, moving: true }
          : current);
      }, 16);
      const endTimer = setTimeout(() => {
        setPlayerDealAnimation(current => current?.animationId === animationId ? null : current);
      }, ANIMATION_DURATION_MS);
      sequenceTimersRef.current.push(moveTimer, endTimer);
    }, 0);
    sequenceTimersRef.current.push(dealTimer);
  }, [measureTravel]);

  const startSupernovaExplosion = useCallback((sourceElement: Element | null, onComplete: () => void) => {
    const position = measureExplosion(sourceElement);
    if (!position) {
      onComplete();
      return;
    }

    const animationId = animationIdRef.current + 1;
    animationIdRef.current = animationId;
    if (explosionTimerRef.current) clearTimeout(explosionTimerRef.current);
    setSupernovaExplosion({ animationId, ...position });
    explosionTimerRef.current = setTimeout(() => {
      setSupernovaExplosion(current => current?.animationId === animationId ? null : current);
      onComplete();
    }, 360);
  }, [measureExplosion]);

  const startHousePlayAnimation = useCallback((houseMove: HouseMove) => {
    const table = tableRef.current;
    const houseZone = houseZoneRef.current;
    const targetStack = stackRefs.current[houseMove.targetStackId];
    if (!table || !houseZone || !targetStack) return;

    const tableRect = table.getBoundingClientRect();
    const houseRect = houseZone.getBoundingClientRect();
    const targetRect = targetStack.getBoundingClientRect();
    const width = targetRect.width || 96;
    const height = targetRect.height || 112;
    const animationId = animationIdRef.current + 1;
    animationIdRef.current = animationId;

    if (animationFrameRef.current) clearTimeout(animationFrameRef.current);
    if (animationTimerRef.current) clearTimeout(animationTimerRef.current);

    setHousePlayAnimation({
      ...houseMove,
      cards: [houseMove.card],
      animationId,
      startX: houseRect.left - tableRect.left + ((houseRect.width - width) / 2),
      startY: houseRect.top - tableRect.top + ((houseRect.height - height) / 2),
      endX: targetRect.left - tableRect.left,
      endY: targetRect.top - tableRect.top,
      width,
      height,
      moving: false,
    });

    animationFrameRef.current = setTimeout(() => {
      setHousePlayAnimation(current => current?.animationId === animationId
        ? { ...current, moving: true }
        : current);
    }, 16);
    const startHouseCapture = (captureIndex: number) => {
      const visualCaptures = houseMove.supernova
        ? houseMove.captures.filter(capture => capture.sourceStackId !== 9)
        : houseMove.captures;
      const capture = visualCaptures[captureIndex];
      if (!capture) {
        setCaptureAnimation(null);
        return;
      }

      const sourceElement = capture.sourceStackId === -99
        ? holdingZoneRef.current
        : stackRefs.current[capture.sourceStackId];
      const destinationElement = capture.destination === 'holding'
        ? holdingZoneRef.current
        : capture.destination === 'player-score'
          ? playerScoreRef.current
          : houseScoreRef.current;
      const travel = measureTravel(sourceElement, destinationElement);
      if (!travel) {
        startHouseCapture(captureIndex + 1);
        return;
      }

      const captureAnimationId = animationIdRef.current + 1;
      animationIdRef.current = captureAnimationId;
      setCaptureAnimation({
        card: capture.cards[0],
        cards: capture.cards,
        targetStackId: capture.sourceStackId,
        animationId: captureAnimationId,
        ...travel,
        moving: false,
      });
      const moveTimer = setTimeout(() => {
        setCaptureAnimation(current => current?.animationId === captureAnimationId
          ? { ...current, moving: true }
          : current);
      }, 16);
      const nextTimer = setTimeout(() => startHouseCapture(captureIndex + 1), ANIMATION_DURATION_MS);
      sequenceTimersRef.current.push(moveTimer, nextTimer);
    };

    const finishHousePlay = () => {
      setHousePlayAnimation(current => current?.animationId === animationId ? null : current);
      if (houseMove.supernova) {
        startSupernovaExplosion(stackRefs.current[9], () => startHouseCapture(0));
      } else {
        startHouseCapture(0);
      }
    };

    animationTimerRef.current = setTimeout(finishHousePlay, 520);
  }, [measureTravel, startSupernovaExplosion]);

  const startPracticeMoveSequence = useCallback((
    before: ProcyonState,
    preview: ProcyonState,
    after: ProcyonState,
    playedCard: ProcyonCard,
    targetId: number,
  ) => {
    clearSequenceTimers();
    const sequenceId = sequenceIdRef.current + 1;
    sequenceIdRef.current = sequenceId;
    const placementWasStaged = pendingPlacementCardId === playedCard.InstanceId;
    const playerSource = playerCardRefs.current[playedCard.InstanceId];
    const targetStack = stackRefs.current[playedCard.Type];
    const playerTravel = measureTravel(playerSource, targetStack);
    const captureMoves = findPracticeCaptureMoves(preview, playedCard, targetId);
    const supernovaTriggered = playedCard.Type === 9 && after.SupernovasPlayed % 3 === 0;
    const visualCaptureMoves = supernovaTriggered
      ? captureMoves.filter(capture => capture.sourceStackId !== 9)
      : captureMoves;
    const houseMove = findHouseMove(before, after);

    const finishSequence = () => {
      if (sequenceIdRef.current !== sequenceId) return;
      setPlayerPlayAnimation(null);
      setPlayerDealAnimation(null);
      setCaptureAnimation(null);
      setSupernovaExplosion(null);
      setPendingPlacementCardId(null);
      setState(after);
      startPlayerDealAnimation(before, after);
      if (houseMove) {
        const houseTimer = setTimeout(() => startHousePlayAnimation(houseMove), 0);
        sequenceTimersRef.current.push(houseTimer);
      }
    };

    const startCapture = (captureIndex: number) => {
      if (sequenceIdRef.current !== sequenceId) return;
      const capture = visualCaptureMoves[captureIndex];
      if (!capture) {
        finishSequence();
        return;
      }

      const sourceElement = capture.sourceStackId === -99
        ? holdingZoneRef.current
        : stackRefs.current[capture.sourceStackId];
      const destinationElement = capture.destination === 'holding'
        ? holdingZoneRef.current
        : capture.destination === 'player-score'
          ? playerScoreRef.current
          : houseScoreRef.current;
      const travel = measureTravel(sourceElement, destinationElement);
      if (!travel) {
        startCapture(captureIndex + 1);
        return;
      }

      const animationId = animationIdRef.current + 1;
      animationIdRef.current = animationId;
      setCaptureAnimation({
        card: capture.cards[0],
        cards: capture.cards,
        targetStackId: capture.sourceStackId,
        animationId,
        ...travel,
        moving: false,
      });
      const moveTimer = setTimeout(() => {
        setCaptureAnimation(current => current?.animationId === animationId
          ? { ...current, moving: true }
          : current);
      }, 16);
      const nextTimer = setTimeout(() => startCapture(captureIndex + 1), ANIMATION_DURATION_MS);
      sequenceTimersRef.current.push(moveTimer, nextTimer);
    };

    const startCaptureSequence = () => {
      if (supernovaTriggered) {
        startSupernovaExplosion(stackRefs.current[9], () => startCapture(0));
      } else {
        startCapture(0);
      }
    };

    if (placementWasStaged) {
      setPendingPlacementCardId(null);
      setSelectedCardId(null);
      setState(preview);
      const captureTimer = setTimeout(startCaptureSequence, 40);
      sequenceTimersRef.current.push(captureTimer);
      return;
    }

    if (!playerTravel) {
      finishSequence();
      return;
    }

    const animationId = animationIdRef.current + 1;
    animationIdRef.current = animationId;
    setPlayerPlayAnimation({
      card: playedCard,
      cards: [playedCard],
      targetStackId: playedCard.Type,
      animationId,
      ...playerTravel,
      moving: false,
    });
    setState(preview);

    const moveTimer = setTimeout(() => {
      setPlayerPlayAnimation(current => current?.animationId === animationId
        ? { ...current, moving: true }
        : current);
    }, 16);
    const captureTimer = setTimeout(() => {
      setPlayerPlayAnimation(null);
      if (visualCaptureMoves.length > 0) startCaptureSequence();
      else finishSequence();
    }, ANIMATION_DURATION_MS);
    sequenceTimersRef.current.push(moveTimer, captureTimer);
  }, [clearSequenceTimers, measureTravel, pendingPlacementCardId, startHousePlayAnimation, startPlayerDealAnimation, startSupernovaExplosion]);

  useEffect(() => () => {
    clearSequenceTimers();
    if (animationFrameRef.current) clearTimeout(animationFrameRef.current);
    if (animationTimerRef.current) clearTimeout(animationTimerRef.current);
    if (explosionTimerRef.current) clearTimeout(explosionTimerRef.current);
  }, [clearSequenceTimers]);

  useEffect(() => {
    if (gameData) {
      try {
        const parsed = JSON.parse(gameData) as ProcyonState;
        const previousState = previousStateRef.current;
        previousStateRef.current = parsed;
        if (previousState && parsed.Revision !== previousState.Revision) {
          setPendingPlacementCardId(null);
          setSelectedCardId(null);
          setPlayerPlayAnimation(null);
          startPlayerDealAnimation(previousState, parsed);
        }
        setState(parsed);
        if (previousState) {
          const houseMove = findHouseMove(previousState, parsed);
          if (houseMove) startHousePlayAnimation(houseMove);
        }
      } catch (e) {
        setState(null);
        console.error('Failed to parse Procyon state', e);
      }
    }
  }, [gameData, startHousePlayAnimation, startPlayerDealAnimation]);

  useEffect(() => {
    if (state?.Phase === 'GAME_OVER' && !practiceMode && !endGameDispatched) {
      setEndGameDispatched(true);
      const pScore = sumCardValues(state.PlayerScorePile) + (state.CommanderOwner === 2 ? 1 : 0);
      const hScore = sumCardValues(state.HouseScorePile) + (state.CommanderOwner === 1 ? 1 : 0);
      
      let outcomeText = 'Tie! (House Wins)';
      if (pScore > hScore) outcomeText = 'Victory!';
      else if (hScore > pScore) outcomeText = 'House Wins!';

      settleGame(state.Payout, `Final Score - Player: ${pScore} | House: ${hScore}. ${outcomeText}`);
    }
  }, [state, endGameDispatched, practiceMode, settleGame]);

  if (!state) return <div>Loading...</div>;

  const selectedCard = state.PlayerHand.find(c => c.InstanceId === selectedCardId);
  const pendingPlacementCard = state.PlayerHand.find(c => c.InstanceId === pendingPlacementCardId);
  const activeCard = pendingPlacementCard || selectedCard;

  const isProcyonAnimating = Boolean(playerPlayAnimation || playerDealAnimation || captureAnimation || housePlayAnimation || supernovaExplosion);

  const handleCardClick = (cardId: number) => {
    if (loading || requestInFlight.current || isProcyonAnimating || pendingPlacementCard || state.PlayerTurn !== 2) return;
    setSelectedCardId(cardId === selectedCardId ? null : cardId);
  };

  const stageCardForCapture = (card: ProcyonCard) => {
    if (loading || requestInFlight.current || isProcyonAnimating || state.PlayerTurn !== 2) return;
    const playerSource = playerCardRefs.current[card.InstanceId];
    const targetStack = stackRefs.current[card.Type];
    const playerTravel = measureTravel(playerSource, targetStack);
    setSelectedCardId(null);
    setPendingPlacementCardId(card.InstanceId);

    if (!playerTravel) return;

    const animationId = animationIdRef.current + 1;
    animationIdRef.current = animationId;
    setPlayerPlayAnimation({
      card,
      cards: [card],
      targetStackId: card.Type,
      animationId,
      ...playerTravel,
      moving: false,
    });
    const moveTimer = setTimeout(() => {
      setPlayerPlayAnimation(current => current?.animationId === animationId
        ? { ...current, moving: true }
        : current);
    }, 16);
    const endTimer = setTimeout(() => {
      setPlayerPlayAnimation(current => current?.animationId === animationId ? null : current);
    }, ANIMATION_DURATION_MS);
    sequenceTimersRef.current.push(moveTimer, endTimer);
  };

  const playCard = async (cardId: number, targetId: number) => {
    const card = state.PlayerHand.find(candidate => candidate.InstanceId === cardId);
    if (loading || requestInFlight.current || isProcyonAnimating || !card || state.PlayerTurn !== 2) return;
    if (card.ValidTargets.includes(targetId)) {
      if (practiceMode) {
        const previewState = createPracticeProcyonPlayPreview(state, card.InstanceId, targetId);
        const nextState = applyPracticeProcyonMove(state, card.InstanceId, targetId);
        startPracticeMoveSequence(state, previewState, nextState, card, targetId);
        setSelectedCardId(null);
        return;
      }

      requestInFlight.current = true;
      setSelectedCardId(null);
      try {
        const result = await sendCommand('PLAY', card.InstanceId.toString(), targetId.toString(), state.Revision.toString());
        if (result === null) {
          setPendingPlacementCardId(null);
          setSelectedCardId(card.InstanceId);
        }
      } catch {
        setPendingPlacementCardId(null);
        setSelectedCardId(card.InstanceId);
      } finally {
        requestInFlight.current = false;
      }
    }
  };

  const handleTargetClick = (targetId: number) => {
    if (!activeCard) return;
    if (targetId === CAPTURE_PLACEMENT_TARGET) {
      stageCardForCapture(activeCard);
      return;
    }
    if (activeCard.ValidTargets.includes(targetId)) void playCard(activeCard.InstanceId, targetId);
  };

  const handleForfeit = async () => {
    if (loading || requestInFlight.current || isProcyonAnimating) return;
    if (practiceMode) {
      quitToSelector();
      return;
    }
    requestInFlight.current = true;
    setShowForfeitModal(false);
    try {
      await sendCommand('FORFEIT', state.Revision.toString());
    } finally {
      requestInFlight.current = false;
    }
  };

  const playerScore = sumCardValues(state.PlayerScorePile) + (state.CommanderOwner === 2 ? 1 : 0);
  const houseScore = sumCardValues(state.HouseScorePile) + (state.CommanderOwner === 1 ? 1 : 0);
  const holdingStack = state.BoardStacks['-99'] || [];
  const animatedCardIds = new Set([
    ...(playerPlayAnimation?.cards || []),
    ...(playerDealAnimation?.cards || []),
    ...(captureAnimation?.cards || []),
    ...(housePlayAnimation?.cards || []),
  ].map(card => card.InstanceId));

  const isYourTurn = state.PlayerTurn === 2 && !isProcyonAnimating;
  const interactionInstruction = dragAndDropDisabled
    ? 'Select a card, then click a highlighted array.'
    : 'Select a card, then drop it into an array.';
  const statusNotice = state.Phase === 'GAME_OVER' 
    ? 'GAME OVER'
    : isYourTurn 
      ? pendingPlacementCard
        ? 'Card placed. Choose a highlighted capture array.'
        : selectedCard
          ? 'Card armed. Place it on its own array first.'
          : interactionInstruction
      : 'House is considering a response.';

  const getTargetForStack = (card: ProcyonCard, stackId: number) => {
    if (pendingPlacementCardId === card.InstanceId) {
      return card.ValidTargets.includes(stackId) ? stackId : null;
    }
    if (stackId === card.Type) {
      if (card.ValidTargets.includes(0)) return 0;
      if (card.ValidTargets.length > 0) return CAPTURE_PLACEMENT_TARGET;
    }
    return null;
  };

  const handleDrop = (event: React.DragEvent<HTMLButtonElement>, stackId: number) => {
    event.preventDefault();
    const transferredCardId = parseInt(event.dataTransfer.getData('text/plain'), 10);
    const cardId = Number.isNaN(transferredCardId) ? draggedCardId.current : transferredCardId;
    const card = state.PlayerHand.find(candidate => candidate.InstanceId === cardId);
    const targetId = card ? getTargetForStack(card, stackId) : null;
    setDragOverStackId(null);
    draggedCardId.current = null;
    if (card && targetId !== null) {
      handleTargetClick(targetId);
    }
  };

  return (
    <div className="procyon-bolt-game">
      <div className="game-layout">
        <aside className="telemetry-column">
          <div className="eyebrow">TELEMETRY // GAME STATE</div>
          <h1>Procyon</h1>
          <p className="panel-copy">A tactical stack game of timing, counters, and controlled chaos.</p>

          <div className="status-card active">
            <div className="status-card-header"><span>ROUND STATUS</span><span className="procyon-status-dot">ACTIVE</span></div>
            <strong>{isYourTurn ? 'YOUR TURN' : 'HOUSE THINKING'}</strong>
            <small>{statusNotice}</small>
          </div>

          {dragAndDropDisabled && (
            <div className="procyon-browser-notice" role="status" aria-live="polite">
              <strong>CLICK MODE ACTIVE</strong>
              <span>Drag-and-drop is disabled in Chromium-based browsers due to Chromium issue 547549661.</span>
              <span>Use Firefox for drag-and-drop, or select a card, click its own array, then click a highlighted capture array. <a href="https://issuetracker.google.com/issues/547549661" target="_blank" rel="noreferrer">View issue</a></span>
            </div>
          )}

          <div className="stat-grid">
            <div className="stat-card"><span>WAGER</span><strong><Coins size={14} /> {state.Wager.toLocaleString()}</strong><small>CREDITS</small></div>
            <div className="stat-card"><span>PAYOUT</span><strong>{state.Payout.toLocaleString()}</strong><small>CREDITS</small></div>
            <div className="stat-card"><span>YOUR SCORE</span><strong className="cyan-text">{String(playerScore).padStart(2, '0')}</strong><small>ARRAY POINTS</small></div>
            <div className="stat-card"><span>HOUSE SCORE</span><strong className="red-text">{String(houseScore).padStart(2, '0')}</strong><small>ARRAY POINTS</small></div>
          </div>

          <div className="telemetry-panel">
            <div className="panel-heading"><span>SUPERNOVA EVENTS</span><Zap size={14} /></div>
            <div className="nova-meter"><div style={{ width: `${(state.SupernovasPlayed / 9) * 100}%` }} /></div>
            <div className="meter-labels"><span>{state.SupernovasPlayed} TRIGGERED</span><span>9 LIMIT</span></div>
          </div>

          {state.CommanderOwner !== 0 && (
            <div className="telemetry-panel commander-badge-panel">
              <div className="panel-heading"><span>COMMANDER ADVANTAGE</span><Gem size={14} /></div>
              <div className="badge-row">
                <div className="badge-icon"><img src={getProcyonAssetPath('commanderbadge.png')} alt="" /></div>
                <div>
                  <strong>{state.CommanderOwner === 2 ? 'YOU HAVE ADVANTAGE' : 'HOUSE HAS ADVANTAGE'}</strong>
                  <small>+1 POINT // +1 DRAW</small>
                </div>
              </div>
            </div>
          )}

          <div className="procyon-action-controls">
            {practiceMode && <div className="eyebrow" style={{ textAlign: 'center' }}>PRACTICE MODE — NO WAGER</div>}
            <div className="procyon-play-card-slot">
              {selectedCard?.ValidTargets.includes(0) ? (
                <SectorumButton onClick={() => handleTargetClick(0)} disabled={loading || isProcyonAnimating}>
                  PLAY CARD
                </SectorumButton>
              ) : (
                <span className="procyon-play-card-placeholder" aria-hidden="true" />
              )}
            </div>
            <SectorumButton
              variant={practiceMode ? 'secondary' : 'danger'}
              onClick={() => practiceMode ? handleForfeit() : setShowForfeitModal(true)}
              disabled={loading || isProcyonAnimating}
              style={{ width: '100%' }}
            >
              {practiceMode ? 'EXIT PRACTICE' : 'FORFEIT'}
            </SectorumButton>
          </div>
        </aside>

        <section className="table-column">

          <div className="game-table" ref={tableRef}>
            <div className="table-stars" />
            <div className="table-grid" />
            
            <div className="house-zone" ref={houseZoneRef}>
              <div className="zone-label"><span>HOUSE // HIDDEN HAND</span><small>{state.HouseHandCount} CARDS IN RESERVE</small></div>
              <div className="house-hand">
                <div className="card-back small-back house-deck">
                  <img src={getProcyonAssetPath('cardbackred.png')} alt="House Deck" />
                  <span>{state.HouseDeckCount}</span>
                </div>
                {Array.from({ length: state.HouseHandCount }).map((_, i) => (
                  <div className="card-back small-back" key={i}>
                    <img src={getProcyonAssetPath('cardbackred.png')} alt={`House hidden card ${i + 1}`} />
                    <span>H-{i+1}</span>
                  </div>
                ))}
              </div>
              <div className="house-score" ref={houseScoreRef}><span>HOUSE</span><strong>{String(houseScore).padStart(2, '0')}</strong><small>PTS</small></div>
            </div>

            <svg className="route-map" viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true">
              <defs>
                <marker id="procyon-arrowhead" markerWidth="7" markerHeight="7" refX="6.2" refY="3.5" orient="auto" markerUnits="strokeWidth">
                  <path d="M 0 0 L 7 3.5 L 0 7 L 1.6 3.5 z" />
                </marker>
              </defs>
              {ROUTES.map(route => {
                const routeCard = pendingPlacementCard || selectedCard;
                const isActive = Boolean(pendingPlacementCard && pendingPlacementCard.Type === route.from && routeCard?.ValidTargets.includes(route.to));
                return <path key={`${route.from}-${route.to}`} className={`route-edge ${isActive ? 'active' : ''}`} d={route.path} />;
              })}
            </svg>
            
            <div className="array-board">
              {STACK_LAYOUT_ORDER.map((stackId, index) => {
                const stack = state.BoardStacks[stackId] || [];
                const pendingCardForStack = pendingPlacementCard?.Type === stackId ? pendingPlacementCard : null;
                const displayedStack = pendingCardForStack ? [pendingCardForStack, ...stack] : stack;
                const info = STACK_INFO[stackId];
                const targetId = activeCard ? getTargetForStack(activeCard, stackId) : null;
                const isTarget = targetId !== null;
                const isDragOver = dragOverStackId === stackId;
                
                return (
                  <button
                    type="button"
                    ref={(element) => { stackRefs.current[stackId] = element; }}
                    aria-label={TYPE_ACCESSIBLE_LABELS[stackId]}
                    aria-disabled={!isTarget}
                    tabIndex={isTarget ? 0 : -1}
                    className={`stack-zone stack-id-${stackId} stack-${info.tone} ${isTarget ? 'drop-ready procyon-target-pulse' : ''} ${isDragOver ? 'drag-over' : ''}`}
                    key={stackId}
                    onDragOver={dragAndDropDisabled ? undefined : (event) => {
                      const draggedCard = state.PlayerHand.find(card => card.InstanceId === draggedCardId.current);
                      if (!draggedCard || getTargetForStack(draggedCard, stackId) === null) return;
                      event.preventDefault();
                      event.dataTransfer.dropEffect = 'move';
                      setDragOverStackId(stackId);
                    }}
                    onDragLeave={dragAndDropDisabled ? undefined : () => setDragOverStackId(current => current === stackId ? null : current)}
                    onDrop={dragAndDropDisabled ? undefined : (event) => handleDrop(event, stackId)}
                    onClick={() => targetId !== null ? handleTargetClick(targetId) : null}
                  >
                    <div className="stack-header">
                      <span>{String(index + 1).padStart(2, '0')}</span>
                      <div><strong>{info.title}</strong><small>{info.subtitle}</small></div>
                    </div>
                    <div className="stack-cards">
                      {displayedStack.slice(0, 3).reverse().map((card, cardIndex) => (
                        <MiniCard card={card} key={card.InstanceId} offset={cardIndex} hidden={animatedCardIds.has(card.InstanceId)} />
                      ))}
                      {displayedStack.length === 0 && (
                        <img
                          src={getWhiteAssetPath(stackId)} 
                          className="procyon-white-silhouette"
                          alt="" 
                        />
                      )}
                    </div>
                    {displayedStack.length > 0 && (
                      <div className="stack-footer" aria-label={`${displayedStack.length} cards, ${sumCardValues(displayedStack)} points`}>
                        <span>{displayedStack.length} CARDS</span>
                        <strong>{sumCardValues(displayedStack)} PTS</strong>
                      </div>
                    )}
                  </button>
                );
              })}

              <div className="holding-zone" aria-label="Supernova holding pile" ref={holdingZoneRef}>
                <div className="holding-cards">
                  {holdingStack.slice(0, 3).reverse().map((card, cardIndex) => (
                    <MiniCard card={card} key={card.InstanceId} offset={cardIndex} hidden={animatedCardIds.has(card.InstanceId)} />
                  ))}
                  {holdingStack.length === 0 && (
                    <img src={getProcyonAssetPath('cardwhiteborder.png')} className="holding-ghost" alt="" />
                  )}
                </div>
                <span>{holdingStack.length} HOLDING · {sumCardValues(holdingStack)} PTS</span>
              </div>
            </div>

            {state.CommanderOwner !== 0 && (
              <div
                className={`procyon-commander-marker ${state.CommanderOwner === 1 ? 'house' : 'player'}`}
                aria-label={state.CommanderOwner === 2 ? 'You have Commander advantage' : 'House has Commander advantage'}
              >
                <img src={getProcyonAssetPath('commanderbadge.png')} alt="" />
                <span>{state.CommanderOwner === 2 ? 'YOU' : 'HOUSE'}</span>
              </div>
            )}

            {playerPlayAnimation && (
              <TravelAnimationView
                animation={playerPlayAnimation}
                className="procyon-player-play-animation"
                alt="Player card in play"
              />
            )}

            {playerDealAnimation && (
              <TravelAnimationView
                animation={playerDealAnimation}
                className="procyon-player-deal-animation"
                alt="Player card being dealt"
              />
            )}

            {captureAnimation && (
              <TravelAnimationView
                animation={captureAnimation}
                className="procyon-capture-animation"
                alt="Captured card in transit"
              />
            )}

            {housePlayAnimation && (
              <TravelAnimationView
                animation={housePlayAnimation}
                className="procyon-house-play-animation"
                alt="House card in play"
                owner={1}
              />
            )}

            {supernovaExplosion && (
              <img
                className="procyon-supernova-explosion"
                src={getProcyonAssetPath('fireballexploding.png')}
                alt="Supernova explosion"
                style={{
                  left: supernovaExplosion.left,
                  top: supernovaExplosion.top,
                  width: supernovaExplosion.width,
                  height: supernovaExplosion.height,
                }}
              />
            )}

            <div className="player-zone">
              <div className="player-score" ref={playerScoreRef}><span>YOU</span><strong>{String(playerScore).padStart(2, '0')}</strong><small>PTS</small></div>
              <div className="zone-label"><span>COMMANDER // YOUR HAND</span><small>{state.PlayerHand.length} CARDS READY</small></div>
              <div className="player-hand">
                <div className="card-back player-deck" ref={playerDeckRef}>
                  <img src={getProcyonAssetPath('cardbackblue.png')} alt="Player Deck" />
                  <span>{state.PlayerDeckCount}</span>
                </div>
                {state.PlayerHand.map((card) => (
                  <GameCardView
                    card={card}
                    key={card.InstanceId}
                    selected={selectedCardId === card.InstanceId}
                    hidden={pendingPlacementCardId === card.InstanceId || animatedCardIds.has(card.InstanceId)}
                    onRef={(element) => { playerCardRefs.current[card.InstanceId] = element; }}
                    onClick={() => handleCardClick(card.InstanceId)}
                    onDragStart={dragAndDropDisabled ? undefined : (event) => {
                      draggedCardId.current = card.InstanceId;
                      setSelectedCardId(card.InstanceId);
                      event.dataTransfer.setData('text/plain', card.InstanceId.toString());
                      event.dataTransfer.effectAllowed = 'move';
                    }}
                    onDragEnd={dragAndDropDisabled ? undefined : () => {
                      draggedCardId.current = null;
                      setDragOverStackId(null);
                    }}
                  />
                ))}
                {state.PlayerHand.length === 0 && <div className="hand-empty"><Trophy size={20} /> HAND DEPLOYED // RESET TO RELOAD</div>}
              </div>
            </div>

            <div className="table-footer-line">
              <span>PROCYON // {practiceMode ? 'PRACTICE' : 'LIVE'} TABLE</span>
              <span>PHASE: {state.Phase}</span>
              <span>REV {state.Revision}</span>
            </div>
            
            {state.Phase === 'GAME_OVER' && !isProcyonAnimating && (
              <div role="alert" className="procyon-result-overlay">
                <div className="status-card active procyon-result-card">
                  <div className="status-card-header" style={{ justifyContent: 'center' }}><span>FINAL RESULT</span></div>
                  <strong style={{ fontSize: '32px' }}>{playerScore > houseScore ? 'PLAYER VICTORY' : 'HOUSE WINS'}</strong>
                  <small style={{ fontSize: '14px', marginTop: 15 }}>Player {playerScore} — House {houseScore}</small>
                  <SectorumButton style={{ marginTop: 20, width: '100%' }} onClick={quitToSelector}>RETURN TO CASINO</SectorumButton>
                </div>
              </div>
            )}
          </div>
        </section>
      </div>

      {showForfeitModal && (
        <div className="absolute inset-0 z-50 flex items-center justify-center bg-black/80 backdrop-blur-sm">
          <div className="status-card active" style={{ minWidth: 300 }}>
             <div className="status-card-header"><span>WARNING</span></div>
             <strong style={{ fontSize: '22px' }}>Forfeit Game?</strong>
             <small style={{ marginTop: 10 }}>You will lose your entire wager. This action cannot be undone.</small>
             <div style={{ display: 'flex', gap: '10px', marginTop: '20px' }}>
               <SectorumButton variant="secondary" onClick={() => setShowForfeitModal(false)}>CANCEL</SectorumButton>
               <SectorumButton variant="danger" onClick={handleForfeit} disabled={loading}>CONFIRM FORFEIT</SectorumButton>
             </div>
          </div>
        </div>
      )}
    </div>
  );
};

export const ProcyonGame = React.memo(ProcyonGameView);
