import { setTranslationSource, translate } from '../translate/translate';
import type { TranslationBundle, TranslationClient } from '../translationClient/translationClient';
import { TRANSLATION_CACHE_KEY_PREFIX, createTranslationStore } from './translationStore';

const CACHE_KEY = `${TRANSLATION_CACHE_KEY_PREFIX}es`;

function createStorage(initial: Record<string, string> = {}) {
  const data = { ...initial };
  return {
    data,
    get: jest.fn((key: string) => Promise.resolve(data[key] ?? null)),
    set: jest.fn((key: string, value: string) => {
      data[key] = value;
      return Promise.resolve();
    }),
    remove: jest.fn((key: string) => {
      delete data[key];
      return Promise.resolve();
    }),
  };
}

function bundle(version: string, text: string): TranslationBundle {
  return { language: 'es', versions: { c1: version }, texts: { 'module.tasks': text } };
}

function createClient(result: TranslationBundle | Error): TranslationClient {
  return {
    fetchBundle: jest.fn(() =>
      result instanceof Error ? Promise.reject(result) : Promise.resolve(result),
    ),
  };
}

const NO_RETRIES = { retryCount: 0, warn: jest.fn() };

afterEach(() => setTranslationSource(undefined));

describe('translationStore', () => {
  it('muestra los textos obtenidos de ModulApp Translation y los guarda en la caché', async () => {
    const storage = createStorage();
    const store = createTranslationStore(storage, createClient(bundle('v1', 'Quehaceres')));

    await store.start('es');

    expect([translate('module.tasks', 'es'), JSON.parse(storage.data[CACHE_KEY]).versions]).toEqual(
      ['Quehaceres', { c1: 'v1' }],
    );
  });

  it('devuelve el texto local cuando la clave no tiene traducción remota', async () => {
    const store = createTranslationStore(createStorage(), createClient(bundle('v1', 'Quehaceres')));

    await store.start('es');

    expect(translate('module.agenda', 'es')).toBe('Agenda');
  });

  it('devuelve la clave cuando no existe ni remota ni local', async () => {
    const store = createTranslationStore(createStorage(), createClient(bundle('v1', 'Quehaceres')));

    await store.start('es');

    expect(translate('clave.inexistente', 'es')).toBe('clave.inexistente');
  });

  it('usa la caché local cuando no hay conexión', async () => {
    const storage = createStorage({ [CACHE_KEY]: JSON.stringify(bundle('v1', 'Quehaceres')) });
    const store = createTranslationStore(storage, createClient(new Error('sin red')), NO_RETRIES);

    await store.start('es');

    expect(translate('module.tasks', 'es')).toBe('Quehaceres');
  });

  it('queda listo con el texto local cuando no hay caché ni conexión', async () => {
    const store = createTranslationStore(
      createStorage(),
      createClient(new Error('sin red')),
      NO_RETRIES,
    );

    await store.start('es');

    expect([store.getState().ready, translate('module.tasks', 'es')]).toEqual([true, 'Tareas']);
  });

  it('aplica la versión más reciente en la sesión abierta y la guarda en la caché', async () => {
    const storage = createStorage({ [CACHE_KEY]: JSON.stringify(bundle('v1', 'Quehaceres')) });
    const store = createTranslationStore(storage, createClient(bundle('v2', 'Pendientes')));

    await store.start('es');

    expect([translate('module.tasks', 'es'), JSON.parse(storage.data[CACHE_KEY]).versions]).toEqual(
      ['Pendientes', { c1: 'v2' }],
    );
  });

  it('conserva el paquete vigente cuando la descarga falla', async () => {
    const storage = createStorage({ [CACHE_KEY]: JSON.stringify(bundle('v1', 'Quehaceres')) });
    const store = createTranslationStore(storage, createClient(new Error('sin red')), NO_RETRIES);

    await store.start('es');
    await store.refresh('es');

    expect([translate('module.tasks', 'es'), JSON.parse(storage.data[CACHE_KEY]).versions]).toEqual(
      ['Quehaceres', { c1: 'v1' }],
    );
  });

  it('cambia la revisión y avisa a los suscriptores cuando aplica un paquete nuevo', async () => {
    const storage = createStorage({ [CACHE_KEY]: JSON.stringify(bundle('v1', 'Quehaceres')) });
    const client = createClient(bundle('v1', 'Quehaceres'));
    const store = createTranslationStore(storage, client);
    await store.start('es');
    const listener = jest.fn();
    store.subscribe(listener);
    (client.fetchBundle as jest.Mock).mockResolvedValue(bundle('v2', 'Pendientes'));

    await store.refresh('es');

    expect([store.getState().revision, listener.mock.calls.length]).toEqual([1, 1]);
  });

  it('comparte una sola descarga entre actualizaciones simultáneas', async () => {
    const client = createClient(bundle('v1', 'Quehaceres'));
    const store = createTranslationStore(createStorage(), client);

    await Promise.all([store.refresh('es'), store.refresh('es')]);

    expect(client.fetchBundle).toHaveBeenCalledTimes(1);
  });

  it('consulta el servicio en cada intervalo hasta que se detiene', async () => {
    jest.useFakeTimers();
    const client = createClient(bundle('v1', 'Quehaceres'));
    const store = createTranslationStore(createStorage(), client);
    const stop = store.startAutoRefresh('es', 1000);

    await jest.advanceTimersByTimeAsync(3000);
    stop();
    await jest.advanceTimersByTimeAsync(3000);

    jest.useRealTimers();
    expect(client.fetchBundle).toHaveBeenCalledTimes(3);
  });

  it('no reescribe la caché cuando la versión publicada es la misma', async () => {
    const storage = createStorage({ [CACHE_KEY]: JSON.stringify(bundle('v1', 'Quehaceres')) });
    const store = createTranslationStore(storage, createClient(bundle('v1', 'Quehaceres')));

    await store.start('es');

    expect(storage.set).not.toHaveBeenCalled();
  });

  it('descarta una caché dañada y usa los textos remotos', async () => {
    const storage = createStorage({ [CACHE_KEY]: '{no es json' });
    const store = createTranslationStore(storage, createClient(bundle('v1', 'Quehaceres')));

    await store.start('es');

    expect(translate('module.tasks', 'es')).toBe('Quehaceres');
  });

  it('queda listo de inmediato y usa el texto local cuando no hay servicio configurado', async () => {
    const store = createTranslationStore(createStorage());

    await store.start('es');

    expect([store.getState().ready, translate('module.tasks', 'es')]).toEqual([true, 'Tareas']);
  });

  it('avisa a los suscriptores cuando queda listo', async () => {
    const store = createTranslationStore(createStorage());
    const listener = jest.fn();
    store.subscribe(listener);

    await store.start('es');

    expect(listener).toHaveBeenCalledTimes(1);
  });

  it('reintenta con una espera que se duplica hasta que el servicio responde', async () => {
    const client = createClient(bundle('v1', 'Quehaceres'));
    (client.fetchBundle as jest.Mock)
      .mockRejectedValueOnce(new Error('sin red'))
      .mockRejectedValueOnce(new Error('sin red'));
    const wait = jest.fn(() => Promise.resolve());
    const store = createTranslationStore(createStorage(), client, { wait, warn: jest.fn() });

    await store.start('es');
    await store.refresh('es');

    expect([wait.mock.calls, translate('module.tasks', 'es')]).toEqual([
      [[1000], [2000]],
      'Quehaceres',
    ]);
  });

  it('se detiene en el límite de reintentos y conserva el texto local', async () => {
    const client = createClient(new Error('sin red'));
    const wait = jest.fn(() => Promise.resolve());
    const store = createTranslationStore(createStorage(), client, {
      wait,
      warn: jest.fn(),
      circuitFailureThreshold: 10,
    });

    await store.start('es');
    await store.refresh('es');

    expect([
      (client.fetchBundle as jest.Mock).mock.calls.length,
      wait.mock.calls,
      translate('module.tasks', 'es'),
    ]).toEqual([4, [[1000], [2000], [4000]], 'Tareas']);
  });

  it('abre el circuito tras varios fallos seguidos y no consulta hasta que pasa el corte', async () => {
    const client = createClient(new Error('sin red'));
    let time = 0;
    const store = createTranslationStore(createStorage(), client, {
      wait: () => Promise.resolve(),
      warn: jest.fn(),
      now: () => time,
      circuitFailureThreshold: 2,
      circuitBreakMs: 60000,
    });
    await store.refresh('es');
    const callsWhenOpened = (client.fetchBundle as jest.Mock).mock.calls.length;

    await store.refresh('es');
    time = 61000;
    await store.refresh('es');

    expect([callsWhenOpened, (client.fetchBundle as jest.Mock).mock.calls.length]).toEqual([2, 3]);
  });

  it('registra cada fallo del servicio sin incluir la clave de API', async () => {
    const warn = jest.fn();
    const store = createTranslationStore(
      createStorage(),
      createClient(new Error('X-Api-Key: secreto')),
      {
        retryCount: 1,
        wait: () => Promise.resolve(),
        warn,
      },
    );

    await store.refresh('es');

    expect(warn.mock.calls.flat().join(' ')).not.toContain('secreto');
    expect(warn).toHaveBeenCalledTimes(2);
  });

  it('no retrasa el arranque con los reintentos: queda listo tras el primer intento', async () => {
    const client = createClient(new Error('sin red'));
    let release: () => void = () => undefined;
    const wait = jest.fn(() => new Promise<void>((resolve) => (release = resolve)));
    const store = createTranslationStore(createStorage(), client, { wait, warn: jest.fn() });

    await store.start('es');

    expect([store.getState().ready, wait.mock.calls.length]).toEqual([true, 1]);
    release();
  });
});
