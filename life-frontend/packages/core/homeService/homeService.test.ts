import type { ApiClient } from '@life/api-client';
import type { ApiResult } from '@life/types';
import { createTtlCache } from '../ttlCache/ttlCache';
import { createHomeService } from './homeService';

function clientWith(result: ApiResult<unknown>) {
  const get = jest.fn().mockResolvedValue(result);
  const client = { get } as unknown as ApiClient;

  return { client, get };
}

describe('createHomeService', () => {
  it('consulta las tareas del espacio y las adapta al modelo de la pantalla', async () => {
    const respuesta: ApiResult<unknown> = {
      kind: 'success',
      status: 200,
      data: {
        items: [
          {
            id: 't1',
            title: 'Pagar',
            status: 'Todo',
            priority: 'High',
            plannedAt: 'p',
            dueAt: 'd',
          },
          {
            id: 't2',
            title: 'Llamar',
            status: 'Todo',
            priority: 'Low',
            plannedAt: 'p',
            dueAt: null,
          },
        ],
      },
    };
    const { client, get } = clientWith(respuesta);
    const service = createHomeService(client, createTtlCache(1000));

    const tareas = await service.tasks('w1');

    expect(get).toHaveBeenCalledWith('/api/v1/workspaces/w1/tasks?pageSize=20');
    expect(tareas).toEqual([
      { id: 't1', title: 'Pagar', status: 'Todo', priority: 'High', dueAt: 'd' },
      { id: 't2', title: 'Llamar', status: 'Todo', priority: 'Low', dueAt: 'p' },
    ]);
  });

  it('adapta eventos y proyectos', async () => {
    const eventos = { items: [{ id: 'e1', title: 'Cita', startsAt: 's', extra: 1 }] };
    const proyectos = { items: [{ id: 'p1', name: 'Casa', status: 'Active', extra: 1 }] };
    const get = jest
      .fn()
      .mockResolvedValueOnce({ kind: 'success', status: 200, data: eventos })
      .mockResolvedValueOnce({ kind: 'success', status: 200, data: proyectos });
    const service = createHomeService({ get } as unknown as ApiClient, createTtlCache(1000));

    const resultado = [await service.events('w1'), await service.projects('w1')];

    expect(resultado).toEqual([
      [{ id: 'e1', title: 'Cita', startsAt: 's', endsAt: null }],
      [{ id: 'p1', name: 'Casa', status: 'Active' }],
    ]);
  });

  it('lanza un error cuando la API no responde con éxito', async () => {
    const { client } = clientWith({ kind: 'notFound', status: 404, problem: {} });
    const service = createHomeService(client, createTtlCache(1000));

    const consulta = service.events('w1');

    await expect(consulta).rejects.toThrow('No se pudo consultar');
  });

  it('reutiliza la caché dentro de su vigencia y la salta con force', async () => {
    const { client, get } = clientWith({ kind: 'success', status: 200, data: { id: 'w1' } });
    const service = createHomeService(
      client,
      createTtlCache(1000, () => 0),
    );
    await service.workspace('w1');
    await service.workspace('w1');

    await service.workspace('w1', { force: true });

    expect(get).toHaveBeenCalledTimes(2);
  });
});
