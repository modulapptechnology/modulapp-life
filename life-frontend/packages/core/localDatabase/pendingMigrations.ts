export function pendingMigrations<T>(migrations: readonly T[], currentVersion: number): T[] {
  return migrations.slice(Math.max(0, currentVersion));
}
