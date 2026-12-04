import {
  TRANSLATION_CIRCUIT_BREAK_MS,
  TRANSLATION_CIRCUIT_FAILURE_THRESHOLD,
  TRANSLATION_RETRY_BASE_DELAY_MS,
  TRANSLATION_RETRY_COUNT,
} from '@life/constants';
import { setTranslationSource, type Language } from '../translate/translate';
import type { SecureKeyValueStore } from '../sessionTokenStorage/sessionTokenStorage';
import type { TranslationBundle, TranslationClient } from '../translationClient/translationClient';

export const TRANSLATION_CACHE_KEY_PREFIX = 'life.translations.';

// `revision` cambia cada vez que se aplica un paquete nuevo, para que la interfaz se vuelva a pintar.
export type TranslationState = { ready: boolean; revision: number };

export type TranslationResilienceOptions = {
  retryCount?: number;
  retryBaseDelayMs?: number;
  circuitFailureThreshold?: number;
  circuitBreakMs?: number;
  now?: () => number;
  wait?: (ms: number) => Promise<void>;
  warn?: (message: string) => void;
};

export type TranslationStore = {
  getState: () => TranslationState;
  // Aplica la caché local, la actualiza desde ModulApp Translation y marca el store como listo.
  start: (language: Language) => Promise<void>;
  // Consulta el servicio (con reintentos y circuito de corte) y aplica el paquete si su versión cambió; nunca lanza error.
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
 * Un fallo se reintenta en segundo plano con una espera que se duplica (1 s, 2 s, 4 s); tras varios
 * fallos seguidos el circuito se abre y no se consulta el servicio hasta que pasa su tiempo de corte.
 * El arranque solo espera el primer intento, de modo que un servicio caído nunca retrasa la app.
 * Sin cliente (servicio no configurado) el store queda listo de inmediato y `translate` usa el
 * diccionario local. Un paquete nuevo solo reemplaza al vigente cuando se descargó completo: una
 * descarga fallida lo deja intacto. La actualización corre en segundo plano y no bloquea el inicio.
 */
export function createTranslationStore(
  storage: SecureKeyValueStore,
  client?: TranslationClient,
  options: TranslationResilienceOptions = {},
): TranslationStore {
  const {
    retryCount = TRANSLATION_RETRY_COUNT,
    retryBaseDelayMs = TRANSLATION_RETRY_BASE_DELAY_MS,
    circuitFailureThreshold = TRANSLATION_CIRCUIT_FAILURE_THRESHOLD,
    circuitBreakMs = TRANSLATION_CIRCUIT_BREAK_MS,
    now = Date.now,
    wait = (ms: number) => new Promise<void>((resolve) => setTimeout(resolve, ms)),
    warn = (message: string) => console.warn(message),
  } = options;
  let consecutiveFailures = 0;
  let circuitOpenUntil = 0;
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

  // Devuelve true si el servicio respondió, aunque el paquete no haya cambiado.
  async function attempt(language: Language): Promise<boolean> {
    if (!client) return true;
    try {
      const fresh = await client.fetchBundle(language);
      if (active?.language === language && sameVersions(active.versions, fresh.versions))
        return true;
      active = fresh;
      publish({ revision: state.revision + 1 });
      await storage.set(TRANSLATION_CACHE_KEY_PREFIX + language, JSON.stringify(fresh));
      return true;
    } catch {
      // Sin red o con error del servicio se conserva el paquete vigente, o el diccionario local.
      return false;
    }
  }

  function recordFailure(language: Language) {
    consecutiveFailures += 1;
    warn(
      `ModulApp Translation no respondió para el idioma ${language} (fallo ${consecutiveFailures}).`,
    );
    if (consecutiveFailures >= circuitFailureThreshold) {
      circuitOpenUntil = now() + circuitBreakMs;
      warn(
        `ModulApp Translation falló ${consecutiveFailures} veces seguidas: no se consulta durante ${circuitBreakMs / 1000} s.`,
      );
    }
  }

  // `onFirstAttempt` avisa cuando termina el primer intento, o de inmediato si el circuito está abierto.
  async function download(language: Language, onFirstAttempt?: () => void) {
    if (!client) {
      onFirstAttempt?.();
      return;
    }
    for (let retry = 0; ; retry += 1) {
      if (now() < circuitOpenUntil) {
        onFirstAttempt?.();
        return;
      }
      const succeeded = await attempt(language);
      if (retry === 0) onFirstAttempt?.();
      if (succeeded) {
        consecutiveFailures = 0;
        circuitOpenUntil = 0;
        return;
      }
      recordFailure(language);
      if (retry >= retryCount) return;
      await wait(retryBaseDelayMs * 2 ** retry);
    }
  }

  function refresh(language: Language, onFirstAttempt?: () => void): Promise<void> {
    if (inFlight) {
      onFirstAttempt?.();
      return inFlight;
    }
    inFlight = download(language, onFirstAttempt).finally(() => {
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
      await new Promise<void>((resolve) => {
        void refresh(language, resolve);
      });
      setReady();
    },
    refresh: (language) => refresh(language),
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
