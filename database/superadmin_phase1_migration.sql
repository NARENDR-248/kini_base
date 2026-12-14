START TRANSACTION;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261124163754_AddSuperAdminMfaAndPlatformAuditLog') THEN

    ALTER TABLE `SuperAdmins` ADD `FailedLoginCount` int NOT NULL DEFAULT 0;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261124163754_AddSuperAdminMfaAndPlatformAuditLog') THEN

    ALTER TABLE `SuperAdmins` ADD `LastLoginAt` datetime(6) NULL;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261124163754_AddSuperAdminMfaAndPlatformAuditLog') THEN

    ALTER TABLE `SuperAdmins` ADD `LockoutUntil` datetime(6) NULL;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261124163754_AddSuperAdminMfaAndPlatformAuditLog') THEN

    ALTER TABLE `SuperAdmins` ADD `MfaEnabled` tinyint(1) NOT NULL DEFAULT FALSE;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261124163754_AddSuperAdminMfaAndPlatformAuditLog') THEN

    ALTER TABLE `SuperAdmins` ADD `MfaEnabledAt` datetime(6) NULL;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261124163754_AddSuperAdminMfaAndPlatformAuditLog') THEN

    ALTER TABLE `SuperAdmins` ADD `MfaLastUsedStep` bigint NULL;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261124163754_AddSuperAdminMfaAndPlatformAuditLog') THEN

    ALTER TABLE `SuperAdmins` ADD `MfaSecretEncrypted` varchar(512) CHARACTER SET utf8mb4 NULL;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261124163754_AddSuperAdminMfaAndPlatformAuditLog') THEN

    CREATE TABLE `PlatformAuditLogs` (
        `PlatformAuditLogId` bigint NOT NULL AUTO_INCREMENT,
        `ActorType` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
        `ActorId` int NULL,
        `ActorEmail` varchar(256) CHARACTER SET utf8mb4 NULL,
        `Action` varchar(80) CHARACTER SET utf8mb4 NOT NULL,
        `TargetType` varchar(60) CHARACTER SET utf8mb4 NULL,
        `TargetId` varchar(100) CHARACTER SET utf8mb4 NULL,
        `Details` varchar(1000) CHARACTER SET utf8mb4 NULL,
        `IpAddress` varchar(64) CHARACTER SET utf8mb4 NULL,
        `CreatedAt` datetime(6) NOT NULL,
        CONSTRAINT `PK_PlatformAuditLogs` PRIMARY KEY (`PlatformAuditLogId`)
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
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261124163754_AddSuperAdminMfaAndPlatformAuditLog') THEN

    CREATE INDEX `IX_PlatformAuditLogs_Action_CreatedAt` ON `PlatformAuditLogs` (`Action`, `CreatedAt`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261124163754_AddSuperAdminMfaAndPlatformAuditLog') THEN

    CREATE INDEX `IX_PlatformAuditLogs_CreatedAt` ON `PlatformAuditLogs` (`CreatedAt`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261124163754_AddSuperAdminMfaAndPlatformAuditLog') THEN

    INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
    VALUES ('20261124163754_AddSuperAdminMfaAndPlatformAuditLog', '8.0.18');

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

COMMIT;

