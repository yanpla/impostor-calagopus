/**
 * Query keys for this extension. Deliberately namespaced under `extensions` + the package name so
 * TanStack Query's prefix-based invalidation can never reach into the panel's own caches.
 */
export const impostorKeys = {
  state: (serverUuid: string) => ['extensions', 'dev.yanpla.impostor', 'state', serverUuid],
};
