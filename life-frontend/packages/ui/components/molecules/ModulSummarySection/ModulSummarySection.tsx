import type { ReactNode } from 'react';
import { ModulSkeleton } from '../../atoms/ModulSkeleton/ModulSkeleton';
import { ModulText } from '../../atoms/ModulText/ModulText';
import { ModulView } from '../../atoms/ModulView/ModulView';
import { ModulErrorState } from '../ModulErrorState/ModulErrorState';
import { ModulLoadingState } from '../ModulLoadingState/ModulLoadingState';

export type ModulSummarySectionProps = {
  title: string;
  status: 'loading' | 'ready' | 'error';
  // Textos ya traducidos.
  loadingLabel: string;
  errorTitle: string;
  retryLabel: string;
  onRetry: () => void;
  children?: ReactNode;
};

// Bloque de la pantalla de inicio: cada resumen carga y falla por su cuenta, sin afectar a los demás.
export function ModulSummarySection({
  title,
  status,
  loadingLabel,
  errorTitle,
  retryLabel,
  onRetry,
  children,
}: ModulSummarySectionProps) {
  return (
    <ModulView bgSurface roundedLg borderSubtle p16 gap8>
      <ModulText variant="sectionTitle">{title}</ModulText>
      {status === 'loading' ? (
        <ModulLoadingState
          message={loadingLabel}
          skeleton={
            <ModulView gap8 w100>
              <ModulSkeleton height={16} />
              <ModulSkeleton height={16} width="60%" />
            </ModulView>
          }
        />
      ) : null}
      {status === 'error' ? (
        <ModulErrorState title={errorTitle} retryLabel={retryLabel} onRetry={onRetry} />
      ) : null}
      {status === 'ready' ? children : null}
    </ModulView>
  );
}
