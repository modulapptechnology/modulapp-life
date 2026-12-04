import { useCallback, useEffect, useRef, useState } from 'react';

export type HomeSectionState<T> = {
  status: 'loading' | 'ready' | 'error';
  data: T | null;
};

type Entry<T> = HomeSectionState<T> & { workspaceId: string };

const LOADING: HomeSectionState<never> = { status: 'loading', data: null };

// Carga una sección de forma independiente: su error o su demora no afectan a las demás.
// Devuelve `state` null cuando la sección está deshabilitada y no se consulta nada.
export function useHomeSection<T>(
  workspaceId: string | null,
  enabled: boolean,
  load: (workspaceId: string, force: boolean) => Promise<T>,
) {
  const [entry, setEntry] = useState<Entry<T> | null>(null);
  const latest = useRef(0);

  const run = useCallback(
    async (force: boolean) => {
      if (!workspaceId || !enabled) return;
      const ticket = ++latest.current;
      try {
        const data = await load(workspaceId, force);
        if (latest.current === ticket) setEntry({ workspaceId, status: 'ready', data });
      } catch {
        if (latest.current === ticket) setEntry({ workspaceId, status: 'error', data: null });
      }
    },
    [workspaceId, enabled, load],
  );

  useEffect(() => {
    void run(false);
    return () => {
      latest.current += 1;
    };
  }, [run]);

  const retry = useCallback(() => {
    if (workspaceId) setEntry({ workspaceId, status: 'loading', data: null });
    return run(true);
  }, [workspaceId, run]);

  const refresh = useCallback(() => run(true), [run]);

  const current = entry && entry.workspaceId === workspaceId ? entry : null;
  const state: HomeSectionState<T> | null = enabled ? (current ?? LOADING) : null;

  return { state, retry, refresh };
}
