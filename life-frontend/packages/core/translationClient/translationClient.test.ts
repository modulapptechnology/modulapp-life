import type { ApiClient } from '@life/api-client';
import { createTranslationClient } from './translationClient';

const respuesta = {
  kind: 'success',
  status: 200,
  data: {
    data: {
      catalogs: [
        {
          catalogId: 'c1',
          versionId: 'v1',
          translations: [
            { key: 'nav.home', text: 'Inicio' },
            { key: 'common.cancel', text: 'Cancelar' },
          ],
        },
        {
          catalogId: 'c2',
          versionId: 'v7',
          translations: [
            { key: 'nav.home', text: 'Casa' },
            { key: 'nav.more', text: 'Ver más' },
          ],
        },
      ],
    },
  },
};

function createClient(result: unknown) {
  return { get: jest.fn().mockResolvedValue(result) } as unknown as jest.Mocked<ApiClient>;
}

const config = { applicationId: '0f8fad5b-d9cb-469f-a165-70867728950e', apiKey: 'mta_prueba' };

describe('translationClient', () => {
  it('pide el idioma a la ruta de la aplicación con la clave de API en la cabecera', async () => {
    const client = createClient(respuesta);
    const translations = createTranslationClient(client, config);

    await translations.fetchBundle('es');

    expect(client.get).toHaveBeenCalledWith(
      '/api/v1/applications/0f8fad5b-d9cb-469f-a165-70867728950e/translations/es',
      expect.objectContaining({ headers: { 'X-Api-Key': 'mta_prueba' } }),
    );
  });

  it('une los catálogos y conserva la versión de cada uno', async () => {
    const client = createClient(respuesta);
    const translations = createTranslationClient(client, config);

    const bundle = await translations.fetchBundle('es');

    expect(bundle).toEqual({
      language: 'es',
      versions: { c1: 'v1', c2: 'v7' },
      texts: {
        'nav.home': 'Inicio',
        'common.cancel': 'Cancelar',
        'nav.more': 'Ver más',
      },
    });
  });

  it('falla cuando la API no responde con éxito', async () => {
    const client = createClient({ kind: 'unauthorized', status: 401 });
    const translations = createTranslationClient(client, config);

    const lectura = translations.fetchBundle('es');

    await expect(lectura).rejects.toThrow('No se pudieron obtener las traducciones.');
  });
});
