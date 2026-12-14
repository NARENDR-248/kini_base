import { useEffect, useState } from "react";
import { organizationAccessApi, platformRolesApi } from "@shared/services/accessApi";
import { getStoredAuthToken } from "@shared/services/apiClient";

/**
 * Effective access for the signed-in user, fetched once and shared (no second auth context):
 * - useFeatures(): organization users' enabled features + subscription access.
 * - usePlatformPermissions(): a platform user's permissions.
 * The backend is the real gate; when the call fails the UI stays permissive and the API
 * answers 403 with a clear message. Call refreshAccess() after an authorized change.
 */

const stores = {
  features: { value: null, inflight: null, listeners: new Set(), load: () => organizationAccessApi.features() },
  platform: { value: null, inflight: null, listeners: new Set(), load: () => platformRolesApi.me() },
};

const UNKNOWN = { unknown: true };

const fetchStore = (store) => {
  if (store.inflight) return store.inflight;
  store.token = getStoredAuthToken();
  store.inflight = store.load()
    .then((data) => { store.value = data ?? UNKNOWN; }, () => { store.value = UNKNOWN; })
    .finally(() => {
      store.inflight = null;
      store.listeners.forEach((fn) => fn(store.value));
    });
  return store.inflight;
};

const useStore = (key, enabled) => {
  const [value, setValue] = useState(stores[key].value);
  useEffect(() => {
    if (!enabled) return undefined;
    const store = stores[key];
    store.listeners.add(setValue);
    // A different signed-in user (new token) never reuses the previous user's access.
    if (store.value && store.token !== getStoredAuthToken()) store.value = null;
    if (!store.value) fetchStore(store);
    return () => store.listeners.delete(setValue);
  }, [key, enabled]);
  return enabled ? value : UNKNOWN;
};

/** Re-fetch effective access (after a plan, override, role or permission change, or sign-in). */
export const refreshAccess = () => {
  Object.values(stores).forEach((s) => { s.value = null; if (s.listeners.size) fetchStore(s); });
};

/** Clear on sign-out so the next user never sees the previous user's access. */
export const clearAccess = () => Object.values(stores).forEach((s) => { s.value = null; });

const ORG_ROLES = new Set(["org-admin", "employee", "mentor", "student"]);

export function useFeatures(role) {
  const value = useStore("features", ORG_ROLES.has(role));
  const loading = ORG_ROLES.has(role) && value === null;
  const known = value && !value.unknown;
  const enabled = new Set(known ? value.enabled : []);
  return {
    loading,
    known,
    planName: known ? value.planName : null,
    access: known ? value.access : "Full",
    isEnabled: (code) => !known || !code || enabled.has(code),
    allEnabled: (codes) => !known || (codes || []).every((c) => enabled.has(c)),
    featureName: (code) => (known ? value.features?.find((f) => f.code === code)?.name : null) || code,
  };
}

export function usePlatformPermissions(role) {
  const value = useStore("platform", role === "super-admin");
  const known = value && !value.unknown;
  const set = new Set(known ? value.permissions : []);
  return {
    loading: role === "super-admin" && value === null,
    known,
    roles: known ? value.roles : [],
    can: (permission) => !known || !permission || set.has(permission),
  };
}
