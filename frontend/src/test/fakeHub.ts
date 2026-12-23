import type { DashboardConnection } from '../features/dashboard/api/dashboardConnection';

/** Substitui o hub nos testes: o teste decide quando conecta, avisa e cai. */
export class FakeHub implements DashboardConnection {
  stopped = false;
  starts = 0;
  failStart = false;
  private changed: () => void = () => {};
  private closed: () => void = () => {};

  start() {
    this.starts += 1;
    return this.failStart ? Promise.reject(new Error('indisponível')) : Promise.resolve();
  }

  stop() {
    this.stopped = true;
    return Promise.resolve();
  }

  on(_event: 'dashboardChanged', handler: () => void) {
    this.changed = handler;
  }

  onclose(handler: () => void) {
    this.closed = handler;
  }

  emitChanged() {
    this.changed();
  }

  emitClose() {
    this.closed();
  }
}

export const hubs: FakeHub[] = [];

export function createDashboardConnection() {
  const hub = new FakeHub();
  hubs.push(hub);
  return hub;
}
