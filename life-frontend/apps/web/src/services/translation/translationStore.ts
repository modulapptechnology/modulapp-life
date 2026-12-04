import { createRemoteTranslationClient, createTranslationStore } from '@life/core';
import { env } from '../../config/env';

// La caché usa localStorage, tanto en el navegador como en el WebView de escritorio (Tauri).
const storage = {
  get: (key: string) => Promise.resolve(localStorage.getItem(key)),
  set: (key: string, value: string) => Promise.resolve(localStorage.setItem(key, value)),
  remove: (key: string) => Promise.resolve(localStorage.removeItem(key)),
};

const { translation } = env;

export const translationStore = createTranslationStore(
  storage,
  translation ? createRemoteTranslationClient(translation) : undefined,
);
