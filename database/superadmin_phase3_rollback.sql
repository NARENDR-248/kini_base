-- Rollback for Super Admin Phase 3 (AddOrganizationProfileAndTenantCatalogs).
-- Removes only what the migration added. Run only if you need to undo it,
-- and only after restoring any data you want from database/backups/*_before_phase3_*.json.
-- Note: values entered into the new columns after the migration are lost by this rollback.

ALTER TABLE `Skills`       DROP FOREIGN KEY `FK_Skills_Organizations_OrganizationId`;
ALTER TABLE `Roles`        DROP FOREIGN KEY `FK_Roles_Organizations_OrganizationId`;
ALTER TABLE `Competencies` DROP FOREIGN KEY `FK_Competencies_Organizations_OrganizationId`;

DROP INDEX `IX_Skills_OrganizationId`          ON `Skills`;
DROP INDEX `IX_Roles_OrganizationId`           ON `Roles`;
DROP INDEX `IX_Competencies_OrganizationId`    ON `Competencies`;
DROP INDEX `IX_Organizations_OrganizationCode` ON `Organizations`;

ALTER TABLE `Skills`       DROP COLUMN `OrganizationId`;
ALTER TABLE `Roles`        DROP COLUMN `OrganizationId`;
ALTER TABLE `Competencies` DROP COLUMN `OrganizationId`;

ALTER TABLE `Organizations`
  DROP COLUMN `OrganizationCode`,
  DROP COLUMN `OrganizationType`,
  DROP COLUMN `Description`,
  DROP COLUMN `AlternatePhone`,
  DROP COLUMN `PinCode`,
  DROP COLUMN `TimeZone`,
  DROP COLUMN `Currency`,
  DROP COLUMN `ArchivedAt`;

-- Organizations archived after the migration: restore their previous status first, e.g.
-- UPDATE `Organizations` SET `Status` = 'Suspended' WHERE `Status` = 'Archived';

DELETE FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125005743_AddOrganizationProfileAndTenantCatalogs';
