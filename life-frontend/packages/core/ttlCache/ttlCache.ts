export type TtlCache = {
  // Devuelve el valor vigente de la clave; si venció o no existe, ejecuta `load` y lo guarda.
  // Las llamadas simultáneas con la misma clave comparten una sola petición.
  getOrLoad: <T>(key: string, load: () => Promise<T>, force?: boolean) => Promise<T>;
  clear: () => void;
};

type Entry = { value: unknown; expiresAt: number };

export function createTtlCache(ttlMs: number, now: () => number = Date.now): TtlCache {
  const entries = new Map<string, Entry>();
  const pending = new Map<string, Promise<unknown>>();

  return {
    getOrLoad<T>(key: string, load: () => Promise<T>, force = false): Promise<T> {
      const entry = entries.get(key);
      if (!force && entry && entry.expiresAt > now()) return Promise.resolve(entry.value as T);

      const running = pending.get(key);
      if (!force && running) return running as Promise<T>;

      const request = load().then((value) => {
        entries.set(key, { value, expiresAt: now() + ttlMs });
        return value;
      });
      const tracked = request.finally(() => {
        if (pending.get(key) === tracked) pending.delete(key);
      });
      pending.set(key, tracked);
      return tracked;
    },
    clear() {
      entries.clear();
      pending.clear();
    },
  };
}
