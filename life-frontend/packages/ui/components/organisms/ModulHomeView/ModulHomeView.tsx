import type { ReactNode } from 'react';
import { Platform, RefreshControl, ScrollView } from 'react-native';
import { ModulButton } from '../../atoms/ModulButton/ModulButton';
import { ModulText } from '../../atoms/ModulText/ModulText';
import { ModulView } from '../../atoms/ModulView/ModulView';
import { useStyles } from '../../../utils/useStyles/useStyles';

export type ModulHomeViewProps = {
  // Textos ya traducidos.
  greeting: string;
  workspaceLabel?: string;
  refreshLabel: string;
  refreshing: boolean;
  onRefresh: () => void;
  children: ReactNode;
};

// Estructura de la pantalla de inicio: saludo, espacio activo y las secciones de resumen.
// En móvil se actualiza con el gesto de arrastrar hacia abajo; en web, con un botón.
export function ModulHomeView({
  greeting,
  workspaceLabel,
  refreshLabel,
  refreshing,
  onRefresh,
  children,
}: ModulHomeViewProps) {
  const { view } = useStyles();

  return (
    <ScrollView
      style={view.flex1}
      contentContainerStyle={[view.p16, view.gap16]}
      refreshControl={<RefreshControl refreshing={refreshing} onRefresh={onRefresh} />}
    >
      <ModulView row alignCenter justifyBetween gap16>
        <ModulView gap4>
          <ModulText variant="sectionTitle">{greeting}</ModulText>
          {workspaceLabel ? (
            <ModulText variant="bodySecondary" textSecondary>
              {workspaceLabel}
            </ModulText>
          ) : null}
        </ModulView>
        {Platform.OS === 'web' ? (
          <ModulButton
            compact
            variant="outline"
            label={refreshLabel}
            loading={refreshing}
            onPress={onRefresh}
          />
        ) : null}
      </ModulView>
      {children}
    </ScrollView>
  );
}
