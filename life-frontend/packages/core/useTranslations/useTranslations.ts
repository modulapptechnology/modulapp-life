import { useSyncExternalStore } from 'react';
import type { TranslationStore } from '../translationStore/translationStore';

export function useTranslations(store: TranslationStore) {
  return useSyncExternalStore(store.subscribe, store.getState, store.getState);
}
