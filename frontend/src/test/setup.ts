import '@testing-library/jest-dom/vitest';
import { cleanup } from '@testing-library/react';
import { afterAll, afterEach, beforeAll, vi } from 'vitest';
import { hubs } from './fakeHub';
import { server } from './server';

vi.mock('../features/dashboard/api/dashboardConnection', () => import('./fakeHub'));

beforeAll(() => server.listen({ onUnhandledRequest: 'error' }));

afterEach(() => {
  cleanup();
  server.resetHandlers();
  hubs.length = 0;
});

afterAll(() => server.close());
