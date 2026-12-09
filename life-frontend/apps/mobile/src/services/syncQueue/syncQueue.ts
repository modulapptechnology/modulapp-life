import { createSyncQueue, session } from '@life/core';
import { localDatabase } from '../localDatabase/localDatabase';

export const syncQueue = createSyncQueue({ database: localDatabase, store: session });
