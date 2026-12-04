import { Platform } from 'react-native';
import { fireEvent, screen } from '@testing-library/react-native';
import { ModulText } from '../../atoms/ModulText/ModulText';
import { renderWithTheme } from '../../../testing/renderWithTheme/renderWithTheme';
import { ModulHomeView } from './ModulHomeView';

const textos = {
  greeting: 'Hola, Ana',
  workspaceLabel: 'Espacio de trabajo: Personal',
  refreshLabel: 'Actualizar',
  refreshing: false,
};

describe('ModulHomeView', () => {
  it('muestra el saludo, el espacio activo y las secciones', async () => {
    const onRefresh = jest.fn();

    await renderWithTheme(
      <ModulHomeView {...textos} onRefresh={onRefresh}>
        <ModulText>Sección</ModulText>
      </ModulHomeView>,
    );

    expect(screen.getByText('Hola, Ana')).toBeOnTheScreen();
    expect(screen.getByText('Espacio de trabajo: Personal')).toBeOnTheScreen();
    expect(screen.getByText('Sección')).toBeOnTheScreen();
  });

  it('no muestra el botón de actualizar fuera de la web, donde se usa el gesto', async () => {
    const onRefresh = jest.fn();

    await renderWithTheme(
      <ModulHomeView {...textos} onRefresh={onRefresh}>
        <ModulText>Sección</ModulText>
      </ModulHomeView>,
    );

    expect(screen.queryByRole('button', { name: 'Actualizar' })).toBeNull();
  });

  it('en web muestra el botón de actualizar y llama a onRefresh al presionarlo', async () => {
    const original = Platform.OS;
    Platform.OS = 'web';
    const onRefresh = jest.fn();
    await renderWithTheme(
      <ModulHomeView {...textos} onRefresh={onRefresh}>
        <ModulText>Sección</ModulText>
      </ModulHomeView>,
    );

    await fireEvent.press(screen.getByRole('button', { name: 'Actualizar' }));
    Platform.OS = original;

    expect(onRefresh).toHaveBeenCalledTimes(1);
  });
});
