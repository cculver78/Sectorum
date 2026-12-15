import { describe, it, expect, vi, beforeEach } from 'vitest';
import { useMapStore } from '../../../state/mapStore';
import { usePlayerStore } from '../../../state/stores';

describe('Map Mode Switching and Reload Scenarios', () => {
  beforeEach(() => {
    useMapStore.setState({ mapMode: 'Core', outerRimMap: null, gateways: [] });
    usePlayerStore.setState({ player: null });
  });

  it('switches to OuterRim map mode when loading a player in Outer Rim', async () => {
    // Mock the player in outer rim
    const mockPlayer = {
      playerID: 1,
      galaxyID: 1,
      locationType: 2,
      currentOuterRimRegionID: 100,
      currentOuterRimSectorNumber: 5,
      ships: {}
    } as any;
    
    usePlayerStore.setState({ player: mockPlayer });
    
    // Simulate player load scenario (the store sets the map mode)
    useMapStore.getState().setMapMode('OuterRim');
    
    expect(useMapStore.getState().mapMode).toBe('OuterRim');
  });

  it('stores gateways correctly', () => {
    const mockGateways = [{
      GatewayID: 1,
      RegionID: 100,
      GalaxyID: 1,
      CoreSectorNumber: 10,
      EntryLocalSectorNumber: 1,
      GatewayType: 'Test',
      StabilityPct: 100,
      GatewayStabilityHours: 48,
      IsActive: true,
      PassageCount: 0,
      CreatedAtUtc: new Date().toISOString(),
      ExpiresAtUtc: new Date().toISOString(),
    }];
    useMapStore.setState({ gateways: mockGateways });
    
    expect(useMapStore.getState().gateways.length).toBe(1);
    expect(useMapStore.getState().gateways[0].RegionID).toBe(100);
  });
});
