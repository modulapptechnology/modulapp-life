import { act, renderHook, waitFor } from '@testing-library/react-native';
import type { HomeService } from '../homeService/homeService';
import { useHomeSummary } from './useHomeSummary';

function serviceWith(overrides: Partial<HomeService> = {}): jest.Mocked<HomeService> {
  return {
    workspace: jest.fn().mockResolvedValue({ id: 'w1', name: 'Personal' }),
    tasks: jest.fn().mockResolvedValue([]),
    events: jest.fn().mockResolvedValue([]),
    projects: jest.fn().mockResolvedValue([]),
    ...overrides,
  } as jest.Mocked<HomeService>;
}

const idsDe = (resultado: { sections: { id: string }[] }) =>
  resultado.sections.map((section) => section.id);

describe('useHomeSummary', () => {
  it('consulta en paralelo solo los servicios de los módulos habilitados', async () => {
    const service = serviceWith();

    const { result } = await renderHook(() => useHomeSummary(service, 'w1', ['tareas']));

    await waitFor(() =>
      expect(result.current.sections.every((section) => section.status === 'ready')).toBe(true),
    );
    expect(idsDe(result.current)).toEqual(['workspace', 'tasks']);
    expect(service.events).not.toHaveBeenCalled();
    expect(service.projects).not.toHaveBeenCalled();
  });

  it('una sección con error no impide mostrar las demás', async () => {
    const service = serviceWith({ events: jest.fn().mockRejectedValue(new Error('falla')) });

    const { result } = await renderHook(() => useHomeSummary(service, 'w1', ['tareas', 'agenda']));

    await waitFor(() => expect(result.current.events.state?.status).toBe('error'));
    expect(result.current.tasks.state?.status).toBe('ready');
    expect(result.current.workspace.state?.status).toBe('ready');
  });

  it('no consulta nada mientras no hay espacio activo y deja las secciones cargando', async () => {
    const service = serviceWith();

    const { result } = await renderHook(() => useHomeSummary(service, null, ['tareas']));

    expect(service.workspace).not.toHaveBeenCalled();
    expect(result.current.sections.map((section) => section.status)).toEqual([
      'loading',
      'loading',
    ]);
  });

  it('al cambiar de espacio no muestra los datos del anterior y vuelve a consultar', async () => {
    const tasks = jest
      .fn()
      .mockResolvedValueOnce([])
      .mockReturnValue(new Promise(() => undefined));
    const service = serviceWith({ tasks });
    const { result, rerender } = await renderHook(
      ({ id }: { id: string }) => useHomeSummary(service, id, ['tareas']),
      { initialProps: { id: 'w1' } },
    );
    await waitFor(() => expect(result.current.tasks.state?.status).toBe('ready'));

    await rerender({ id: 'w2' });

    expect(result.current.tasks.state?.status).toBe('loading');
    await waitFor(() => expect(service.tasks).toHaveBeenCalledWith('w2', { force: false }));
  });

  it('refresh recarga todas las secciones habilitadas saltándose la caché', async () => {
    const service = serviceWith();
    const { result } = await renderHook(() => useHomeSummary(service, 'w1', ['tareas']));
    await waitFor(() => expect(result.current.tasks.state?.status).toBe('ready'));

    await act(() => result.current.refresh());

    expect(service.tasks).toHaveBeenLastCalledWith('w1', { force: true });
    expect(service.workspace).toHaveBeenLastCalledWith('w1', { force: true });
    expect(result.current.refreshing).toBe(false);
  });

  it('retry recarga solo la sección que falló y la deja lista', async () => {
    const events = jest.fn().mockRejectedValueOnce(new Error('falla')).mockResolvedValue([]);
    const service = serviceWith({ events });
    const { result } = await renderHook(() => useHomeSummary(service, 'w1', ['agenda']));
    await waitFor(() => expect(result.current.events.state?.status).toBe('error'));

    await act(() => result.current.events.retry());

    expect(result.current.events.state?.status).toBe('ready');
    expect(service.workspace).toHaveBeenCalledTimes(1);
  });
});
