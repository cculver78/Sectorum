import { act, fireEvent, render, screen } from '@testing-library/react';
import React from 'react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { GameNotices } from '../components/game/GameNotices';
import { useNoticeStore } from '../state/noticeStore';

describe('Game Notice System', () => {
  afterEach(() => {
    act(() => useNoticeStore.getState().clearNotices());
    vi.useRealTimers();
  });

  it('adds and bounds notices history to maximum 30 entries', () => {
    useNoticeStore.getState().clearNotices();

    for (let i = 0; i < 35; i++) {
      useNoticeStore.getState().addNotice({
        type: 'info',
        title: `EVENT #${i}`,
        message: `Telemetry update ${i}`,
      });
    }

    const notices = useNoticeStore.getState().notices;
    expect(notices.length).toBe(30);
    expect(notices[0].title).toBe('EVENT #34');
  });

  it('prevents consecutive duplicate notices', () => {
    useNoticeStore.getState().clearNotices();

    useNoticeStore.getState().addNotice({
      type: 'warning',
      title: 'HAZARD',
      message: 'Nav hazard detected',
    });

    useNoticeStore.getState().addNotice({
      type: 'warning',
      title: 'HAZARD',
      message: 'Nav hazard detected',
    });

    const notices = useNoticeStore.getState().notices;
    expect(notices.length).toBe(1);
  });

  it('keeps notices for ten seconds before dismissing them', () => {
    vi.useFakeTimers();
    useNoticeStore.getState().addNotice({ type: 'info', message: 'Readable telemetry' });

    vi.advanceTimersByTime(9_999);
    expect(useNoticeStore.getState().notices).toHaveLength(1);

    vi.advanceTimersByTime(1);
    expect(useNoticeStore.getState().notices).toHaveLength(0);
  });

  it('dismisses a notice when any part of its message is clicked', () => {
    useNoticeStore.getState().addNotice({ type: 'warning', title: 'WARNING', message: 'Click this message' });
    render(React.createElement(GameNotices));

    fireEvent.click(screen.getByText('Click this message'));

    expect(useNoticeStore.getState().notices).toHaveLength(0);
  });
});
