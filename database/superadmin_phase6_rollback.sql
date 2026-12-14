-- Rollback for Super Admin Phase 6 (20261126013534_AddPlatformOperations).
-- Removes only what the migration added. Run only to undo it, with the backend stopped.
-- WARNING: support tickets, messages, attachment records, ticket history, announcements,
-- notification preferences, queued emails and platform settings created after the migration
-- are deleted, as are platform-staff notifications (rows with SuperAdminId set).
-- Take a backup of these tables first if any of that data matters.
-- Attachment files under the private storage root (support/...) are not touched by this script.

DROP TABLE IF EXISTS `PlatformSupportAttachments`;
DROP TABLE IF EXISTS `PlatformSupportTicketHistory`;
DROP TABLE IF EXISTS `PlatformSupportMessages`;
DROP TABLE IF EXISTS `PlatformSupportTickets`;
DROP TABLE IF EXISTS `PlatformSupportSlaPolicies`;
DROP TABLE IF EXISTS `PlatformAnnouncementReads`;
DROP TABLE IF EXISTS `PlatformAnnouncementTargets`;
DROP TABLE IF EXISTS `PlatformAnnouncements`;
DROP TABLE IF EXISTS `PlatformNotificationPreferences`;
DROP TABLE IF EXISTS `PlatformEmailOutbox`;
DROP TABLE IF EXISTS `PlatformSettings`;

-- Platform-staff notifications only exist from Phase 6 on.
DELETE FROM `Notifications` WHERE `SuperAdminId` IS NOT NULL;
ALTER TABLE `Notifications` DROP FOREIGN KEY `FK_Notifications_SuperAdmins_SuperAdminId`;
ALTER TABLE `Notifications` DROP INDEX `IX_Notifications_SuperAdminId_IsRead`;
ALTER TABLE `Notifications` DROP INDEX `IX_Notifications_DedupKey`;
ALTER TABLE `Notifications` DROP COLUMN `SuperAdminId`, DROP COLUMN `DedupKey`, DROP COLUMN `Link`;

-- Role links cascade with the permissions.
DELETE FROM `PlatformPermissions` WHERE `Code` IN ('support.view', 'support.reply', 'support.assign', 'support.resolve', 'support.manage',
  'support.export', 'announcements.view', 'announcements.create', 'announcements.edit', 'announcements.publish', 'announcements.archive',
  'reports.view', 'reports.export', 'notifications.view', 'organizations.monitor');

DELETE FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations';
