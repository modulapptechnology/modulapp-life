import {
  moduleRegistry,
  session,
  translate,
  useEnabledModules,
  useHomeSummary,
  useSession,
  useWorkspaces,
} from '@life/core';
import { ModulEmptyState, ModulErrorState, ModulHomeView, ModulSummarySection } from '@life/ui';
import { homeService } from '../services/home/homeService';
import { workspaceService } from '../services/workspace/workspaceService';
import { workspaceStore } from '../services/workspace/workspaceStore';

// El encabezado y la barra lateral los pone ModulLayoutWeb.
export default function HomePage() {
  const { user } = useSession(session);
  const { workspaces, activeId, status } = useWorkspaces(workspaceStore, workspaceService);
  const modules = useEnabledModules(moduleRegistry);
  const { sections, refreshing, refresh } = useHomeSummary(
    homeService,
    activeId,
    modules.map((module) => module.id),
  );
  const workspace = workspaces.find((item) => item.id === activeId);

  return (
    <main className="home-page">
      <ModulHomeView
        greeting={
          user
            ? translate('home.greeting', undefined, { name: user.name })
            : translate('home.greetingAnonymous')
        }
        workspaceLabel={
          workspace ? translate('home.workspace', undefined, { name: workspace.name }) : undefined
        }
        refreshLabel={translate('home.refresh')}
        refreshing={refreshing}
        onRefresh={() => void refresh()}
      >
        {status === 'error' ? (
          <ModulErrorState
            title={translate('home.workspaces.error')}
            retryLabel={translate('home.retry')}
            onRetry={() => void workspaceStore.load(workspaceService)}
          />
        ) : null}
        {status === 'ready' && !activeId ? (
          <ModulEmptyState
            title={translate('home.workspaces.emptyTitle')}
            description={translate('home.workspaces.emptyDescription')}
          />
        ) : null}
        {(activeId ? sections : []).map((section) => (
          <ModulSummarySection
            key={section.id}
            title={translate(section.titleKey)}
            status={section.status}
            loadingLabel={translate('home.section.loading', undefined, {
              section: translate(section.titleKey),
            })}
            errorTitle={translate('home.section.error')}
            retryLabel={translate('home.retry')}
            onRetry={() => void section.retry()}
          />
        ))}
      </ModulHomeView>
    </main>
  );
}
