import { describe, expect, it } from 'vitest';
import { arif, detail } from '../testing';
import { buildThread } from './thread';
import { trackerFor } from './tracker';

const states = (v: ReturnType<typeof trackerFor>) => v.segments.map((s) => s.state);

describe('trackerFor', () => {
  it('maps New to the first segment', () => {
    const view = trackerFor({ status: 'New', assignedTo: null });
    expect(view.current).toBe(1);
    expect(states(view)).toEqual(['now', 'todo', 'todo', 'todo', 'todo']);
    expect(view.nowLabel).toBe('Reported');
  });

  it('fills Picked up when an in-progress ticket has an assignee', () => {
    const view = trackerFor({ status: 'InProgress', assignedTo: arif });
    expect(view.current).toBe(3);
    expect(states(view)).toEqual(['done', 'done', 'now', 'todo', 'todo']);
    expect(view.nowLabel).toBe('Arif is on it');
  });

  it('stops at Picked up when an in-progress ticket has no assignee', () => {
    expect(states(trackerFor({ status: 'InProgress', assignedTo: null }))).toEqual([
      'done',
      'now',
      'todo',
      'todo',
      'todo',
    ]);
  });

  it('keeps Waiting on segment 3 with the orange tone', () => {
    const view = trackerFor({ status: 'WaitingOnEmployee', assignedTo: arif });
    expect(view.current).toBe(3);
    expect(view.tone).toBe('orange');
    expect(view.nowLabel).toBe('Arif needs you');
  });

  it('maps Resolved to 4 with the green tone and Closed to 5, fully filled', () => {
    const resolved = trackerFor({ status: 'Resolved', assignedTo: arif });
    expect(resolved.current).toBe(4);
    expect(resolved.tone).toBe('green');
    const closed = trackerFor({ status: 'Closed', assignedTo: arif });
    expect(closed.current).toBe(5);
    expect(states(closed)).toEqual(['done', 'done', 'done', 'done', 'done']);
  });
});

describe('buildThread', () => {
  it('opens with the description, sorts by time, and labels internal notes', () => {
    const ticket = detail({
      comments: [
        {
          id: 'c2',
          actor: arif,
          body: 'Private',
          isInternal: true,
          createdAt: '2026-12-02T11:00:00Z',
        },
        {
          id: 'c1',
          actor: arif,
          body: 'Hello',
          isInternal: false,
          createdAt: '2026-12-02T10:00:00Z',
        },
      ],
      activities: [
        {
          id: 'a1',
          actor: arif,
          action: 'Claimed',
          note: null,
          occurredAt: '2026-12-02T09:30:00Z',
        },
        {
          id: 'a2',
          actor: arif,
          action: 'PriorityChanged',
          note: 'Normal → High',
          occurredAt: '2026-12-02T09:40:00Z',
        },
      ],
    });
    const forEmployee = buildThread(ticket, 'maya', false);
    expect(forEmployee.map((i) => i.id)).toEqual(['description', 'a1', 'c1', 'c2']);
    const forTech = buildThread(ticket, 'arif', true);
    expect(forTech.map((i) => i.id)).toEqual(['description', 'a1', 'a2', 'c1', 'c2']);
    expect(forTech.find((i) => i.id === 'c2')).toMatchObject({ internal: true, mine: true });
  });
});
