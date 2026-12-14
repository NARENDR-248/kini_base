START TRANSACTION;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    ALTER TABLE `Notifications` ADD `DedupKey` varchar(150) CHARACTER SET utf8mb4 NULL;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    ALTER TABLE `Notifications` ADD `Link` varchar(300) CHARACTER SET utf8mb4 NULL;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    ALTER TABLE `Notifications` ADD `SuperAdminId` int NULL;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE TABLE `PlatformAnnouncements` (
        `AnnouncementId` int NOT NULL AUTO_INCREMENT,
        `Title` varchar(200) CHARACTER SET utf8mb4 NOT NULL,
        `Body` varchar(5000) CHARACTER SET utf8mb4 NOT NULL,
        `Type` varchar(40) CHARACTER SET utf8mb4 NOT NULL,
        `Priority` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
        `TargetScope` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
        `AudienceJson` varchar(500) CHARACTER SET utf8mb4 NOT NULL,
        `Status` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
        `PublishAt` datetime(6) NULL,
        `ExpiresAt` datetime(6) NULL,
        `PublishedAt` datetime(6) NULL,
        `NotifiedAt` datetime(6) NULL,
        `AttachmentPath` varchar(300) CHARACTER SET utf8mb4 NULL,
        `AttachmentName` varchar(200) CHARACTER SET utf8mb4 NULL,
        `AttachmentType` varchar(60) CHARACTER SET utf8mb4 NULL,
        `CreatedBy` int NULL,
        `UpdatedBy` int NULL,
        `CreatedAt` datetime(6) NOT NULL,
        `UpdatedAt` datetime(6) NOT NULL,
        `ConcurrencyStamp` varchar(32) CHARACTER SET utf8mb4 NOT NULL,
        CONSTRAINT `PK_PlatformAnnouncements` PRIMARY KEY (`AnnouncementId`)
    ) CHARACTER SET=utf8mb4;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE TABLE `PlatformEmailOutbox` (
        `Id` bigint NOT NULL AUTO_INCREMENT,
        `ToEmail` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
        `Subject` varchar(250) CHARACTER SET utf8mb4 NOT NULL,
        `HtmlBody` mediumtext CHARACTER SET utf8mb4 NOT NULL,
        `DedupKey` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
        `Status` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
        `Attempts` int NOT NULL,
        `NextAttemptAt` datetime(6) NOT NULL,
        `LastError` varchar(200) CHARACTER SET utf8mb4 NULL,
        `CreatedAt` datetime(6) NOT NULL,
        `SentAt` datetime(6) NULL,
        CONSTRAINT `PK_PlatformEmailOutbox` PRIMARY KEY (`Id`)
    ) CHARACTER SET=utf8mb4;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE TABLE `PlatformNotificationPreferences` (
        `RecipientType` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
        `RecipientId` int NOT NULL,
        `NotificationType` varchar(60) CHARACTER SET utf8mb4 NOT NULL,
        `InApp` tinyint(1) NOT NULL,
        `Email` tinyint(1) NOT NULL,
        `UpdatedAt` datetime(6) NOT NULL,
        CONSTRAINT `PK_PlatformNotificationPreferences` PRIMARY KEY (`RecipientType`, `RecipientId`, `NotificationType`)
    ) CHARACTER SET=utf8mb4;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE TABLE `PlatformSettings` (
        `Key` varchar(40) CHARACTER SET utf8mb4 NOT NULL,
        `ValueJson` varchar(8000) CHARACTER SET utf8mb4 NOT NULL,
        `UpdatedAt` datetime(6) NOT NULL,
        `UpdatedBy` int NULL,
        `ConcurrencyStamp` varchar(32) CHARACTER SET utf8mb4 NOT NULL,
        CONSTRAINT `PK_PlatformSettings` PRIMARY KEY (`Key`)
    ) CHARACTER SET=utf8mb4;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE TABLE `PlatformSupportSlaPolicies` (
        `Priority` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
        `FirstResponseMinutes` int NOT NULL,
        `ResolutionMinutes` int NOT NULL,
        `RoundTheClock` tinyint(1) NOT NULL,
        `IsActive` tinyint(1) NOT NULL,
        `UpdatedAt` datetime(6) NOT NULL,
        `UpdatedBy` int NULL,
        CONSTRAINT `PK_PlatformSupportSlaPolicies` PRIMARY KEY (`Priority`)
    ) CHARACTER SET=utf8mb4;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE TABLE `PlatformSupportTickets` (
        `TicketId` int NOT NULL AUTO_INCREMENT,
        `TicketNumber` varchar(20) CHARACTER SET utf8mb4 NULL,
        `OrganizationId` int NOT NULL,
        `CreatedByType` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
        `CreatedById` int NULL,
        `CreatedByName` varchar(150) CHARACTER SET utf8mb4 NULL,
        `ContactEmail` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
        `Subject` varchar(200) CHARACTER SET utf8mb4 NOT NULL,
        `Description` varchar(8000) CHARACTER SET utf8mb4 NOT NULL,
        `Category` varchar(60) CHARACTER SET utf8mb4 NOT NULL,
        `RelatedModule` varchar(60) CHARACTER SET utf8mb4 NULL,
        `Priority` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
        `Status` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
        `AssignedToSuperAdminId` int NULL,
        `FirstResponseDueAt` datetime(6) NULL,
        `FirstResponseAt` datetime(6) NULL,
        `ResolutionDueAt` datetime(6) NULL,
        `ResolvedAt` datetime(6) NULL,
        `ClosedAt` datetime(6) NULL,
        `SlaPausedAt` datetime(6) NULL,
        `SlaPausedSeconds` bigint NOT NULL,
        `ReopenCount` int NOT NULL,
        `LastActivityAt` datetime(6) NOT NULL,
        `CreatedAt` datetime(6) NOT NULL,
        `UpdatedAt` datetime(6) NOT NULL,
        `ConcurrencyStamp` varchar(32) CHARACTER SET utf8mb4 NOT NULL,
        CONSTRAINT `PK_PlatformSupportTickets` PRIMARY KEY (`TicketId`),
        CONSTRAINT `FK_PlatformSupportTickets_Organizations_OrganizationId` FOREIGN KEY (`OrganizationId`) REFERENCES `Organizations` (`OrganizationId`) ON DELETE RESTRICT,
        CONSTRAINT `FK_PlatformSupportTickets_SuperAdmins_AssignedToSuperAdminId` FOREIGN KEY (`AssignedToSuperAdminId`) REFERENCES `SuperAdmins` (`SuperAdminId`) ON DELETE RESTRICT
    ) CHARACTER SET=utf8mb4;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE TABLE `PlatformAnnouncementReads` (
        `AnnouncementId` int NOT NULL,
        `ReaderType` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
        `ReaderId` int NOT NULL,
        `ReadAt` datetime(6) NOT NULL,
        CONSTRAINT `PK_PlatformAnnouncementReads` PRIMARY KEY (`AnnouncementId`, `ReaderType`, `ReaderId`),
        CONSTRAINT `FK_PlatformAnnouncementReads_PlatformAnnouncements_Announcement~` FOREIGN KEY (`AnnouncementId`) REFERENCES `PlatformAnnouncements` (`AnnouncementId`) ON DELETE CASCADE
    ) CHARACTER SET=utf8mb4;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE TABLE `PlatformAnnouncementTargets` (
        `AnnouncementId` int NOT NULL,
        `TargetType` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
        `TargetId` int NOT NULL,
        CONSTRAINT `PK_PlatformAnnouncementTargets` PRIMARY KEY (`AnnouncementId`, `TargetType`, `TargetId`),
        CONSTRAINT `FK_PlatformAnnouncementTargets_PlatformAnnouncements_Announceme~` FOREIGN KEY (`AnnouncementId`) REFERENCES `PlatformAnnouncements` (`AnnouncementId`) ON DELETE CASCADE
    ) CHARACTER SET=utf8mb4;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE TABLE `PlatformSupportMessages` (
        `MessageId` bigint NOT NULL AUTO_INCREMENT,
        `TicketId` int NOT NULL,
        `AuthorType` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
        `AuthorId` int NULL,
        `AuthorName` varchar(150) CHARACTER SET utf8mb4 NULL,
        `Body` varchar(8000) CHARACTER SET utf8mb4 NOT NULL,
        `IsInternal` tinyint(1) NOT NULL,
        `CreatedAt` datetime(6) NOT NULL,
        CONSTRAINT `PK_PlatformSupportMessages` PRIMARY KEY (`MessageId`),
        CONSTRAINT `FK_PlatformSupportMessages_PlatformSupportTickets_TicketId` FOREIGN KEY (`TicketId`) REFERENCES `PlatformSupportTickets` (`TicketId`) ON DELETE RESTRICT
    ) CHARACTER SET=utf8mb4;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE TABLE `PlatformSupportTicketHistory` (
        `HistoryId` bigint NOT NULL AUTO_INCREMENT,
        `TicketId` int NOT NULL,
        `Action` varchar(40) CHARACTER SET utf8mb4 NOT NULL,
        `FromValue` varchar(200) CHARACTER SET utf8mb4 NULL,
        `ToValue` varchar(200) CHARACTER SET utf8mb4 NULL,
        `ActorType` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
        `ActorId` int NULL,
        `ActorName` varchar(150) CHARACTER SET utf8mb4 NULL,
        `Note` varchar(500) CHARACTER SET utf8mb4 NULL,
        `CreatedAt` datetime(6) NOT NULL,
        CONSTRAINT `PK_PlatformSupportTicketHistory` PRIMARY KEY (`HistoryId`),
        CONSTRAINT `FK_PlatformSupportTicketHistory_PlatformSupportTickets_TicketId` FOREIGN KEY (`TicketId`) REFERENCES `PlatformSupportTickets` (`TicketId`) ON DELETE RESTRICT
    ) CHARACTER SET=utf8mb4;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE TABLE `PlatformSupportAttachments` (
        `AttachmentId` bigint NOT NULL AUTO_INCREMENT,
        `TicketId` int NOT NULL,
        `MessageId` bigint NULL,
        `IsInternal` tinyint(1) NOT NULL,
        `StoragePath` varchar(300) CHARACTER SET utf8mb4 NOT NULL,
        `OriginalFileName` varchar(200) CHARACTER SET utf8mb4 NOT NULL,
        `ContentType` varchar(60) CHARACTER SET utf8mb4 NOT NULL,
        `SizeBytes` bigint NOT NULL,
        `Sha256` varchar(64) CHARACTER SET utf8mb4 NOT NULL,
        `UploadedByType` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
        `UploadedById` int NULL,
        `ScanStatus` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
        `CreatedAt` datetime(6) NOT NULL,
        CONSTRAINT `PK_PlatformSupportAttachments` PRIMARY KEY (`AttachmentId`),
        CONSTRAINT `FK_PlatformSupportAttachments_PlatformSupportMessages_MessageId` FOREIGN KEY (`MessageId`) REFERENCES `PlatformSupportMessages` (`MessageId`) ON DELETE RESTRICT,
        CONSTRAINT `FK_PlatformSupportAttachments_PlatformSupportTickets_TicketId` FOREIGN KEY (`TicketId`) REFERENCES `PlatformSupportTickets` (`TicketId`) ON DELETE RESTRICT
    ) CHARACTER SET=utf8mb4;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE UNIQUE INDEX `IX_Notifications_DedupKey` ON `Notifications` (`DedupKey`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE INDEX `IX_Notifications_SuperAdminId_IsRead` ON `Notifications` (`SuperAdminId`, `IsRead`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE INDEX `IX_PlatformAnnouncements_ExpiresAt` ON `PlatformAnnouncements` (`ExpiresAt`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE INDEX `IX_PlatformAnnouncements_Status_PublishAt` ON `PlatformAnnouncements` (`Status`, `PublishAt`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE INDEX `IX_PlatformAnnouncementTargets_TargetType_TargetId` ON `PlatformAnnouncementTargets` (`TargetType`, `TargetId`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE UNIQUE INDEX `IX_PlatformEmailOutbox_DedupKey` ON `PlatformEmailOutbox` (`DedupKey`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE INDEX `IX_PlatformEmailOutbox_Status_NextAttemptAt` ON `PlatformEmailOutbox` (`Status`, `NextAttemptAt`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE INDEX `IX_PlatformSupportAttachments_MessageId` ON `PlatformSupportAttachments` (`MessageId`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE INDEX `IX_PlatformSupportAttachments_TicketId` ON `PlatformSupportAttachments` (`TicketId`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE INDEX `IX_PlatformSupportMessages_TicketId_CreatedAt` ON `PlatformSupportMessages` (`TicketId`, `CreatedAt`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE INDEX `IX_PlatformSupportTicketHistory_TicketId_CreatedAt` ON `PlatformSupportTicketHistory` (`TicketId`, `CreatedAt`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE INDEX `IX_PlatformSupportTickets_AssignedToSuperAdminId_Status` ON `PlatformSupportTickets` (`AssignedToSuperAdminId`, `Status`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE INDEX `IX_PlatformSupportTickets_CreatedAt` ON `PlatformSupportTickets` (`CreatedAt`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE INDEX `IX_PlatformSupportTickets_OrganizationId_Status` ON `PlatformSupportTickets` (`OrganizationId`, `Status`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE INDEX `IX_PlatformSupportTickets_Status_Priority` ON `PlatformSupportTickets` (`Status`, `Priority`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    CREATE UNIQUE INDEX `IX_PlatformSupportTickets_TicketNumber` ON `PlatformSupportTickets` (`TicketNumber`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    ALTER TABLE `Notifications` ADD CONSTRAINT `FK_Notifications_SuperAdmins_SuperAdminId` FOREIGN KEY (`SuperAdminId`) REFERENCES `SuperAdmins` (`SuperAdminId`) ON DELETE CASCADE;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    INSERT INTO `PlatformPermissions` (`Code`, `Module`, `Action`, `Description`) VALUES
    ('support.view', 'support', 'view', 'Read platform support tickets, including internal notes'),
    ('support.reply', 'support', 'reply', 'Reply and add internal notes on own or unassigned tickets'),
    ('support.assign', 'support', 'assign', 'Assign unassigned tickets (to self or others)'),
    ('support.resolve', 'support', 'resolve', 'Change status, resolve, close and reopen own or unassigned tickets'),
    ('support.manage', 'support', 'manage', 'Act on any ticket, reassign, change SLA policies'),
    ('support.export', 'support', 'export', 'Export support ticket reports'),
    ('announcements.view', 'announcements', 'view', 'View platform announcements'),
    ('announcements.create', 'announcements', 'create', 'Create announcement drafts'),
    ('announcements.edit', 'announcements', 'edit', 'Edit announcements'),
    ('announcements.publish', 'announcements', 'publish', 'Publish, schedule and unpublish announcements'),
    ('announcements.archive', 'announcements', 'archive', 'Archive announcements'),
    ('reports.view', 'reports', 'view', 'View platform reports and analytics'),
    ('reports.export', 'reports', 'export', 'Export platform reports'),
    ('notifications.view', 'notifications', 'view', 'Receive and read platform notifications'),
    ('organizations.monitor', 'organizations', 'monitor', 'View organization activity monitoring');

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    INSERT INTO `PlatformRolePermissions` (`RoleId`, `PermissionId`) SELECT r.`RoleId`, p.`PermissionId` FROM `PlatformRoles` r JOIN `PlatformPermissions` p ON p.`Code` IN ('support.view', 'support.reply', 'support.assign', 'support.resolve', 'support.manage', 'support.export', 'announcements.view', 'announcements.create', 'announcements.edit', 'announcements.publish', 'announcements.archive', 'reports.view', 'reports.export', 'notifications.view', 'organizations.monitor') WHERE r.`Code` = 'SUPER_ADMIN';

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    INSERT INTO `PlatformRolePermissions` (`RoleId`, `PermissionId`) SELECT r.`RoleId`, p.`PermissionId` FROM `PlatformRoles` r JOIN `PlatformPermissions` p ON p.`Code` IN ('support.view', 'support.reply', 'support.assign', 'support.resolve', 'support.manage', 'support.export', 'announcements.view', 'announcements.create', 'announcements.edit', 'announcements.publish', 'announcements.archive', 'reports.view', 'reports.export', 'notifications.view', 'organizations.monitor') WHERE r.`Code` = 'PLATFORM_ADMIN';

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    INSERT INTO `PlatformRolePermissions` (`RoleId`, `PermissionId`) SELECT r.`RoleId`, p.`PermissionId` FROM `PlatformRoles` r JOIN `PlatformPermissions` p ON p.`Code` IN ('support.view', 'support.reply', 'support.assign', 'support.resolve', 'announcements.view', 'reports.view', 'notifications.view') WHERE r.`Code` = 'PLATFORM_SUPPORT';

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    INSERT INTO `PlatformRolePermissions` (`RoleId`, `PermissionId`) SELECT r.`RoleId`, p.`PermissionId` FROM `PlatformRoles` r JOIN `PlatformPermissions` p ON p.`Code` IN ('reports.view', 'reports.export', 'notifications.view') WHERE r.`Code` = 'PLATFORM_FINANCE';

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    INSERT INTO `PlatformRolePermissions` (`RoleId`, `PermissionId`) SELECT r.`RoleId`, p.`PermissionId` FROM `PlatformRoles` r JOIN `PlatformPermissions` p ON p.`Code` IN ('support.view', 'announcements.view', 'reports.view', 'notifications.view', 'organizations.monitor') WHERE r.`Code` = 'PLATFORM_AUDITOR';

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    INSERT INTO `PlatformSupportSlaPolicies` (`Priority`, `FirstResponseMinutes`, `ResolutionMinutes`, `RoundTheClock`, `IsActive`, `UpdatedAt`) VALUES
    ('Critical', 60, 480, 1, 1, UTC_TIMESTAMP(6)),
    ('High', 240, 1440, 0, 1, UTC_TIMESTAMP(6)),
    ('Medium', 720, 4320, 0, 1, UTC_TIMESTAMP(6)),
    ('Low', 1440, 7200, 0, 1, UTC_TIMESTAMP(6));

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    INSERT INTO `PlatformSettings` (`Key`, `ValueJson`, `UpdatedAt`, `ConcurrencyStamp`) VALUES
    ('general', '{"platformName":"Kini EduHub","supportEmail":"","supportPhone":"","businessAddress":"","defaultCurrency":"INR","defaultTimeZone":"Asia/Kolkata","logoPath":null}', UTC_TIMESTAMP(6), REPLACE(UUID(), '-', '')),
    ('support', '{"categories":["Login and Authentication","Student Management","Mentor Management","Course Management","Batch Management","Live Classes","Attendance","Assessments","Student Payments","Subscription Payments","Invoice Issues","HR Management","Feature Access","Technical Issues","Bug Report","Feature Request","Other"],"defaultPriority":"Medium","maxAttachmentMb":5,"businessHours":{"timeZone":"Asia/Kolkata","days":[1,2,3,4,5,6],"start":"09:00","end":"18:00"},"escalation":{"warnBeforeDueMinutes":30,"notifyRoleOnOverdue":"PLATFORM_ADMIN"},"organizationReopenDays":14}', UTC_TIMESTAMP(6), REPLACE(UUID(), '-', '')),
    ('notifications', '{"inAppEnabled":true,"emailEnabled":true,"renewalReminderDays":[30,15,7,3,1],"supportEmailToAssignee":true,"supportEmailToOrganization":true}', UTC_TIMESTAMP(6), REPLACE(UUID(), '-', '')),
    ('branding', '{"logoPath":null,"primaryColor":"#0B2A5B","secondaryColor":"#F97316","footerText":""}', UTC_TIMESTAMP(6), REPLACE(UUID(), '-', '')),
    ('maintenance', '{"noticeEnabled":false,"message":"","startsAt":null,"endsAt":null}', UTC_TIMESTAMP(6), REPLACE(UUID(), '-', ''));

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261126013534_AddPlatformOperations') THEN

    INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
    VALUES ('20261126013534_AddPlatformOperations', '8.0.18');

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

COMMIT;

