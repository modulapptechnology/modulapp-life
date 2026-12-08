import type { LocalTask } from '@life/types';
import { createLocalDatabase } from './localDatabase';
import type { LocalDatabaseDriver, LocalScope } from './localDatabase';

const scope: LocalScope = { userId: 'u-1', workspaceId: 'w-1' };

const task: LocalTask = {
  id: '3f2b8c1a-9d4e-4f6a-8b7c-1e2d3a4b5c6d',
  updatedAt: '2026-12-08T12:00:00Z',
  title: 'Comprar pan',
  description: null,
  status: 'Todo',
  priority: 'Medium',
  plannedAt: null,
  dueAt: null,
  assigneeId: null,
  parentTaskId: null,
};

function createDriver(rows: string[] = []) {
  return {
    get: jest.fn().mockResolvedValue(rows[0] ?? null),
    list: jest.fn().mockResolvedValue(rows),
    put: jest.fn().mockResolvedValue(undefined),
    remove: jest.fn().mockResolvedValue(undefined),
    removeUser: jest.fn().mockResolvedValue(undefined),
  } satisfies LocalDatabaseDriver;
}

function setup(rows?: string[]) {
  const driver = createDriver(rows);
  const database = createLocalDatabase({ driver, createId: () => task.id });
  return { driver, database };
}

describe('createLocalDatabase', () => {
  it('guarda el registro aislado por usuario, espacio y colección', async () => {
    const { driver, database } = setup();

    await database.repository('tasks', scope).save(task);

    expect(driver.put).toHaveBeenCalledWith(scope, 'tasks', task.id, JSON.stringify(task));
  });

  it('descarta los valores ilegibles al listar', async () => {
    const { database } = setup([JSON.stringify(task), 'roto', 'null']);

    const records = await database.repository('tasks', scope).list();

    expect(records).toEqual([task]);
  });

  it('devuelve null cuando el registro no existe', async () => {
    const { database } = setup();

    const record = await database.repository('tasks', scope).get(task.id);

    expect(record).toBeNull();
  });

  it('rechaza un id que no es GUID', async () => {
    const { database } = setup();

    const saving = database.repository('tasks', scope).save({ ...task, id: '1' });

    await expect(saving).rejects.toThrow('GUID');
  });

  it('rechaza un repositorio sin espacio de trabajo', () => {
    const { database } = setup();

    const open = () => database.repository('tasks', { userId: 'u-1', workspaceId: '' });

    expect(open).toThrow('workspace');
  });

  it('elimina los datos del usuario indicado', async () => {
    const { driver, database } = setup();

    await database.clearUser('u-1');

    expect(driver.removeUser).toHaveBeenCalledWith('u-1');
  });
});
