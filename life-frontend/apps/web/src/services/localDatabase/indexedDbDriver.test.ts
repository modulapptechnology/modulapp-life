import 'fake-indexeddb/auto';
import { createIndexedDbDriver } from './indexedDbDriver';

const scope = { userId: 'u-1', workspaceId: 'w-1' };

let databases = 0;

async function setup() {
  const name = `life-test-${++databases}`;
  const driver = createIndexedDbDriver(name);
  await driver.put(scope, 'tasks', 'id-1', 'mine');
  await driver.put({ userId: 'u-1', workspaceId: 'w-2' }, 'tasks', 'id-2', 'other workspace');
  await driver.put({ userId: 'u-2', workspaceId: 'w-1' }, 'tasks', 'id-3', 'other user');
  await driver.put(scope, 'events', 'id-4', 'other collection');
  return { driver, name };
}

describe('createIndexedDbDriver', () => {
  it('lista solo los registros del usuario, el espacio y la colección', async () => {
    const { driver } = await setup();

    const rows = await driver.list(scope, 'tasks');

    expect(rows).toEqual(['mine']);
  });

  it('conserva los datos al volver a abrir la base', async () => {
    const { name } = await setup();

    const data = await createIndexedDbDriver(name).get(scope, 'tasks', 'id-1');

    expect(data).toBe('mine');
  });

  it('elimina un registro', async () => {
    const { driver } = await setup();

    await driver.remove(scope, 'tasks', 'id-1');

    expect(await driver.get(scope, 'tasks', 'id-1')).toBeNull();
  });

  it('elimina los datos de un usuario sin tocar los de otro', async () => {
    const { driver } = await setup();

    await driver.removeUser('u-1');

    expect([
      await driver.list(scope, 'tasks'),
      await driver.list(scope, 'events'),
      await driver.list({ userId: 'u-1', workspaceId: 'w-2' }, 'tasks'),
      await driver.list({ userId: 'u-2', workspaceId: 'w-1' }, 'tasks'),
    ]).toEqual([[], [], [], ['other user']]);
  });
});
