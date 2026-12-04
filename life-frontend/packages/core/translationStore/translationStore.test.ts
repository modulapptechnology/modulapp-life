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
    const store = createTranslationStore(storage, createClient(new Error('sin red')));

    await store.start('es');

    expect(translate('module.tasks', 'es')).toBe('Quehaceres');
  });

  it('queda listo con el texto local cuando no hay caché ni conexión', async () => {
    const store = createTranslationStore(createStorage(), createClient(new Error('sin red')));

    await store.start('es');

    expect([store.getState().ready, translate('module.tasks', 'es')]).toEqual([true, 'Tareas']);
  });

  it('guarda la versión más reciente sin cambiar los textos de la sesión abierta', async () => {
    const storage = createStorage({ [CACHE_KEY]: JSON.stringify(bundle('v1', 'Quehaceres')) });
    const store = createTranslationStore(storage, createClient(bundle('v2', 'Pendientes')));

    await store.start('es');

    expect([translate('module.tasks', 'es'), JSON.parse(storage.data[CACHE_KEY]).versions]).toEqual(
      ['Quehaceres', { c1: 'v2' }],
    );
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
});
