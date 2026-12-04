import { readAppEnv } from './appEnv';

describe('readAppEnv', () => {
  it('devuelve el ambiente y la URL de la API cuando ambas variables son válidas', () => {
    const source = { EXPO_PUBLIC_APP_ENV: 'test', EXPO_PUBLIC_API_URL: 'http://localhost:5042' };

    const env = readAppEnv(source);

    expect(env).toEqual({
      appEnv: 'test',
      apiUrl: 'http://localhost:5042',
      translation: null,
    });
  });

  it('falla nombrando cada variable obligatoria que falta', () => {
    const source = {};

    const leer = () => readAppEnv(source);

    expect(leer).toThrow(/EXPO_PUBLIC_APP_ENV es obligatoria/);
    expect(leer).toThrow(/EXPO_PUBLIC_API_URL es obligatoria/);
  });

  it('trata una variable con solo espacios como faltante', () => {
    const source = { EXPO_PUBLIC_APP_ENV: 'development', EXPO_PUBLIC_API_URL: '   ' };

    const leer = () => readAppEnv(source);

    expect(leer).toThrow(/EXPO_PUBLIC_API_URL es obligatoria/);
  });

  it('rechaza un ambiente que no es development, test ni production', () => {
    const source = { EXPO_PUBLIC_APP_ENV: 'staging', EXPO_PUBLIC_API_URL: 'http://localhost:5041' };

    const leer = () => readAppEnv(source);

    expect(leer).toThrow(/EXPO_PUBLIC_APP_ENV tiene el valor "staging"/);
  });

  it('rechaza una URL de API que no es http ni https', () => {
    const source = { EXPO_PUBLIC_APP_ENV: 'production', EXPO_PUBLIC_API_URL: 'api.life.com' };

    const leer = () => readAppEnv(source);

    expect(leer).toThrow(/EXPO_PUBLIC_API_URL tiene el valor "api.life.com"/);
  });

  it('devuelve la configuración de ModulApp Translation cuando están las tres variables', () => {
    const source = {
      EXPO_PUBLIC_APP_ENV: 'development',
      EXPO_PUBLIC_API_URL: 'http://localhost:5187',
      EXPO_PUBLIC_TRANSLATION_URL: 'http://localhost:5244',
      EXPO_PUBLIC_TRANSLATION_APPLICATION_ID: '0f8fad5b-d9cb-469f-a165-70867728950e',
      EXPO_PUBLIC_TRANSLATION_API_KEY: 'mta_clave-de-prueba',
    };

    const env = readAppEnv(source);

    expect(env.translation).toEqual({
      baseUrl: 'http://localhost:5244',
      applicationId: '0f8fad5b-d9cb-469f-a165-70867728950e',
      apiKey: 'mta_clave-de-prueba',
    });
  });

  it('falla nombrando cada variable de ModulApp Translation que falta o es inválida', () => {
    const source = {
      EXPO_PUBLIC_APP_ENV: 'development',
      EXPO_PUBLIC_API_URL: 'http://localhost:5187',
      EXPO_PUBLIC_TRANSLATION_URL: 'translation.local',
      EXPO_PUBLIC_TRANSLATION_APPLICATION_ID: 'no-es-un-guid',
    };

    const leer = () => readAppEnv(source);

    expect(leer).toThrow(/EXPO_PUBLIC_TRANSLATION_URL es obligatoria/);
    expect(leer).toThrow(/EXPO_PUBLIC_TRANSLATION_APPLICATION_ID es obligatoria/);
    expect(leer).toThrow(/EXPO_PUBLIC_TRANSLATION_API_KEY es obligatoria/);
  });
});
