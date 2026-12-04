import type { ApiClient } from '@life/api-client';
import { HOME_SUMMARY_PAGE_SIZE } from '@life/constants';
import type { HomeEvent, HomeProject, HomeTask, Workspace } from '@life/types';
import type { TtlCache } from '../ttlCache/ttlCache';

export type HomeLoadOptions = { force?: boolean };

export type HomeService = {
  workspace: (workspaceId: string, options?: HomeLoadOptions) => Promise<Workspace>;
  tasks: (workspaceId: string, options?: HomeLoadOptions) => Promise<HomeTask[]>;
  events: (workspaceId: string, options?: HomeLoadOptions) => Promise<HomeEvent[]>;
  projects: (workspaceId: string, options?: HomeLoadOptions) => Promise<HomeProject[]>;
};

type Page<T> = { items: T[] };

type TaskResponse = HomeTask & { plannedAt: string | null };

export function toHomeTask(task: TaskResponse): HomeTask {
  return {
    id: task.id,
    title: task.title,
    status: task.status,
    priority: task.priority,
    dueAt: task.dueAt ?? task.plannedAt ?? null,
  };
}

export function toHomeEvent(event: HomeEvent): HomeEvent {
  return {
    id: event.id,
    title: event.title,
    startsAt: event.startsAt,
    endsAt: event.endsAt ?? null,
  };
}

export function toHomeProject(project: HomeProject): HomeProject {
  return { id: project.id, name: project.name, status: project.status };
}

export function createHomeService(client: ApiClient, cache: TtlCache): HomeService {
  async function read<T>(path: string): Promise<T> {
    const result = await client.get<T>(path);
    if (result.kind !== 'success') {
      throw new Error(`No se pudo consultar ${path}.`);
    }
    return result.data;
  }

  function cached<TRaw, TModel>(
    workspaceId: string,
    name: string,
    path: string,
    adapt: (data: TRaw) => TModel,
    options?: HomeLoadOptions,
  ): Promise<TModel> {
    return cache.getOrLoad(
      `${workspaceId}:${name}`,
      async () => adapt(await read<TRaw>(path)),
      options?.force,
    );
  }

  function listPath(workspaceId: string, resource: string) {
    return `/api/v1/workspaces/${workspaceId}/${resource}?pageSize=${HOME_SUMMARY_PAGE_SIZE}`;
  }

  return {
    workspace: (workspaceId, options) =>
      cached<Workspace, Workspace>(
        workspaceId,
        'workspace',
        `/api/v1/workspaces/${workspaceId}`,
        (workspace) => workspace,
        options,
      ),
    tasks: (workspaceId, options) =>
      cached<Page<TaskResponse>, HomeTask[]>(
        workspaceId,
        'tasks',
        listPath(workspaceId, 'tasks'),
        (page) => page.items.map(toHomeTask),
        options,
      ),
    events: (workspaceId, options) =>
      cached<Page<HomeEvent>, HomeEvent[]>(
        workspaceId,
        'events',
        listPath(workspaceId, 'events'),
        (page) => page.items.map(toHomeEvent),
        options,
      ),
    projects: (workspaceId, options) =>
      cached<Page<HomeProject>, HomeProject[]>(
        workspaceId,
        'projects',
        listPath(workspaceId, 'projects'),
        (page) => page.items.map(toHomeProject),
        options,
      ),
  };
}
