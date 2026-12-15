import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { sectorumApi } from '../api/client';
import { SectorInspector } from '../features/map/SectorInspector';
import { VisitedSectorData, type MapNote, type Player } from '../models';
import { useMapStore } from '../state/mapStore';
import { usePlayerStore, useSessionStore } from '../state/stores';

describe('SectorInspector map notes', () => {
  const note: MapNote = {
    mapNoteID: 77,
    galaxyID: 1,
    sectorNumber: 42,
    playerID: 9,
    goodSector: true,
    warningSector: false,
    badSector: false,
    notes: 'Safe trading stop',
  };

  beforeEach(() => {
    useSessionStore.setState({ sessionGuid: 'test-session' });
    usePlayerStore.setState({ player: { galaxyID: 1, locationType: 1, currentSectorNumber: 1 } as Player });
    useMapStore.setState({
      visitedSectors: [Object.assign(new VisitedSectorData(), { galaxyID: 1, sectorNumber: 42 })],
      mapNotes: { 42: note },
      error: null,
      isLoading: false,
    });
    vi.spyOn(sectorumApi.map, 'deleteMapNote').mockResolvedValue(undefined);
  });

  afterEach(() => {
    vi.restoreAllMocks();
    useMapStore.setState({ visitedSectors: [], mapNotes: {}, error: null, isLoading: false });
    usePlayerStore.setState({ player: null });
    useSessionStore.setState({ sessionGuid: '' });
  });

  it('removes the saved classification and note text', async () => {
    render(<SectorInspector sectorNumber={42} onClose={() => undefined} />);

    expect(screen.getByText('SAFE')).toBeInTheDocument();
    expect(screen.getByText('Safe trading stop')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'REMOVE NOTE' }));

    await waitFor(() => expect(screen.getByText('No notes for this sector.')).toBeInTheDocument());
    expect(sectorumApi.map.deleteMapNote).toHaveBeenCalledWith(77, 1, 'test-session');
    expect(screen.queryByText('SAFE')).not.toBeInTheDocument();
    expect(screen.queryByText('Safe trading stop')).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'ADD NOTE' })).toBeInTheDocument();
  });
});
