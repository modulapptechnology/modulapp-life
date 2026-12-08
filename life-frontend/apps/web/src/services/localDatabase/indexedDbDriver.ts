import { pendingMigrations } from '@life/core';
import type { LocalDatabaseDriver } from '@life/core';

const STORE = 'records';
const AFTER_ANY_STRING: IDBValidKey = [];

export const INDEXED_DB_MIGRATIONS: ((database: IDBDatabase) => void)[] = [
  (database) => {
    database.createObjectStore(STORE);
  },
];

function toPromise<T>(request: IDBRequest<T>): Promise<T> {
  return new Promise((resolve, reject) => {
    request.onsuccess = () => resolve(request.result);
    request.onerror = () => reject(request.error);
  });
}

function open(name: string): Promise<IDBDatabase> {
  const request = indexedDB.open(name, INDEXED_DB_MIGRATIONS.length);
  request.onupgradeneeded = (event) => {
    pendingMigrations(INDEXED_DB_MIGRATIONS, event.oldVersion).forEach((migration) =>
      migration(request.result),
    );
  };
  return toPromise(request);
}

export function createIndexedDbDriver(name = 'life'): LocalDatabaseDriver {
  let ready: Promise<IDBDatabase> | null = null;

  function connect(): Promise<IDBDatabase> {
    ready ??= open(name)
      .then((database) => {
        database.onversionchange = () => {
          database.close();
          ready = null;
        };
        return database;
      })
      .catch((error: unknown) => {
        ready = null;
        throw error;
      });
    return ready;
  }

  async function run<T>(
    mode: IDBTransactionMode,
    operation: (store: IDBObjectStore) => IDBRequest<T>,
  ): Promise<T> {
    const database = await connect();
    const transaction = database.transaction(STORE, mode);
    const done = new Promise<void>((resolve, reject) => {
      transaction.oncomplete = () => resolve();
      transaction.onabort = () => reject(transaction.error);
    });
    const request = operation(transaction.objectStore(STORE));
    await done;
    return request.result;
  }

  return {
    async get({ userId, workspaceId }, collection, id) {
      const data = await run<string | undefined>('readonly', (store) =>
        store.get([userId, workspaceId, collection, id]),
      );
      return data ?? null;
    },
    list: ({ userId, workspaceId }, collection) =>
      run<string[]>('readonly', (store) =>
        store.getAll(
          IDBKeyRange.bound(
            [userId, workspaceId, collection],
            [userId, workspaceId, collection, AFTER_ANY_STRING],
          ),
        ),
      ),
    async put({ userId, workspaceId }, collection, id, data) {
      await run('readwrite', (store) => store.put(data, [userId, workspaceId, collection, id]));
    },
    async remove({ userId, workspaceId }, collection, id) {
      await run('readwrite', (store) => store.delete([userId, workspaceId, collection, id]));
    },
    async removeUser(userId) {
      await run('readwrite', (store) =>
        store.delete(IDBKeyRange.bound([userId], [userId, AFTER_ANY_STRING])),
      );
    },
  };
}
