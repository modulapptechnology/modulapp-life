import { pendingMigrations } from '@life/core';
import type { LocalDatabaseDriver } from '@life/core';

export type SqliteConnection = {
  execAsync: (source: string) => Promise<void>;
  runAsync: (source: string, params: string[]) => Promise<unknown>;
  getFirstAsync: <T>(source: string, params: string[]) => Promise<T | null>;
  getAllAsync: <T>(source: string, params: string[]) => Promise<T[]>;
  withTransactionAsync: (task: () => Promise<void>) => Promise<void>;
};

export const SQLITE_MIGRATIONS = [
  `CREATE TABLE local_records (
    user_id TEXT NOT NULL,
    workspace_id TEXT NOT NULL,
    collection TEXT NOT NULL,
    id TEXT NOT NULL,
    data TEXT NOT NULL,
    PRIMARY KEY (user_id, workspace_id, collection, id)
  )`,
];

const BY_COLLECTION = 'user_id = ? AND workspace_id = ? AND collection = ?';

async function migrate(connection: SqliteConnection): Promise<void> {
  const row = await connection.getFirstAsync<{ user_version: number }>('PRAGMA user_version', []);
  const pending = pendingMigrations(SQLITE_MIGRATIONS, row?.user_version ?? 0);
  if (pending.length === 0) return;
  await connection.withTransactionAsync(async () => {
    for (const migration of pending) {
      await connection.execAsync(migration);
    }
    await connection.execAsync(`PRAGMA user_version = ${SQLITE_MIGRATIONS.length}`);
  });
}

export function createSqliteDriver(open: () => Promise<SqliteConnection>): LocalDatabaseDriver {
  let ready: Promise<SqliteConnection> | null = null;

  function connect(): Promise<SqliteConnection> {
    ready ??= open()
      .then(async (connection) => {
        await migrate(connection);
        return connection;
      })
      .catch((error: unknown) => {
        ready = null;
        throw error;
      });
    return ready;
  }

  return {
    async get({ userId, workspaceId }, collection, id) {
      const connection = await connect();
      const row = await connection.getFirstAsync<{ data: string }>(
        `SELECT data FROM local_records WHERE ${BY_COLLECTION} AND id = ?`,
        [userId, workspaceId, collection, id],
      );
      return row?.data ?? null;
    },
    async list({ userId, workspaceId }, collection) {
      const connection = await connect();
      const rows = await connection.getAllAsync<{ data: string }>(
        `SELECT data FROM local_records WHERE ${BY_COLLECTION}`,
        [userId, workspaceId, collection],
      );
      return rows.map((row) => row.data);
    },
    async put({ userId, workspaceId }, collection, id, data) {
      const connection = await connect();
      await connection.runAsync(
        'INSERT OR REPLACE INTO local_records (user_id, workspace_id, collection, id, data) VALUES (?, ?, ?, ?, ?)',
        [userId, workspaceId, collection, id, data],
      );
    },
    async remove({ userId, workspaceId }, collection, id) {
      const connection = await connect();
      await connection.runAsync(`DELETE FROM local_records WHERE ${BY_COLLECTION} AND id = ?`, [
        userId,
        workspaceId,
        collection,
        id,
      ]);
    },
    async removeUser(userId) {
      const connection = await connect();
      await connection.runAsync('DELETE FROM local_records WHERE user_id = ?', [userId]);
    },
  };
}
