import { setTranslationSource, translate } from './translate';

describe('translate', () => {
  it('devuelve el texto en el idioma pedido', () => {
    const clave = 'module.tasks';

    const textos = [translate(clave, 'es'), translate(clave, 'en')];

    expect(textos).toEqual(['Tareas', 'Tasks']);
  });

  it('devuelve la clave cuando no hay traducción', () => {
    const clave = 'module.inexistente';

    const texto = translate(clave, 'es');

    expect(texto).toBe(clave);
  });
});

describe('translate con ModulApp Translation', () => {
  afterEach(() => setTranslationSource(undefined));

  it('prefiere el texto remoto sobre el diccionario local', () => {
    setTranslationSource((key) => (key === 'module.tasks' ? 'Quehaceres' : undefined));

    const texto = translate('module.tasks', 'es');

    expect(texto).toBe('Quehaceres');
  });

  it('reemplaza los parámetros en el texto', () => {
    const parametros = { module: 'Agenda' };

    const texto = translate('settings.modules.disableTitle', 'es', parametros);

    expect(texto).toBe('¿Deshabilitar Agenda?');
  });

  it('deja el marcador cuando el parámetro no se entrega', () => {
    const parametros = { otro: 'x' };

    const texto = translate('settings.modules.disableTitle', 'es', parametros);

    expect(texto).toBe('¿Deshabilitar {module}?');
  });
});
