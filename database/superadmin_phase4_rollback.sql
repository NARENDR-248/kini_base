-- Rollback for Super Admin Phase 4 (20261125015207_AddPlatformSubscriptionBilling).
-- Removes only what the migration added. Run only to undo it, with the backend stopped.
-- WARNING: plans, checkout orders, platform payments, platform invoices, subscription
-- history, reminders and platform payment settings created after the migration are
-- deleted by this rollback. Export anything you need first. Pre-migration copies of
-- Organizations and Subscriptions are in database/backups/*_before_phase4_*.json.

-- 1. Links from the existing Subscriptions table to the new plans table
ALTER TABLE `Subscriptions` DROP FOREIGN KEY `FK_Subscriptions_SubscriptionPlans_PlanId`;
ALTER TABLE `Subscriptions` DROP FOREIGN KEY `FK_Subscriptions_SubscriptionPlans_ScheduledPlanId`;

-- 2. New tables, children first
DROP TABLE IF EXISTS `SubscriptionInvoices`;
DROP TABLE IF EXISTS `SubscriptionPayments`;
DROP TABLE IF EXISTS `SubscriptionOrders`;
DROP TABLE IF EXISTS `SubscriptionNotifications`;
DROP TABLE IF EXISTS `SubscriptionHistory`;
DROP TABLE IF EXISTS `SubscriptionPlans`;
DROP TABLE IF EXISTS `PlatformPaymentSettings`;

-- 3. New indexes and columns on Subscriptions (IX_Subscriptions_OrganizationId is untouched)
DROP INDEX `IX_Subscriptions_ExpiryDate` ON `Subscriptions`;
DROP INDEX `IX_Subscriptions_OrganizationId_Status` ON `Subscriptions`;
DROP INDEX `IX_Subscriptions_PlanId` ON `Subscriptions`;
DROP INDEX `IX_Subscriptions_ScheduledPlanId` ON `Subscriptions`;

ALTER TABLE `Subscriptions`
  DROP COLUMN `BillingCycle`,
  DROP COLUMN `CancelReason`,
  DROP COLUMN `CancelledAt`,
  DROP COLUMN `ConcurrencyStamp`,
  DROP COLUMN `CreatedAt`,
  DROP COLUMN `Currency`,
  DROP COLUMN `GraceEndsAt`,
  DROP COLUMN `PlanId`,
  DROP COLUMN `ScheduledChangeAt`,
  DROP COLUMN `ScheduledPlanId`,
  DROP COLUMN `Status`,
  DROP COLUMN `UpdatedAt`;

-- 4. Organizations
ALTER TABLE `Organizations` DROP COLUMN `SubscriptionPolicy`;

DELETE FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling';
