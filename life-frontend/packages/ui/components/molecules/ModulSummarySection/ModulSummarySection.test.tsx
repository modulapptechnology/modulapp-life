import { fireEvent, screen } from '@testing-library/react-native';
import { ModulText } from '../../atoms/ModulText/ModulText';
import { renderWithTheme } from '../../../testing/renderWithTheme/renderWithTheme';
import { ModulSummarySection } from './ModulSummarySection';

const textos = {
  title: 'Tareas',
  loadingLabel: 'Cargando Tareas…',
  errorTitle: 'No se pudo cargar esta sección',
  retryLabel: 'Reintentar',
};

describe('ModulSummarySection', () => {
  it('muestra el aviso de carga y oculta el contenido mientras carga', async () => {
    const onRetry = jest.fn();

    await renderWithTheme(
      <ModulSummarySection {...textos} status="loading" onRetry={onRetry}>
        <ModulText>Contenido</ModulText>
      </ModulSummarySection>,
    );

    expect(screen.getByLabelText('Cargando Tareas…')).toBeOnTheScreen();
    expect(screen.queryByText('Contenido')).toBeNull();
  });

  it('muestra el contenido cuando la sección está lista', async () => {
    const onRetry = jest.fn();

    await renderWithTheme(
      <ModulSummarySection {...textos} status="ready" onRetry={onRetry}>
        <ModulText>Contenido</ModulText>
      </ModulSummarySection>,
    );

    expect(screen.getByText('Tareas')).toBeOnTheScreen();
    expect(screen.getByText('Contenido')).toBeOnTheScreen();
  });

  it('muestra el error con reintento y llama a onRetry al presionarlo', async () => {
    const onRetry = jest.fn();
    await renderWithTheme(<ModulSummarySection {...textos} status="error" onRetry={onRetry} />);

    await fireEvent.press(screen.getByRole('button', { name: 'Reintentar' }));

    expect(screen.getByText('No se pudo cargar esta sección')).toBeOnTheScreen();
    expect(onRetry).toHaveBeenCalledTimes(1);
  });
});
