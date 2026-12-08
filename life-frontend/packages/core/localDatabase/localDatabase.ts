import type { LocalCollection, LocalRecord, LocalRecordMap } from '@life/types';

export type LocalScope = {
  userId: string;
  workspaceId: string;
};

export type LocalDatabaseDriver = {
  get: (scope: LocalScope, collection: LocalCollection, id: string) => Promise<string | null>;
  list: (scope: LocalScope, collection: LocalCollection) => Promise<string[]>;
  put: (scope: LocalScope, collection: LocalCollection, id: string, data: string) => Promise<void>;
  remove: (scope: LocalScope, collection: LocalCollection, id: string) => Promise<void>;
  removeUser: (userId: string) => Promise<void>;
};

export type LocalRepository<T extends LocalRecord> = {
  list: () => Promise<T[]>;
  get: (id: string) => Promise<T | null>;
  save: (record: T) => Promise<void>;
  remove: (id: string) => Promise<void>;
};

export type LocalDatabase = {
  createId: () => string;
  repository: <C extends LocalCollection>(
    collection: C,
    scope: LocalScope,
  ) => LocalRepository<LocalRecordMap[C]>;
  clearUser: (userId: string) => Promise<void>;
};

export type LocalDatabaseConfig = {
  driver: LocalDatabaseDriver;
  createId: () => string;
};

const GUID_PATTERN = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

function parseRecord<T extends LocalRecord>(data: string): T | null {
  try {
    const value: unknown = JSON.parse(data);
    const isRecord = typeof value === 'object' && value !== null && 'id' in value;
    return isRecord ? (value as T) : null;
  } catch {
    return null;
  }
}

export function createLocalDatabase({ driver, createId }: LocalDatabaseConfig): LocalDatabase {
  return {
    createId,
    repository<C extends LocalCollection>(collection: C, scope: LocalScope) {
      type Item = LocalRecordMap[C];
      if (!scope.userId || !scope.workspaceId) {
        throw new Error('A local repository needs a user and a workspace.');
      }
      return {
        async list() {
          const rows = await driver.list(scope, collection);
          return rows
            .map((data) => parseRecord<Item>(data))
            .filter((record): record is Item => record !== null);
        },
        async get(id: string) {
          const data = await driver.get(scope, collection, id);
          return data === null ? null : parseRecord<Item>(data);
        },
        async save(record: Item) {
          if (!GUID_PATTERN.test(record.id)) {
            throw new Error('A local record id must be a GUID.');
          }
          await driver.put(scope, collection, record.id, JSON.stringify(record));
        },
        remove: (id: string) => driver.remove(scope, collection, id),
      };
    },
    clearUser: (userId) => driver.removeUser(userId),
  };
}
