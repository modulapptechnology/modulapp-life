import type { SyncChange } from '@life/types';
import { createLocalDatabase } from '../localDatabase/localDatabase';
import type { LocalDatabaseDriver, LocalScope } from '../localDatabase/localDatabase';
import { createSessionStore } from '../sessionStore/sessionStore';
import { createSyncQueue } from './syncQueue';

const user = { id: 'u-1', name: 'ana@life.test' };
const scope: LocalScope = { userId: user.id, workspaceId: 'w-1' };
const taskId = '3f2b8c1a-9d4e-4f6a-8b7c-1e2d3a4b5c6d';
const projectId = '7a1c5e90-2b3d-4c8f-9a6e-0d4f8b2c1a35';

const createTask: SyncChange = {
  entityType: 'task',
  entityId: taskId,
  kind: 'Create',
  payload: { title: 'Comprar pan', priority: 'Low' },
  baseVersion: null,
};

const updateTask: SyncChange = {
  entityType: 'task',
  entityId: taskId,
  kind: 'Update',
  payload: { title: 'Comprar leche' },
  baseVersion: 'v1',
};

const deleteTask: SyncChange = {
  entityType: 'task',
  entityId: taskId,
  kind: 'Delete',
  baseVersion: 'v2',
};

const createProject: SyncChange = {
  entityType: 'project',
  entityId: projectId,
  kind: 'Create',
  payload: { name: 'Casa' },
  baseVersion: null,
};

function createDriver(): LocalDatabaseDriver {
  const rows = new Map<string, string>();
  const keyOf = ({ userId, workspaceId }: LocalScope, collection: string, id = '') =>
    `${userId}|${workspaceId}|${collection}|${id}`;
  return {
    get: async (target, collection, id) => rows.get(keyOf(target, collection, id)) ?? null,
    list: async (target, collection) =>
      [...rows].filter(([key]) => key.startsWith(keyOf(target, collection))).map(([, row]) => row),
    put: async (target, collection, id, data) => {
      rows.set(keyOf(target, collection, id), data);
    },
    remove: async (target, collection, id) => {
      rows.delete(keyOf(target, collection, id));
    },
    removeUser: async (userId) => {
      [...rows.keys()]
        .filter((key) => key.startsWith(`${userId}|`))
        .forEach((key) => rows.delete(key));
    },
  };
}

function setup(driver = createDriver()) {
  let created = 0;
  const database = createLocalDatabase({
    driver,
    createId: () => `00000000-0000-4000-8000-${String(++created).padStart(12, '0')}`,
  });
  const store = createSessionStore({ user });
  const queue = createSyncQueue({ database, store });
  return { driver, database, store, queue };
}

describe('createSyncQueue', () => {
  it('registra los cambios en orden, con identificador único, estado y versión de origen', async () => {
    const { queue } = setup();

    await Promise.all([queue.enqueue(scope, createProject), queue.enqueue(scope, updateTask)]);

    const operations = await queue.list(user.id);
    expect(operations).toMatchObject([
      { sequence: 1, status: 'pending', entityId: projectId, workspaceId: 'w-1' },
      { sequence: 2, status: 'pending', entityId: taskId, baseVersion: 'v1' },
    ]);
    expect(new Set(operations.map((operation) => operation.id)).size).toBe(2);
  });

  it('conserva la cola al reiniciar la app', async () => {
    const first = setup();
    await first.queue.enqueue(scope, createTask);

    const restarted = setup(first.driver);

    expect(await restarted.queue.list(user.id)).toEqual(await first.queue.list(user.id));
  });

  it('compacta las ediciones de un registro nuevo en la creación sin perder su posición', async () => {
    const { queue } = setup();
    await queue.enqueue(scope, createTask);
    await queue.enqueue(scope, createProject);

    await queue.enqueue(scope, updateTask);

    expect(await queue.list(user.id)).toMatchObject([
      { kind: 'Create', payload: { title: 'Comprar leche', priority: 'Low' }, sequence: 1 },
      { entityId: projectId },
    ]);
  });

  it('compacta ediciones sucesivas con el resultado final y la versión original', async () => {
    const { queue } = setup();
    await queue.enqueue(scope, updateTask);

    await queue.enqueue(scope, { ...updateTask, payload: { priority: 'High' }, baseVersion: 'v9' });

    expect(await queue.list(user.id)).toMatchObject([
      { kind: 'Update', payload: { title: 'Comprar leche', priority: 'High' }, baseVersion: 'v1' },
    ]);
  });

  it('no deja nada cuando se elimina un registro que nunca se envió', async () => {
    const { queue } = setup();
    await queue.enqueue(scope, createTask);

    await queue.enqueue(scope, deleteTask);

    expect(await queue.list(user.id)).toEqual([]);
  });

  it('convierte la edición en eliminación al final de la cola', async () => {
    const { queue } = setup();
    await queue.enqueue(scope, updateTask);
    await queue.enqueue(scope, createProject);

    await queue.enqueue(scope, deleteTask);

    expect(await queue.list(user.id)).toMatchObject([
      { entityId: projectId },
      { entityId: taskId, kind: 'Delete', payload: null, baseVersion: 'v1' },
    ]);
  });

  it('no compacta una operación que ya se envió', async () => {
    const { queue } = setup();
    await queue.enqueue(scope, createTask);
    const [sent] = await queue.list(user.id);
    await queue.setStatus(user.id, sent.id, 'sending');

    await queue.enqueue(scope, updateTask);

    expect(await queue.list(user.id)).toMatchObject([
      { kind: 'Create', status: 'sending', payload: { title: 'Comprar pan' } },
      { kind: 'Update', status: 'pending' },
    ]);
  });

  it('no adelanta una edición que depende de un registro creado después', async () => {
    const { queue } = setup();
    await queue.enqueue(scope, updateTask);
    await queue.enqueue(scope, createProject);

    await queue.enqueue(scope, { ...updateTask, payload: { projectId } });

    const operations = await queue.list(user.id);
    expect(operations.map((operation) => operation.entityId)).toEqual([taskId, projectId, taskId]);
  });

  it('no compacta el mismo registro entre espacios de trabajo', async () => {
    const { queue } = setup();
    await queue.enqueue(scope, updateTask);

    await queue.enqueue({ ...scope, workspaceId: 'w-2' }, updateTask);

    expect(await queue.list(user.id)).toHaveLength(2);
  });

  it('actualiza el contador de pendientes al encolar y al quitar', async () => {
    const { queue, store } = setup();
    await queue.enqueue(scope, createTask);
    await queue.enqueue(scope, createProject);
    const [first] = await queue.list(user.id);

    await queue.remove(user.id, first.id);

    expect(store.getState().pendingOperations).toBe(1);
  });

  it('recupera el contador de pendientes al abrir la sesión', async () => {
    const previous = setup();
    await previous.queue.enqueue(scope, createTask);
    const { queue, store } = setup(previous.driver);

    queue.start();
    await queue.setStatus(user.id, 'inexistente', 'failed');

    expect(store.getState().pendingOperations).toBe(1);
  });

  it('elimina la cola con los datos locales del usuario', async () => {
    const { queue, database } = setup();
    await queue.enqueue(scope, createTask);

    await database.clearUser(user.id);

    expect(await queue.list(user.id)).toEqual([]);
  });
});
