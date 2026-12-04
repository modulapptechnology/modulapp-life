import { useCallback, useState } from 'react';
import type { HomeService } from '../homeService/homeService';
import { useHomeSection } from './useHomeSection';

// Módulo que debe estar habilitado para consultar cada sección; el espacio activo no depende de ninguno.
export const HOME_SECTION_MODULES = {
  tasks: 'tareas',
  events: 'agenda',
  projects: 'proyectos',
} as const;

export function useHomeSummary(
  service: HomeService,
  workspaceId: string | null,
  enabledModuleIds: string[],
) {
  const [refreshing, setRefreshing] = useState(false);

  const loadWorkspace = useCallback(
    (id: string, force: boolean) => service.workspace(id, { force }),
    [service],
  );
  const loadTasks = useCallback(
    (id: string, force: boolean) => service.tasks(id, { force }),
    [service],
  );
  const loadEvents = useCallback(
    (id: string, force: boolean) => service.events(id, { force }),
    [service],
  );
  const loadProjects = useCallback(
    (id: string, force: boolean) => service.projects(id, { force }),
    [service],
  );

  const workspace = useHomeSection(workspaceId, true, loadWorkspace);
  const tasks = useHomeSection(
    workspaceId,
    enabledModuleIds.includes(HOME_SECTION_MODULES.tasks),
    loadTasks,
  );
  const events = useHomeSection(
    workspaceId,
    enabledModuleIds.includes(HOME_SECTION_MODULES.events),
    loadEvents,
  );
  const projects = useHomeSection(
    workspaceId,
    enabledModuleIds.includes(HOME_SECTION_MODULES.projects),
    loadProjects,
  );

  const { refresh: refreshWorkspace } = workspace;
  const { refresh: refreshTasks } = tasks;
  const { refresh: refreshEvents } = events;
  const { refresh: refreshProjects } = projects;

  // Recarga a la vez todas las secciones habilitadas, saltándose la caché.
  const refresh = useCallback(async () => {
    setRefreshing(true);
    await Promise.all([refreshWorkspace(), refreshTasks(), refreshEvents(), refreshProjects()]);
    setRefreshing(false);
  }, [refreshWorkspace, refreshTasks, refreshEvents, refreshProjects]);

  // Secciones habilitadas, en el orden en que se muestran.
  const sections = [
    { id: 'workspace', titleKey: 'home.section.workspace', section: workspace },
    { id: 'tasks', titleKey: 'home.section.tasks', section: tasks },
    { id: 'events', titleKey: 'home.section.events', section: events },
    { id: 'projects', titleKey: 'home.section.projects', section: projects },
  ].flatMap(({ id, titleKey, section }) =>
    section.state ? [{ id, titleKey, status: section.state.status, retry: section.retry }] : [],
  );

  return { workspace, tasks, events, projects, sections, refreshing, refresh };
}
