import type { TranslationConfig } from '../translationClient/translationClient';

export const APP_ENVIRONMENTS = ['development', 'test', 'production'] as const;

export type AppEnvironment = (typeof APP_ENVIRONMENTS)[number];

export interface AppEnvSource {
  EXPO_PUBLIC_APP_ENV?: string;
  EXPO_PUBLIC_API_URL?: string;
  EXPO_PUBLIC_TRANSLATION_URL?: string;
  EXPO_PUBLIC_TRANSLATION_APPLICATION_ID?: string;
  EXPO_PUBLIC_TRANSLATION_API_KEY?: string;
}

export interface AppEnv {
  appEnv: AppEnvironment;
  apiUrl: string;
  // Sin las tres variables de ModulApp Translation, la app usa los textos locales de respaldo.
  translation: TranslationConfig | null;
}

const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const HTTP_URL = /^https?:\/\/[^\s/]+\S*$/i;

function isAppEnvironment(value: string): value is AppEnvironment {
  return (APP_ENVIRONMENTS as readonly string[]).includes(value);
}

/**
 * Lee y valida las variables públicas del ambiente. Lanza un error que nombra cada variable
 * faltante o inválida, para que la app falle al iniciar y no al llamar a la API.
 */
export function readAppEnv(source: AppEnvSource): AppEnv {
  const appEnv = source.EXPO_PUBLIC_APP_ENV?.trim() ?? '';
  const apiUrl = source.EXPO_PUBLIC_API_URL?.trim() ?? '';
  const problems: string[] = [];

  if (!appEnv) {
    problems.push(`EXPO_PUBLIC_APP_ENV es obligatoria (valores: ${APP_ENVIRONMENTS.join(', ')}).`);
  } else if (!isAppEnvironment(appEnv)) {
    problems.push(
      `EXPO_PUBLIC_APP_ENV tiene el valor "${appEnv}"; los valores válidos son ${APP_ENVIRONMENTS.join(', ')}.`,
    );
  }

  if (!apiUrl) {
    problems.push('EXPO_PUBLIC_API_URL es obligatoria (URL http o https de la API).');
  } else if (!HTTP_URL.test(apiUrl)) {
    problems.push(`EXPO_PUBLIC_API_URL tiene el valor "${apiUrl}"; debe ser una URL http o https.`);
  }

  const translationUrl = source.EXPO_PUBLIC_TRANSLATION_URL?.trim() ?? '';
  const applicationId = source.EXPO_PUBLIC_TRANSLATION_APPLICATION_ID?.trim() ?? '';
  const apiKey = source.EXPO_PUBLIC_TRANSLATION_API_KEY?.trim() ?? '';
  const translationConfigured = [translationUrl, applicationId, apiKey].some(Boolean);

  if (translationConfigured) {
    if (!HTTP_URL.test(translationUrl)) {
      problems.push(
        'EXPO_PUBLIC_TRANSLATION_URL es obligatoria con ModulApp Translation (URL http o https).',
      );
    }
    if (!GUID.test(applicationId)) {
      problems.push(
        'EXPO_PUBLIC_TRANSLATION_APPLICATION_ID es obligatoria con ModulApp Translation (GUID).',
      );
    }
    if (!apiKey) {
      problems.push('EXPO_PUBLIC_TRANSLATION_API_KEY es obligatoria con ModulApp Translation.');
    }
  }

  if (problems.length > 0 || !isAppEnvironment(appEnv)) {
    throw new Error(
      `Configuración de entorno inválida:\n- ${problems.join('\n- ')}\n` +
        'Copia .env.example a .env.local o usa el archivo .env del ambiente (ver README de life-frontend).',
    );
  }

  return {
    appEnv,
    apiUrl,
    translation: translationConfigured ? { baseUrl: translationUrl, applicationId, apiKey } : null,
  };
}
