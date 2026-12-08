import { createSqliteDriver, SQLITE_MIGRATIONS } from './sqliteDriver';
import type { SqliteConnection } from './sqliteDriver';

const scope = { userId: 'u-1', workspaceId: 'w-1' };

function setup(userVersion: number) {
  const execAsync = jest.fn().mockResolvedValue(undefined);
  const runAsync = jest.fn().mockResolvedValue(undefined);
  const connection: SqliteConnection = {
    execAsync,
    runAsync,
    getFirstAsync: <T>(source: string) =>
      Promise.resolve(
        (source.startsWith('PRAGMA') ? { user_version: userVersion } : null) as T | null,
      ),
    getAllAsync: <T>() => Promise.resolve([{ data: 'a' }] as T[]),
    withTransactionAsync: (task) => task(),
  };
  const open = jest.fn().mockResolvedValue(connection);
  return { driver: createSqliteDriver(open), open, execAsync, runAsync };
}

describe('createSqliteDriver', () => {
  it('aplica las migraciones pendientes y guarda la versión', async () => {
    const { driver, execAsync } = setup(0);

    await driver.list(scope, 'tasks');

    expect(execAsync.mock.calls.map(([source]) => source)).toEqual([
      ...SQLITE_MIGRATIONS,
      `PRAGMA user_version = ${SQLITE_MIGRATIONS.length}`,
    ]);
  });

  it('no migra y abre una sola vez cuando el esquema está al día', async () => {
    const { driver, open, execAsync } = setup(SQLITE_MIGRATIONS.length);

    await Promise.all([driver.list(scope, 'tasks'), driver.list(scope, 'events')]);

    expect([open.mock.calls.length, execAsync.mock.calls.length]).toEqual([1, 0]);
  });

  it('escribe con los parámetros del usuario y el espacio', async () => {
    const { driver, runAsync } = setup(SQLITE_MIGRATIONS.length);

    await driver.put(scope, 'tasks', 'id-1', 'data');

    expect(runAsync.mock.calls[0][1]).toEqual(['u-1', 'w-1', 'tasks', 'id-1', 'data']);
  });

  it('elimina todos los registros del usuario', async () => {
    const { driver, runAsync } = setup(SQLITE_MIGRATIONS.length);

    await driver.removeUser('u-1');

    expect(runAsync).toHaveBeenCalledWith('DELETE FROM local_records WHERE user_id = ?', ['u-1']);
  });
});
