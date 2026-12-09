import type { PendingOperation, SyncChange, SyncOperationStatus } from '@life/types';
import type { LocalDatabase, LocalRepository, LocalScope } from '../localDatabase/localDatabase';
import type { SessionStore } from '../sessionStore/sessionStore';

export type SyncQueue = {
  enqueue: (scope: LocalScope, change: SyncChange) => Promise<void>;
  list: (userId: string) => Promise<PendingOperation[]>;
  setStatus: (
    userId: string,
    operationId: string,
    status: Exclude<SyncOperationStatus, 'pending'>,
  ) => Promise<void>;
  remove: (userId: string, operationId: string) => Promise<void>;
  start: () => () => void;
};

export type SyncQueueConfig = {
  database: LocalDatabase;
  store: SessionStore;
};

const QUEUE_PARTITION = 'sync-queue';

function canCompact(
  previous: PendingOperation,
  change: SyncChange,
  operations: PendingOperation[],
): boolean {
  if (previous.status !== 'pending' || previous.kind === 'Delete') return false;
  if (change.kind === 'Create') return false;
  if (change.kind === 'Delete') return true;
  const values = Object.values(change.payload);
  return !operations.some(
    (operation) =>
      operation.sequence > previous.sequence &&
      operation.kind === 'Create' &&
      values.includes(operation.entityId),
  );
}

export function createSyncQueue({ database, store }: SyncQueueConfig): SyncQueue {
  let tail: Promise<unknown> = Promise.resolve();

  function exclusive<T>(task: () => Promise<T>): Promise<T> {
    const result = tail.then(task);
    tail = result.catch(() => undefined);
    return result;
  }

  function repositoryOf(userId: string): LocalRepository<PendingOperation> {
    return database.repository('syncOperations', { userId, workspaceId: QUEUE_PARTITION });
  }

  async function list(userId: string): Promise<PendingOperation[]> {
    const operations = await repositoryOf(userId).list();
    return operations.sort((first, second) => first.sequence - second.sequence);
  }

  async function publishCount(userId: string): Promise<void> {
    const operations = await repositoryOf(userId).list();
    if (store.getState().user?.id === userId) {
      store.setPendingOperations(operations.length);
    }
  }

  async function apply({ userId, workspaceId }: LocalScope, change: SyncChange): Promise<void> {
    const repository = repositoryOf(userId);
    const operations = await list(userId);
    const nextSequence = (operations.at(-1)?.sequence ?? 0) + 1;
    const updatedAt = new Date().toISOString();
    const previous = operations
      .filter(
        (operation) =>
          operation.workspaceId === workspaceId &&
          operation.entityType === change.entityType &&
          operation.entityId === change.entityId,
      )
      .at(-1);

    if (!previous || !canCompact(previous, change, operations)) {
      await repository.save({
        id: database.createId(),
        updatedAt,
        workspaceId,
        sequence: nextSequence,
        status: 'pending',
        entityType: change.entityType,
        entityId: change.entityId,
        kind: change.kind,
        payload: change.kind === 'Delete' ? null : change.payload,
        baseVersion: change.baseVersion,
      });
    } else if (change.kind === 'Update') {
      await repository.save({
        ...previous,
        updatedAt,
        payload: { ...previous.payload, ...change.payload },
      });
    } else if (previous.kind === 'Create') {
      await repository.remove(previous.id);
    } else {
      await repository.save({
        ...previous,
        updatedAt,
        sequence: nextSequence,
        kind: 'Delete',
        payload: null,
      });
    }
  }

  return {
    enqueue: (scope, change) =>
      exclusive(async () => {
        await apply(scope, change);
        await publishCount(scope.userId);
      }),
    list,
    setStatus: (userId, operationId, status) =>
      exclusive(async () => {
        const repository = repositoryOf(userId);
        const operation = await repository.get(operationId);
        if (operation) {
          await repository.save({ ...operation, status, updatedAt: new Date().toISOString() });
        }
      }),
    remove: (userId, operationId) =>
      exclusive(async () => {
        await repositoryOf(userId).remove(operationId);
        await publishCount(userId);
      }),
    start() {
      let currentUserId: string | undefined;

      function restoreCount() {
        const userId = store.getState().user?.id;
        if (userId === currentUserId) return;
        currentUserId = userId;
        if (!userId) return;
        exclusive(() => publishCount(userId)).catch(() => {
          console.warn('Pending operations could not be read.');
        });
      }

      const unsubscribe = store.subscribe(restoreCount);
      restoreCount();
      return unsubscribe;
    },
  };
}
