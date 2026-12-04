import { useEffect } from 'react';
import { TRANSLATION_REFRESH_INTERVAL_MS } from '@life/constants';
import { appearanceStore, detectLanguage, useAppearance, useTranslations } from '@life/core';
import { createScrollbarCss } from '@life/theme';
import { ModulMessagesProvider, ThemeProvider, useTheme } from '@life/ui';
import App from './App';
import { translationStore } from './services/translation/translationStore';

function ScrollbarStyles() {
  const { colors } = useTheme();

  return <style>{createScrollbarCss(colors)}</style>;
}

export default function AppRoot() {
  const appearance = useAppearance(appearanceStore);
  const { ready } = useTranslations(translationStore);

  useEffect(() => {
    const language = detectLanguage();
    void translationStore.start(language);
    return translationStore.startAutoRefresh(language, TRANSLATION_REFRESH_INTERVAL_MS);
  }, []);

  if (!ready) return null;

  return (
    <ThemeProvider preference={appearance.preference} accent={appearance.accent}>
      <ScrollbarStyles />
      <ModulMessagesProvider confirmLabel="Confirmar" cancelLabel="Cancelar" closeLabel="Cerrar">
        <App />
      </ModulMessagesProvider>
    </ThemeProvider>
  );
}
