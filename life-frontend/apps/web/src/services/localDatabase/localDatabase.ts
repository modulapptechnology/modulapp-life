import { createLocalDatabase } from '@life/core';
import { createIndexedDbDriver } from './indexedDbDriver';

export const localDatabase = createLocalDatabase({
  driver: createIndexedDbDriver(),
  createId: () => crypto.randomUUID(),
});
