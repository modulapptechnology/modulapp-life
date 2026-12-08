import { pendingMigrations } from './pendingMigrations';

const migrations = ['v1', 'v2'];

describe('pendingMigrations', () => {
  it('devuelve solo las migraciones posteriores a la versión actual', () => {
    const currentVersion = 1;

    const pending = pendingMigrations(migrations, currentVersion);

    expect(pending).toEqual(['v2']);
  });

  it('no devuelve nada cuando el esquema ya está al día', () => {
    const currentVersion = migrations.length;

    const pending = pendingMigrations(migrations, currentVersion);

    expect(pending).toEqual([]);
  });
});
