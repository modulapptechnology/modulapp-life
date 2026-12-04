import { createRemoteTranslationClient, createTranslationStore } from '@life/core';
import { Directory, File, Paths } from 'expo-file-system';
import { env } from '../../config/env';

// SecureStore limita el tamaño de cada valor: los catálogos se guardan como archivos propios.
const directory = new Directory(Paths.document, 'translations');

function fileFor(key: string) {
  return new File(directory, `${key}.json`);
}

const storage = {
  async get(key: string) {
    const file = fileFor(key);
    return file.exists ? file.text() : null;
  },
  async set(key: string, value: string) {
    if (!directory.exists) directory.create({ intermediates: true });
    const file = fileFor(key);
    if (!file.exists) file.create();
    await file.write(value);
  },
  async remove(key: string) {
    const file = fileFor(key);
    if (file.exists) file.delete();
  },
};

const { translation } = env;

export const translationStore = createTranslationStore(
  storage,
  translation ? createRemoteTranslationClient(translation) : undefined,
);
