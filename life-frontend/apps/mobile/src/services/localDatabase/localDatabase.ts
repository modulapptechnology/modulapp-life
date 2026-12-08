import { createLocalDatabase } from '@life/core';
import * as Crypto from 'expo-crypto';
import * as SQLite from 'expo-sqlite';
import { createSqliteDriver } from './sqliteDriver';

export const localDatabase = createLocalDatabase({
  driver: createSqliteDriver(() => SQLite.openDatabaseAsync('life.db')),
  createId: () => Crypto.randomUUID(),
});
