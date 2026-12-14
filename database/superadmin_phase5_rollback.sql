-- Rollback for Super Admin Phase 5 (20261125181714_AddFeatureAccessAndPlatformRoles).
-- Removes only what the migration added. Run only to undo it, with the backend stopped.
-- WARNING: feature mappings, organization overrides, usage-limit overrides, feature history,
-- platform roles/permissions and role assignments created after the migration are deleted.
-- After rollback every platform user is again a full Super Admin (Phase 1-4 behaviour).

DROP TABLE IF EXISTS `PlatformUserRoles`;
DROP TABLE IF EXISTS `PlatformRolePermissions`;
DROP TABLE IF EXISTS `PlatformPermissions`;
DROP TABLE IF EXISTS `PlatformRoles`;
DROP TABLE IF EXISTS `OrganizationFeatureOverrides`;
DROP TABLE IF EXISTS `PlanFeatures`;
DROP TABLE IF EXISTS `PlatformFeatures`;
DROP TABLE IF EXISTS `OrganizationUsageLimits`;
DROP TABLE IF EXISTS `FeatureChangeHistory`;

ALTER TABLE `Subscriptions` DROP COLUMN `EntitledFeaturesJson`;
ALTER TABLE `SuperAdmins` DROP COLUMN `CreatedAt`, DROP COLUMN `FullName`;

DELETE FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles';
