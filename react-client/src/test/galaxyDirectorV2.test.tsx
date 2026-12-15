import React from 'react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen } from '@testing-library/react';
import { sectorumApi, type GalaxyPulseItemDto, type SinceYouWereAwaySummaryDto } from '../api/client';
import { GalaxyPulsePanel } from '../features/activity/GalaxyPulsePanel';
import { GalaxyPulseModal } from '../features/activity/GalaxyPulseModal';
import { LoginEventsModal } from '../components/game/LoginEventsModal';
import { usePlayerStore, useSessionStore } from '../state/stores';
import type { Player } from '../models';

const mockPulseItems: GalaxyPulseItemDto[] = [
  {
    eventId: 101,
    storylineId: 'story-101',
    title: 'Plasma Storm Over Epsilon Sector',
    category: 'Crisis',
    phase: 'Active',
    narrative: 'High radiation emissions detected across core shipping corridors.',
    locationDisplay: 'Sector 42',
    sectorNumber: 42,
    portId: null,
    portName: '',
    commodity: 'fuel',
    priceModifierPct: 35,
    remainingHours: 18,
    expiresAtUtc: '2026-10-05T00:00:00Z',
    isMajorEvent: true,
    cooperativeProgress: null,
    isRelevantToPlayer: false,
    relevanceReason: '',
  },
  {
    eventId: 102,
    storylineId: 'story-102',
    title: 'Relief Convoy to Outer Rim Port',
    category: 'Economic',
    phase: 'Active',
    narrative: 'Colony station demands massive grain and medical deliveries.',
    locationDisplay: 'Sector 88 (Outpost Alpha)',
    sectorNumber: 88,
    portId: 5,
    portName: 'Outpost Alpha',
    commodity: 'organics',
    priceModifierPct: -20,
    remainingHours: 36,
    expiresAtUtc: '2026-10-06T00:00:00Z',
    isMajorEvent: false,
    cooperativeProgress: {
      objectiveType: 'CommodityDelivery',
      targetAmount: 10000,
      currentAmount: 4500,
      unit: 'tons',
      progressPct: 45,
    },
    isRelevantToPlayer: true,
    relevanceReason: 'Nearby asset stationed in sector 88',
  },
  {
    eventId: 103,
    storylineId: 'story-103',
    title: 'Ghost Signals in the Expanse',
    category: 'Rumor',
    phase: 'Rumor',
    narrative: 'Scanners picked up anomalous subspace echoes.',
    locationDisplay: 'Sector 99',
    sectorNumber: 99,
    portId: null,
    portName: '',
    commodity: '',
    priceModifierPct: null,
    remainingHours: 12,
    expiresAtUtc: '2026-10-04T12:00:00Z',
    isMajorEvent: false,
    cooperativeProgress: null,
    isRelevantToPlayer: false,
    relevanceReason: '',
  },
];

const mockAwaySummary: SinceYouWereAwaySummaryDto = {
  previousConnectionUtc: '2026-10-03T18:00:00Z',
  currentConnectionUtc: '2026-10-03T20:20:00Z',
  totalActiveEvents: 3,
  items: [
    {
      eventId: 101,
      headline: 'Plasma Storm Over Epsilon Sector erupted.',
      category: 'Crisis',
      significance: 'Major',
      isRelevantToPlayer: false,
      relevanceBadge: '',
    },
    {
      eventId: 102,
      headline: 'Relief Convoy to Outer Rim Port requires supplies near your assets.',
      category: 'Economic',
      significance: 'Relevant',
      isRelevantToPlayer: true,
      relevanceBadge: 'Sector 88',
    },
  ],
};

describe('Galaxy Director V2 Frontend UI', () => {
  beforeEach(() => {
    vi.restoreAllMocks();
    usePlayerStore.setState({
      player: {
        playerID: 1,
        galaxyID: 10,
        playerName: 'Captain Vega',
      } as unknown as Player,
    });
    useSessionStore.setState({
      sessionGuid: 'test-session-guid',
    });
  });

  it('renders GalaxyPulsePanel with telemetry feeds and filters correctly', async () => {
    vi.spyOn(sectorumApi, 'getGalaxyPulse').mockResolvedValue(mockPulseItems);

    render(<GalaxyPulsePanel />);

    // Check loading/loaded header
    expect(await screen.findByText('GALAXY PULSE TELEMETRY')).toBeInTheDocument();

    // Verify stats chips
    expect(screen.getByText('ACTIVE SIGNALS')).toBeInTheDocument();
    expect(screen.getByText('MAJOR CRISES')).toBeInTheDocument();
    expect(screen.getByText('COOPERATIVE EFFORTS')).toBeInTheDocument();

    // Verify item content rendered
    expect(screen.getByText('Plasma Storm Over Epsilon Sector')).toBeInTheDocument();
    expect(screen.getByText('Relief Convoy to Outer Rim Port')).toBeInTheDocument();

    // Check cooperative progress track
    expect(screen.getByText(/4,500 \/ 10,000 tons/)).toBeInTheDocument();
    expect(screen.getByText('45% Complete')).toBeInTheDocument();

    // Test filter tabs: Major Crises
    const majorBtn = screen.getByRole('button', { name: /Major Crises/i });
    fireEvent.click(majorBtn);

    expect(screen.getByText('Plasma Storm Over Epsilon Sector')).toBeInTheDocument();
    expect(screen.queryByText('Relief Convoy to Outer Rim Port')).not.toBeInTheDocument();

    // Test filter tabs: Cooperative Directives
    const coopBtn = screen.getByRole('button', { name: /Cooperative Directives/i });
    fireEvent.click(coopBtn);

    expect(screen.queryByText('Plasma Storm Over Epsilon Sector')).not.toBeInTheDocument();
    expect(screen.getByText('Relief Convoy to Outer Rim Port')).toBeInTheDocument();
  });

  it('renders GalaxyPulseModal when open', async () => {
    vi.spyOn(sectorumApi, 'getGalaxyPulse').mockResolvedValue(mockPulseItems);
    const onClose = vi.fn();

    render(<GalaxyPulseModal isOpen onClose={onClose} />);

    expect(await screen.findByText('GALAXY PULSE')).toBeInTheDocument();
    expect(screen.getByText('Plasma Storm Over Epsilon Sector')).toBeInTheDocument();
  });

  it('renders LoginEventsModal with "While You Were Away" summary items', () => {
    const onClose = vi.fn();
    const onOpenGalaxyPulse = vi.fn();

    render(
      <LoginEventsModal
        events={[]}
        awaySummary={mockAwaySummary}
        isOpen
        onClose={onClose}
        onOpenGalaxyPulse={onOpenGalaxyPulse}
      />,
    );

    // Section header and date
    expect(screen.getByText('WHILE YOU WERE AWAY')).toBeInTheDocument();
    expect(screen.getByText(/Plasma Storm Over Epsilon Sector erupted/i)).toBeInTheDocument();
    expect(screen.getByText(/Relief Convoy to Outer Rim Port requires supplies/i)).toBeInTheDocument();
    expect(screen.getByText('MAJOR CRISIS')).toBeInTheDocument();

    // Galaxy Pulse button
    const viewPulseBtns = screen.getAllByRole('button', { name: /GALAXY PULSE/i });
    expect(viewPulseBtns.length).toBeGreaterThan(0);
    fireEvent.click(viewPulseBtns[0]);
    expect(onOpenGalaxyPulse).toHaveBeenCalledTimes(1);

    // Close button
    const closeBtn = screen.getByRole('button', { name: 'CLOSE' });
    fireEvent.click(closeBtn);
    expect(onClose).toHaveBeenCalledTimes(1);
  });

  it('SectorumApi dispatches getgalaxypulse and getawayactivity commands properly', async () => {
    const commandSpy = vi.spyOn(sectorumApi as any, 'command');

    commandSpy.mockResolvedValueOnce(JSON.stringify(mockPulseItems));
    const pulseResult = await sectorumApi.getGalaxyPulse(10, 'session-123');
    expect(commandSpy).toHaveBeenCalledWith('getgalaxypulse', [10], 'session-123');
    expect(pulseResult).toHaveLength(3);
    expect(pulseResult[0].title).toBe('Plasma Storm Over Epsilon Sector');

    commandSpy.mockResolvedValueOnce(JSON.stringify(mockAwaySummary));
    const awayResult = await sectorumApi.getSinceYouWereAwaySummary(10, 'session-123');
    expect(commandSpy).toHaveBeenCalledWith('getawayactivity', [10], 'session-123');
    expect(awayResult.items).toHaveLength(2);
    expect(awayResult.items[0].significance).toBe('Major');
  });
});
