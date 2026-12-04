import { createTtlCache } from './ttlCache';

describe('createTtlCache', () => {
  it('reutiliza el valor mientras está vigente', async () => {
    const cache = createTtlCache(1000, () => 0);
    const load = jest.fn(() => Promise.resolve('datos'));

    await cache.getOrLoad('a', load);
    const segundo = await cache.getOrLoad('a', load);

    expect(segundo).toBe('datos');
    expect(load).toHaveBeenCalledTimes(1);
  });

  it('vuelve a consultar cuando la vigencia terminó', async () => {
    let ahora = 0;
    const cache = createTtlCache(1000, () => ahora);
    const load = jest.fn(() => Promise.resolve('datos'));
    await cache.getOrLoad('a', load);

    ahora = 1000;
    await cache.getOrLoad('a', load);

    expect(load).toHaveBeenCalledTimes(2);
  });

  it('con force se salta la caché y renueva el valor', async () => {
    const cache = createTtlCache(1000, () => 0);
    const load = jest.fn().mockResolvedValueOnce('viejo').mockResolvedValueOnce('nuevo');
    await cache.getOrLoad('a', load);

    const forzado = await cache.getOrLoad('a', load, true);
    const siguiente = await cache.getOrLoad('a', load);

    expect(forzado).toBe('nuevo');
    expect(siguiente).toBe('nuevo');
  });

  it('comparte una sola petición entre llamadas simultáneas de la misma clave', async () => {
    const cache = createTtlCache(1000, () => 0);
    const load = jest.fn(() => Promise.resolve('datos'));

    const resultados = await Promise.all([cache.getOrLoad('a', load), cache.getOrLoad('a', load)]);

    expect(resultados).toEqual(['datos', 'datos']);
    expect(load).toHaveBeenCalledTimes(1);
  });

  it('no guarda un error y reintenta en la siguiente llamada', async () => {
    const cache = createTtlCache(1000, () => 0);
    const load = jest.fn().mockRejectedValueOnce(new Error('falla')).mockResolvedValueOnce('ok');
    await cache.getOrLoad('a', load).catch(() => undefined);

    const reintento = await cache.getOrLoad('a', load);

    expect(reintento).toBe('ok');
  });

  it('separa los valores por clave', async () => {
    const cache = createTtlCache(1000, () => 0);

    const a = await cache.getOrLoad('espacio-a:tasks', () => Promise.resolve('A'));
    const b = await cache.getOrLoad('espacio-b:tasks', () => Promise.resolve('B'));

    expect([a, b]).toEqual(['A', 'B']);
  });
});
