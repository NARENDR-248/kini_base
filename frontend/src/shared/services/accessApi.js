import apiClient from "./apiClient";
import { describeRequestError } from "./requestErrors";

/** Super Admin Phase 5: features, limits, platform roles/permissions/users, effective access. */

const sa = "/api/v1/super-admin";
const body = (response) => response?.data ?? response;
const id = (v) => encodeURIComponent(v);

export const accessError = (error, fallback) => describeRequestError(error, fallback);

export const featuresApi = {
  overview: () => apiClient.get(`${sa}/features`).then(body),
  create: (payload) => apiClient.post(`${sa}/features`, payload).then(body),
  update: (featureId, payload) => apiClient.put(`${sa}/features/${id(featureId)}`, payload).then(body),
  history: (params) => apiClient.get(`${sa}/features/history`, { params }).then(body),
  planFeatures: (planId) => apiClient.get(`${sa}/plans/${id(planId)}/features`).then(body),
  setPlanFeatures: (planId, featureCodes, reason) => apiClient.put(`${sa}/plans/${id(planId)}/features`, { featureCodes, reason }).then(body),
  organizationFeatures: (orgId) => apiClient.get(`${sa}/organizations/${id(orgId)}/features`).then(body),
  setOrganizationFeatures: (orgId, payload) => apiClient.put(`${sa}/organizations/${id(orgId)}/features`, payload).then(body),
  limits: (orgId) => apiClient.get(`${sa}/organizations/${id(orgId)}/limits`).then(body),
  setLimits: (orgId, payload) => apiClient.put(`${sa}/organizations/${id(orgId)}/limits`, payload).then(body),
};

export const platformRolesApi = {
  me: () => apiClient.get(`${sa}/me/permissions`).then(body),
  permissions: () => apiClient.get(`${sa}/permissions`).then(body),
  roles: () => apiClient.get(`${sa}/roles`).then(body),
  createRole: (payload) => apiClient.post(`${sa}/roles`, payload).then(body),
  updateRole: (roleId, payload) => apiClient.put(`${sa}/roles/${id(roleId)}`, payload).then(body),
  setRolePermissions: (roleId, permissions) => apiClient.put(`${sa}/roles/${id(roleId)}/permissions`, { permissions }).then(body),
  users: () => apiClient.get(`${sa}/platform-users`).then(body),
  createUser: (payload) => apiClient.post(`${sa}/platform-users`, payload).then(body),
  setUserRoles: (userId, roles, reason) => apiClient.post(`${sa}/platform-users/${id(userId)}/roles`, { roles, reason }).then(body),
  setUserActive: (userId, isActive) => apiClient.post(`${sa}/platform-users/${id(userId)}/active`, { isActive }).then(body),
};

export const organizationAccessApi = {
  features: () => apiClient.get("/api/v1/organization/features", { skipAuthRedirect: true }).then(body),
  usage: () => apiClient.get("/api/v1/organization/usage").then(body),
};
