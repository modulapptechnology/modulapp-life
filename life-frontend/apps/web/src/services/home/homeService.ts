import { HOME_CACHE_TTL_MS } from '@life/constants';
import { createHomeService, createTtlCache } from '@life/core';
import { apiClient } from '../session/session';

export const homeService = createHomeService(apiClient, createTtlCache(HOME_CACHE_TTL_MS));
