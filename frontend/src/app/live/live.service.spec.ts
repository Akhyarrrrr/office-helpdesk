import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { HubConnection } from '@microsoft/signalr';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { SessionUser } from '../api/api.models';
import { AuthService } from '../auth/auth.service';
import { HUB_FACTORY, LiveService } from './live.service';

const flush = () => new Promise((resolve) => setTimeout(resolve));

function fakeHub() {
  const handlers = new Map<string, (payload: unknown) => void>();
  return {
    handlers,
    on: vi.fn((name: string, fn: (payload: unknown) => void) => handlers.set(name, fn)),
    onreconnected: vi.fn(),
    start: vi.fn().mockResolvedValue(undefined),
    stop: vi.fn().mockResolvedValue(undefined),
  };
}

describe('LiveService', () => {
  const user = signal<SessionUser | null>(null);
  let hubs: ReturnType<typeof fakeHub>[];
  const person = (id: string) => ({ id }) as SessionUser;

  beforeEach(() => {
    user.set(null);
    hubs = [];
    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: { user } },
        {
          provide: HUB_FACTORY,
          useValue: () => {
            const hub = fakeHub();
            hubs.push(hub);
            return Promise.resolve(hub as unknown as HubConnection);
          },
        },
      ],
    });
  });

  it('connects once a session exists and relays events', async () => {
    const live = TestBed.inject(LiveService);
    const changed = vi.fn();
    live.ticketChanged$.subscribe(changed);
    TestBed.tick();
    await flush();
    expect(hubs).toHaveLength(0);

    user.set(person('maya'));
    TestBed.tick();
    await flush();
    expect(hubs).toHaveLength(1);
    expect(hubs[0].start).toHaveBeenCalled();

    hubs[0].handlers.get('ticketChanged')!({ ticketId: 't1', version: 3 });
    expect(changed).toHaveBeenCalledWith({ ticketId: 't1', version: 3 });
  });

  it('reconnects on switch and disconnects on sign-out', async () => {
    TestBed.inject(LiveService);
    user.set(person('maya'));
    TestBed.tick();
    await flush();
    user.set(person('arif'));
    TestBed.tick();
    await flush();
    expect(hubs).toHaveLength(2);
    expect(hubs[0].stop).toHaveBeenCalled();

    user.set(null);
    TestBed.tick();
    await flush();
    expect(hubs[1].stop).toHaveBeenCalled();
    expect(hubs).toHaveLength(2);
  });

  it('drops a hub that finished loading after the person signed out', async () => {
    let release!: () => void;
    const loaded = new Promise<void>((resolve) => (release = resolve));
    const hub = fakeHub();
    TestBed.overrideProvider(HUB_FACTORY, {
      useValue: async () => {
        await loaded;
        return hub as unknown as HubConnection;
      },
    });
    TestBed.inject(LiveService);
    user.set(person('maya'));
    TestBed.tick();
    await flush();
    user.set(null);
    TestBed.tick();
    await flush();

    release();
    await flush();
    expect(hub.start).not.toHaveBeenCalled();
  });
});
