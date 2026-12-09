import { useEffect, useRef } from 'react';
import { Audiowide_400Regular } from '@expo-google-fonts/audiowide';
import { Comfortaa_400Regular, Comfortaa_700Bold, useFonts } from '@expo-google-fonts/comfortaa';
import { TRANSLATION_REFRESH_INTERVAL_MS } from '@life/constants';
import {
  appearanceStore,
  detectLanguage,
  resolveReturnPath,
  session,
  translate,
  useAppearance,
  useSession,
  useTranslations,
} from '@life/core';
import { ModulMessagesProvider, ModulView, ModulSplash, ThemeProvider } from '@life/ui';
import { router, Stack, usePathname } from 'expo-router';
import { SafeAreaView } from 'react-native-safe-area-context';
import { connectivityMonitor } from '../services/connectivity/connectivity';
import { sessionManager } from '../services/session/session';
import { syncQueue } from '../services/syncQueue/syncQueue';
import { translationStore } from '../services/translation/translationStore';
import { workspaceStore } from '../services/workspace/workspaceStore';
export const unstable_settings = {
  anchor: 'welcome',
};

const PUBLIC_PATHS = [
  '/welcome',
  '/login',
  '/register',
  '/forgot-password',
  '/reset-password',
  '/verify-email',
];

export default function RootLayout() {
  const [fontsLoaded] = useFonts({ Audiowide_400Regular, Comfortaa_400Regular, Comfortaa_700Bold });
  const appearance = useAppearance(appearanceStore);
  const { ready: translationsReady } = useTranslations(translationStore);
  const { user, restoring, entering } = useSession(session);
  const pathname = usePathname();
  const returnTo = useRef<string | null>(null);

  useEffect(() => {
    const language = detectLanguage();
    void translationStore.start(language);
    return translationStore.startAutoRefresh(language, TRANSLATION_REFRESH_INTERVAL_MS);
  }, []);

  useEffect(() => {
    void sessionManager.restore();
  }, []);

  useEffect(() => {
    if (!user) workspaceStore.reset();
  }, [user]);

  useEffect(() => {
    if (restoring || entering) return;
    if (!user) {
      if (pathname !== '/' && !PUBLIC_PATHS.includes(pathname)) returnTo.current = pathname;
      return;
    }
    if (returnTo.current) {
      router.replace(resolveReturnPath(returnTo.current) as never);
      returnTo.current = null;
    }
  }, [user, restoring, entering, pathname]);

  useEffect(() => connectivityMonitor.start(), []);

  useEffect(() => syncQueue.start(), []);

  if (!fontsLoaded || restoring || !translationsReady) return null;

  if (entering) {
    return (
      <ThemeProvider preference={appearance.preference} accent={appearance.accent}>
        <ModulSplash
          brandName={translate('auth.brandName')}
          message={translate('common.loading')}
        />
      </ThemeProvider>
    );
  }

  return (
    <ThemeProvider preference={appearance.preference} accent={appearance.accent}>
      <ModulMessagesProvider confirmLabel="Confirmar" cancelLabel="Cancelar" closeLabel="Cerrar">
        <ModulView flex1 bgSurface>
          <SafeAreaView style={{ flex: 1 }} edges={['top', 'left', 'right']}>
            <ModulView flex1>
              <Stack screenOptions={{ headerShown: false }}>
                <Stack.Protected guard={!user}>
                  <Stack.Screen name="welcome" />
                  <Stack.Screen name="login" />
                  <Stack.Screen name="register" />
                  <Stack.Screen name="forgot-password" />
                </Stack.Protected>
                <Stack.Protected guard={!!user}>
                  <Stack.Screen name="(tabs)" />
                  <Stack.Screen name="profile" />
                  <Stack.Screen name="settings" />
                </Stack.Protected>
                {/* Se abren desde el enlace del correo, con o sin sesión iniciada. */}
                <Stack.Screen name="reset-password" />
                <Stack.Screen name="verify-email" />
              </Stack>
            </ModulView>
          </SafeAreaView>
        </ModulView>
      </ModulMessagesProvider>
    </ThemeProvider>
  );
}
