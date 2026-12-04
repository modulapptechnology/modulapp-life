import { createApiClient, type ApiClient } from '@life/api-client';

export const TRANSLATION_API_KEY_HEADER = 'X-Api-Key';
export const TRANSLATION_TIMEOUT_MS = 5000;

export type TranslationConfig = {
  baseUrl: string;
  applicationId: string;
  apiKey: string;
};

// Textos de un idioma y la versión publicada de cada catálogo de la que salen.
export type TranslationBundle = {
  language: string;
  versions: Record<string, string>;
  texts: Record<string, string>;
};

export type TranslationClient = {
  fetchBundle: (language: string) => Promise<TranslationBundle>;
};

type ApiResponse<T> = { data: T };

type ApplicationTranslations = {
  catalogs: {
    catalogId: string;
    versionId: string;
    translations: { key: string; text: string }[];
  }[];
};

export function createTranslationClient(
  client: ApiClient,
  config: Pick<TranslationConfig, 'applicationId' | 'apiKey'>,
): TranslationClient {
  return {
    async fetchBundle(language) {
      const path = `/api/v1/applications/${encodeURIComponent(config.applicationId)}/translations/${encodeURIComponent(language)}`;
      const result = await client.get<ApiResponse<ApplicationTranslations>>(path, {
        headers: { [TRANSLATION_API_KEY_HEADER]: config.apiKey },
        timeoutMs: TRANSLATION_TIMEOUT_MS,
      });
      if (result.kind !== 'success') {
        throw new Error('No se pudieron obtener las traducciones.');
      }

      const bundle: TranslationBundle = { language, versions: {}, texts: {} };
      for (const catalog of result.data.data.catalogs) {
        bundle.versions[catalog.catalogId] = catalog.versionId;
        for (const translation of catalog.translations) {
          // Una clave repetida en varios catálogos conserva la del primero (orden por nombre).
          bundle.texts[translation.key] ??= translation.text;
        }
      }
      return bundle;
    },
  };
}

export function createRemoteTranslationClient(config: TranslationConfig): TranslationClient {
  return createTranslationClient(createApiClient({ baseUrl: config.baseUrl }), config);
}
