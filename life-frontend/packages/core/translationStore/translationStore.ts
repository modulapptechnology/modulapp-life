import { setTranslationSource, type Language } from '../translate/translate';
import type { SecureKeyValueStore } from '../sessionTokenStorage/sessionTokenStorage';
import type { TranslationBundle, TranslationClient } from '../translationClient/translationClient';

export const TRANSLATION_CACHE_KEY_PREFIX = 'life.translations.';

export type TranslationState = { ready: boolean };

export type TranslationStore = {
  getState: () => TranslationState;
  // Aplica la caché local, la actualiza desde ModulApp Translation y marca el store como listo.
  start: (language: Language) => Promise<void>;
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
 * diccionario local. Una actualización obtenida con caché vigente se guarda y se muestra en el
 * siguiente inicio, para no cambiar los textos de una pantalla ya abierta.
 */
export function createTranslationStore(
  storage: SecureKeyValueStore,
  client?: TranslationClient,
): TranslationStore {
  let state: TranslationState = { ready: false };
  let active: TranslationBundle | null = null;
  const listeners = new Set<() => void>();

  function setReady() {
    if (state.ready) return;
    state = { ready: true };
    listeners.forEach((listener) => listener());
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

  async function refresh(language: Language, cached: TranslationBundle | null) {
    if (!client) return;
    try {
      const fresh = await client.fetchBundle(language);
      if (cached && sameVersions(cached.versions, fresh.versions)) return;
      if (!cached) active = fresh;
      await storage.set(TRANSLATION_CACHE_KEY_PREFIX + language, JSON.stringify(fresh));
    } catch {
      // Sin red o con error del servicio se conserva la caché, o el diccionario local si no hay.
    }
  }

  function lookup(key: string, language: Language): string | undefined {
    return active?.language === language ? active.texts[key] : undefined;
  }

  return {
    getState: () => state,
    async start(language) {
      setTranslationSource(lookup);
      const cached = await readCache(language);
      active = cached;
      if (cached) setReady();
      await refresh(language, cached);
      setReady();
    },
    lookup,
    subscribe(listener) {
      listeners.add(listener);
      return () => listeners.delete(listener);
    },
  };
}
