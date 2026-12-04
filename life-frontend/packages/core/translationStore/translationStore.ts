import { setTranslationSource, type Language } from '../translate/translate';
import type { SecureKeyValueStore } from '../sessionTokenStorage/sessionTokenStorage';
import type { TranslationBundle, TranslationClient } from '../translationClient/translationClient';

export const TRANSLATION_CACHE_KEY_PREFIX = 'life.translations.';

// `revision` cambia cada vez que se aplica un paquete nuevo, para que la interfaz se vuelva a pintar.
export type TranslationState = { ready: boolean; revision: number };

export type TranslationStore = {
  getState: () => TranslationState;
  // Aplica la caché local, la actualiza desde ModulApp Translation y marca el store como listo.
  start: (language: Language) => Promise<void>;
  // Consulta el servicio y aplica el paquete si su versión cambió; nunca lanza error.
  refresh: (language: Language) => Promise<void>;
  // Repite `refresh` cada `intervalMs`; devuelve la función que detiene la repetición.
  startAutoRefresh: (language: Language, intervalMs: number) => () => void;
  lookup: (key: string, language: Language) => string | undefined;
  subscribe: (listener: () => void) => () => void;
};

function isRecordOfStrings(value: unknown): value is Record<string, string> {
  return (
    typeof value === 'object' &&
    value !== null &&
    Object.values(value).every((item) => typeof item === 'string')
  );
}

export function isTranslationBundle(value: unknown): value is TranslationBundle {
  if (typeof value !== 'object' || value === null) {
    return false;
  }
  const candidate = value as Record<string, unknown>;
  return (
    typeof candidate.language === 'string' &&
    isRecordOfStrings(candidate.versions) &&
    isRecordOfStrings(candidate.texts)
  );
}

function sameVersions(left: Record<string, string>, right: Record<string, string>): boolean {
  const keys = Object.keys(left);
  return keys.length === Object.keys(right).length && keys.every((key) => left[key] === right[key]);
}

/**
 * Sin cliente (servicio no configurado) el store queda listo de inmediato y `translate` usa el
 * diccionario local. Un paquete nuevo solo reemplaza al vigente cuando se descargó completo: una
 * descarga fallida lo deja intacto. La actualización corre en segundo plano y no bloquea el inicio.
 */
export function createTranslationStore(
  storage: SecureKeyValueStore,
  client?: TranslationClient,
): TranslationStore {
  let state: TranslationState = { ready: false, revision: 0 };
  let active: TranslationBundle | null = null;
  let inFlight: Promise<void> | null = null;
  const listeners = new Set<() => void>();

  function publish(next: Partial<TranslationState>) {
    state = { ...state, ...next };
    listeners.forEach((listener) => listener());
  }

  function setReady() {
    if (!state.ready) publish({ ready: true });
  }

  async function readCache(language: Language): Promise<TranslationBundle | null> {
    try {
      const raw = await storage.get(TRANSLATION_CACHE_KEY_PREFIX + language);
      const parsed: unknown = raw === null ? null : JSON.parse(raw);
      return isTranslationBundle(parsed) ? parsed : null;
    } catch {
      return null;
    }
  }

  async function download(language: Language) {
    if (!client) return;
    try {
      const fresh = await client.fetchBundle(language);
      if (active?.language === language && sameVersions(active.versions, fresh.versions)) return;
      active = fresh;
      publish({ revision: state.revision + 1 });
      await storage.set(TRANSLATION_CACHE_KEY_PREFIX + language, JSON.stringify(fresh));
    } catch {
      // Sin red o con error del servicio se conserva el paquete vigente, o el diccionario local.
    }
  }

  function refresh(language: Language): Promise<void> {
    inFlight ??= download(language).finally(() => {
      inFlight = null;
    });
    return inFlight;
  }

  function lookup(key: string, language: Language): string | undefined {
    return active?.language === language ? active.texts[key] : undefined;
  }

  return {
    getState: () => state,
    async start(language) {
      setTranslationSource(lookup);
      active = await readCache(language);
      if (active) setReady();
      await refresh(language);
      setReady();
    },
    refresh,
    startAutoRefresh(language, intervalMs) {
      const timer = setInterval(() => void refresh(language), intervalMs);
      return () => clearInterval(timer);
    },
    lookup,
    subscribe(listener) {
      listeners.add(listener);
      return () => listeners.delete(listener);
    },
  };
}
