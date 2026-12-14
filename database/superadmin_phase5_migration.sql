START TRANSACTION;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    ALTER TABLE `SuperAdmins` ADD `CreatedAt` datetime(6) NULL;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    ALTER TABLE `SuperAdmins` ADD `FullName` varchar(150) CHARACTER SET utf8mb4 NULL;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    ALTER TABLE `Subscriptions` ADD `EntitledFeaturesJson` varchar(4000) CHARACTER SET utf8mb4 NULL;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    CREATE TABLE `FeatureChangeHistory` (
        `Id` bigint NOT NULL AUTO_INCREMENT,
        `ChangeType` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
        `FeatureId` int NULL,
        `FeatureCode` varchar(60) CHARACTER SET utf8mb4 NULL,
        `PlanId` int NULL,
        `OrganizationId` int NULL,
        `PreviousValue` varchar(1000) CHARACTER SET utf8mb4 NULL,
        `NewValue` varchar(1000) CHARACTER SET utf8mb4 NULL,
        `Reason` varchar(500) CHARACTER SET utf8mb4 NULL,
        `ChangedBy` int NULL,
        `CreatedAt` datetime(6) NOT NULL,
        CONSTRAINT `PK_FeatureChangeHistory` PRIMARY KEY (`Id`)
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
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    CREATE TABLE `OrganizationUsageLimits` (
        `OrganizationId` int NOT NULL,
        `MaxStudents` int NULL,
        `MaxMentors` int NULL,
        `MaxEmployees` int NULL,
        `MaxBranches` int NULL,
        `MaxCourses` int NULL,
        `MaxBatches` int NULL,
        `MaxStorageMb` int NULL,
        `MaxConcurrentClasses` int NULL,
        `Reason` varchar(500) CHARACTER SET utf8mb4 NULL,
        `UpdatedBy` int NULL,
        `UpdatedAt` datetime(6) NOT NULL,
        `ConcurrencyStamp` varchar(32) CHARACTER SET utf8mb4 NOT NULL,
        CONSTRAINT `PK_OrganizationUsageLimits` PRIMARY KEY (`OrganizationId`),
        CONSTRAINT `FK_OrganizationUsageLimits_Organizations_OrganizationId` FOREIGN KEY (`OrganizationId`) REFERENCES `Organizations` (`OrganizationId`) ON DELETE RESTRICT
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
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    CREATE TABLE `PlatformFeatures` (
        `FeatureId` int NOT NULL AUTO_INCREMENT,
        `Code` varchar(60) CHARACTER SET utf8mb4 NOT NULL,
        `Name` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
        `Category` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
        `Description` varchar(500) CHARACTER SET utf8mb4 NULL,
        `IsCore` tinyint(1) NOT NULL,
        `IsActive` tinyint(1) NOT NULL,
        `SortOrder` int NOT NULL,
        `CreatedAt` datetime(6) NOT NULL,
        `UpdatedAt` datetime(6) NOT NULL,
        CONSTRAINT `PK_PlatformFeatures` PRIMARY KEY (`FeatureId`)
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
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    CREATE TABLE `PlatformPermissions` (
        `PermissionId` int NOT NULL AUTO_INCREMENT,
        `Code` varchar(60) CHARACTER SET utf8mb4 NOT NULL,
        `Module` varchar(40) CHARACTER SET utf8mb4 NOT NULL,
        `Action` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
        `Description` varchar(300) CHARACTER SET utf8mb4 NULL,
        CONSTRAINT `PK_PlatformPermissions` PRIMARY KEY (`PermissionId`)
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
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    CREATE TABLE `PlatformRoles` (
        `RoleId` int NOT NULL AUTO_INCREMENT,
        `Code` varchar(40) CHARACTER SET utf8mb4 NOT NULL,
        `Name` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
        `Description` varchar(500) CHARACTER SET utf8mb4 NULL,
        `IsSystem` tinyint(1) NOT NULL,
        `IsActive` tinyint(1) NOT NULL,
        `CreatedAt` datetime(6) NOT NULL,
        `UpdatedAt` datetime(6) NOT NULL,
        `ConcurrencyStamp` varchar(32) CHARACTER SET utf8mb4 NOT NULL,
        CONSTRAINT `PK_PlatformRoles` PRIMARY KEY (`RoleId`)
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
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    CREATE TABLE `OrganizationFeatureOverrides` (
        `OverrideId` int NOT NULL AUTO_INCREMENT,
        `OrganizationId` int NOT NULL,
        `FeatureId` int NOT NULL,
        `Mode` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
        `ExpiresAt` datetime(6) NULL,
        `Reason` varchar(500) CHARACTER SET utf8mb4 NOT NULL,
        `CreatedBy` int NULL,
        `CreatedAt` datetime(6) NOT NULL,
        `UpdatedAt` datetime(6) NOT NULL,
        CONSTRAINT `PK_OrganizationFeatureOverrides` PRIMARY KEY (`OverrideId`),
        CONSTRAINT `FK_OrganizationFeatureOverrides_Organizations_OrganizationId` FOREIGN KEY (`OrganizationId`) REFERENCES `Organizations` (`OrganizationId`) ON DELETE RESTRICT,
        CONSTRAINT `FK_OrganizationFeatureOverrides_PlatformFeatures_FeatureId` FOREIGN KEY (`FeatureId`) REFERENCES `PlatformFeatures` (`FeatureId`) ON DELETE RESTRICT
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
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    CREATE TABLE `PlanFeatures` (
        `PlanFeatureId` int NOT NULL AUTO_INCREMENT,
        `PlanId` int NOT NULL,
        `FeatureId` int NOT NULL,
        `CreatedAt` datetime(6) NOT NULL,
        CONSTRAINT `PK_PlanFeatures` PRIMARY KEY (`PlanFeatureId`),
        CONSTRAINT `FK_PlanFeatures_PlatformFeatures_FeatureId` FOREIGN KEY (`FeatureId`) REFERENCES `PlatformFeatures` (`FeatureId`) ON DELETE RESTRICT,
        CONSTRAINT `FK_PlanFeatures_SubscriptionPlans_PlanId` FOREIGN KEY (`PlanId`) REFERENCES `SubscriptionPlans` (`PlanId`) ON DELETE CASCADE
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
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    CREATE TABLE `PlatformRolePermissions` (
        `RoleId` int NOT NULL,
        `PermissionId` int NOT NULL,
        CONSTRAINT `PK_PlatformRolePermissions` PRIMARY KEY (`RoleId`, `PermissionId`),
        CONSTRAINT `FK_PlatformRolePermissions_PlatformPermissions_PermissionId` FOREIGN KEY (`PermissionId`) REFERENCES `PlatformPermissions` (`PermissionId`) ON DELETE CASCADE,
        CONSTRAINT `FK_PlatformRolePermissions_PlatformRoles_RoleId` FOREIGN KEY (`RoleId`) REFERENCES `PlatformRoles` (`RoleId`) ON DELETE CASCADE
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
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    CREATE TABLE `PlatformUserRoles` (
        `SuperAdminId` int NOT NULL,
        `RoleId` int NOT NULL,
        `AssignedAt` datetime(6) NOT NULL,
        `AssignedBy` int NULL,
        CONSTRAINT `PK_PlatformUserRoles` PRIMARY KEY (`SuperAdminId`, `RoleId`),
        CONSTRAINT `FK_PlatformUserRoles_PlatformRoles_RoleId` FOREIGN KEY (`RoleId`) REFERENCES `PlatformRoles` (`RoleId`) ON DELETE RESTRICT,
        CONSTRAINT `FK_PlatformUserRoles_SuperAdmins_SuperAdminId` FOREIGN KEY (`SuperAdminId`) REFERENCES `SuperAdmins` (`SuperAdminId`) ON DELETE CASCADE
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
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    CREATE INDEX `IX_FeatureChangeHistory_CreatedAt` ON `FeatureChangeHistory` (`CreatedAt`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    CREATE INDEX `IX_FeatureChangeHistory_OrganizationId_CreatedAt` ON `FeatureChangeHistory` (`OrganizationId`, `CreatedAt`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    CREATE INDEX `IX_FeatureChangeHistory_PlanId_CreatedAt` ON `FeatureChangeHistory` (`PlanId`, `CreatedAt`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    CREATE INDEX `IX_OrganizationFeatureOverrides_FeatureId` ON `OrganizationFeatureOverrides` (`FeatureId`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    CREATE UNIQUE INDEX `IX_OrganizationFeatureOverrides_OrganizationId_FeatureId` ON `OrganizationFeatureOverrides` (`OrganizationId`, `FeatureId`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    CREATE INDEX `IX_PlanFeatures_FeatureId` ON `PlanFeatures` (`FeatureId`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    CREATE UNIQUE INDEX `IX_PlanFeatures_PlanId_FeatureId` ON `PlanFeatures` (`PlanId`, `FeatureId`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    CREATE UNIQUE INDEX `IX_PlatformFeatures_Code` ON `PlatformFeatures` (`Code`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    CREATE UNIQUE INDEX `IX_PlatformPermissions_Code` ON `PlatformPermissions` (`Code`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    CREATE INDEX `IX_PlatformRolePermissions_PermissionId` ON `PlatformRolePermissions` (`PermissionId`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    CREATE UNIQUE INDEX `IX_PlatformRoles_Code` ON `PlatformRoles` (`Code`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    CREATE INDEX `IX_PlatformUserRoles_RoleId` ON `PlatformUserRoles` (`RoleId`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    INSERT INTO `PlatformFeatures` (`Code`, `Name`, `Category`, `Description`, `IsCore`, `IsActive`, `SortOrder`, `CreatedAt`, `UpdatedAt`) VALUES
    ('academic.student-portal', 'Student Portal', 'Academic', NULL, 1, 1, 1, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('academic.mentor-portal', 'Mentor Portal', 'Academic', NULL, 0, 1, 2, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('academic.courses', 'Course Management', 'Academic', NULL, 0, 1, 3, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('academic.batches', 'Batch Management', 'Academic', NULL, 0, 1, 4, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('academic.class-scheduling', 'Class Scheduling', 'Academic', NULL, 0, 1, 5, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('academic.live-classes', 'Live Classes', 'Academic', NULL, 0, 1, 6, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('academic.recordings', 'Class Recordings', 'Academic', NULL, 0, 1, 7, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('academic.course-materials', 'Course Materials', 'Academic', NULL, 0, 1, 8, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('academic.syllabus', 'Syllabus Management', 'Academic', NULL, 0, 1, 9, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('academic.student-attendance', 'Student Attendance', 'Academic', NULL, 0, 1, 10, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('academic.assessments', 'Assessments', 'Academic', NULL, 0, 1, 11, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('academic.quizzes', 'Quizzes', 'Academic', NULL, 0, 1, 12, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('academic.certificates', 'Certificates', 'Academic', NULL, 0, 1, 13, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('academic.student-progress', 'Student Progress', 'Academic', NULL, 0, 1, 14, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('academic.mentor-chat', 'Mentor Chat', 'Academic', NULL, 0, 1, 15, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('admin.dashboard', 'Organization Dashboard', 'Administration', NULL, 1, 1, 16, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('admin.admissions', 'Admissions', 'Administration', NULL, 0, 1, 17, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('admin.enrollment-approvals', 'Enrollment Approvals', 'Administration', NULL, 0, 1, 18, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('admin.payment-verification', 'Payment Verification', 'Administration', NULL, 0, 1, 19, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('admin.fees-payments', 'Fees and Payments', 'Administration', NULL, 0, 1, 20, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('admin.invoices', 'Invoices', 'Administration', NULL, 0, 1, 21, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('admin.revenue-reports', 'Revenue Reports', 'Administration', NULL, 0, 1, 22, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('admin.branches', 'Branch Management', 'Administration', NULL, 0, 1, 23, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('admin.employees', 'Employee Management', 'Administration', NULL, 0, 1, 24, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('admin.operations-portal', 'Operations Portal', 'Administration', NULL, 0, 1, 25, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('hr.dashboard', 'HR Dashboard', 'HR', NULL, 0, 1, 26, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('hr.onboarding', 'Employee Onboarding', 'HR', NULL, 0, 1, 27, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('hr.attendance', 'Employee Attendance', 'HR', NULL, 0, 1, 28, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('hr.leave', 'Leave Management', 'HR', NULL, 0, 1, 29, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('hr.holidays', 'Holidays', 'HR', NULL, 0, 1, 30, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('hr.payroll', 'Payroll', 'HR', NULL, 0, 1, 31, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('hr.payslips', 'Payslips', 'HR', NULL, 0, 1, 32, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('hr.recruitment', 'Recruitment', 'HR', NULL, 0, 1, 33, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('hr.appraisals', 'Appraisals', 'HR', NULL, 0, 1, 34, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('hr.assets', 'Asset Management', 'HR', NULL, 0, 1, 35, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('hr.exit', 'Exit Management', 'HR', NULL, 0, 1, 36, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('hr.tickets', 'HR Tickets', 'HR', NULL, 0, 1, 37, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('hr.reports', 'HR Reports', 'HR', NULL, 0, 1, 38, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('adv.ai-career-coach', 'AI Career Coach', 'Advanced', NULL, 0, 1, 39, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('adv.chatbot', 'Kini Assistant Chatbot', 'Advanced', NULL, 0, 1, 40, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('adv.analytics', 'Advanced Analytics', 'Advanced', NULL, 0, 1, 41, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('adv.upi-gateway', 'Online UPI Gateway', 'Advanced', NULL, 0, 1, 42, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('adv.advanced-reports', 'Advanced Reports', 'Advanced', NULL, 0, 1, 43, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('adv.custom-branding', 'Custom Branding', 'Advanced', NULL, 0, 1, 44, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
    ('adv.data-export', 'Data Export', 'Advanced', NULL, 0, 1, 45, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6));

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    INSERT INTO `PlatformPermissions` (`Code`, `Module`, `Action`, `Description`) VALUES
    ('organizations.view', 'organizations', 'view', NULL),
    ('organizations.create', 'organizations', 'create', NULL),
    ('organizations.edit', 'organizations', 'edit', NULL),
    ('organizations.approve', 'organizations', 'approve', NULL),
    ('organizations.reject', 'organizations', 'reject', NULL),
    ('organizations.suspend', 'organizations', 'suspend', NULL),
    ('organizations.activate', 'organizations', 'activate', NULL),
    ('organizations.archive', 'organizations', 'archive', NULL),
    ('organizations.export', 'organizations', 'export', NULL),
    ('subscriptions.view', 'subscriptions', 'view', NULL),
    ('subscriptions.manage', 'subscriptions', 'manage', NULL),
    ('plans.view', 'plans', 'view', NULL),
    ('plans.manage', 'plans', 'manage', NULL),
    ('payments.view', 'payments', 'view', NULL),
    ('payments.verify', 'payments', 'verify', NULL),
    ('payments.reject', 'payments', 'reject', NULL),
    ('invoices.view', 'invoices', 'view', NULL),
    ('invoices.export', 'invoices', 'export', NULL),
    ('invoices.email', 'invoices', 'email', NULL),
    ('revenue.view', 'revenue', 'view', NULL),
    ('revenue.export', 'revenue', 'export', NULL),
    ('features.view', 'features', 'view', NULL),
    ('features.manage', 'features', 'manage', NULL),
    ('roles.view', 'roles', 'view', NULL),
    ('roles.manage', 'roles', 'manage', NULL),
    ('platform-users.view', 'platform-users', 'view', NULL),
    ('platform-users.manage', 'platform-users', 'manage', NULL),
    ('audit.view', 'audit', 'view', NULL),
    ('audit.export', 'audit', 'export', NULL),
    ('settings.view', 'settings', 'view', NULL),
    ('settings.manage', 'settings', 'manage', NULL),
    ('dashboard.view', 'dashboard', 'view', NULL);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    INSERT INTO `PlatformRoles` (`Code`, `Name`, `Description`, `IsSystem`, `IsActive`, `CreatedAt`, `UpdatedAt`, `ConcurrencyStamp`) VALUES
    ('SUPER_ADMIN', 'Super Admin', 'Complete platform administration.', 1, 1, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6), REPLACE(UUID(), '-', '')),
    ('PLATFORM_ADMIN', 'Platform Admin', 'Manages organizations, applications and subscriptions.', 1, 1, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6), REPLACE(UUID(), '-', '')),
    ('PLATFORM_FINANCE', 'Platform Finance', 'Verifies subscription payments; invoices and revenue.', 1, 1, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6), REPLACE(UUID(), '-', '')),
    ('PLATFORM_SUPPORT', 'Platform Support', 'Read-only organization and subscription summaries for support.', 1, 1, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6), REPLACE(UUID(), '-', '')),
    ('PLATFORM_AUDITOR', 'Platform Auditor', 'Reads audit logs and financial records; changes nothing.', 1, 1, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6), REPLACE(UUID(), '-', ''));

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    INSERT INTO `PlatformRolePermissions` (`RoleId`, `PermissionId`) SELECT r.`RoleId`, p.`PermissionId` FROM `PlatformRoles` r JOIN `PlatformPermissions` p ON p.`Code` IN ('organizations.view', 'organizations.create', 'organizations.edit', 'organizations.approve', 'organizations.reject', 'organizations.suspend', 'organizations.activate', 'organizations.archive', 'organizations.export', 'subscriptions.view', 'subscriptions.manage', 'plans.view', 'plans.manage', 'payments.view', 'payments.verify', 'payments.reject', 'invoices.view', 'invoices.export', 'invoices.email', 'revenue.view', 'revenue.export', 'features.view', 'features.manage', 'roles.view', 'roles.manage', 'platform-users.view', 'platform-users.manage', 'audit.view', 'audit.export', 'settings.view', 'settings.manage', 'dashboard.view') WHERE r.`Code` = 'SUPER_ADMIN';

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    INSERT INTO `PlatformRolePermissions` (`RoleId`, `PermissionId`) SELECT r.`RoleId`, p.`PermissionId` FROM `PlatformRoles` r JOIN `PlatformPermissions` p ON p.`Code` IN ('organizations.view', 'organizations.create', 'organizations.edit', 'organizations.approve', 'organizations.reject', 'organizations.suspend', 'organizations.activate', 'organizations.export', 'subscriptions.view', 'subscriptions.manage', 'plans.view', 'dashboard.view') WHERE r.`Code` = 'PLATFORM_ADMIN';

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    INSERT INTO `PlatformRolePermissions` (`RoleId`, `PermissionId`) SELECT r.`RoleId`, p.`PermissionId` FROM `PlatformRoles` r JOIN `PlatformPermissions` p ON p.`Code` IN ('payments.view', 'payments.verify', 'payments.reject', 'invoices.view', 'invoices.export', 'invoices.email', 'revenue.view', 'revenue.export', 'subscriptions.view', 'dashboard.view') WHERE r.`Code` = 'PLATFORM_FINANCE';

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    INSERT INTO `PlatformRolePermissions` (`RoleId`, `PermissionId`) SELECT r.`RoleId`, p.`PermissionId` FROM `PlatformRoles` r JOIN `PlatformPermissions` p ON p.`Code` IN ('organizations.view', 'subscriptions.view', 'dashboard.view') WHERE r.`Code` = 'PLATFORM_SUPPORT';

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    INSERT INTO `PlatformRolePermissions` (`RoleId`, `PermissionId`) SELECT r.`RoleId`, p.`PermissionId` FROM `PlatformRoles` r JOIN `PlatformPermissions` p ON p.`Code` IN ('audit.view', 'audit.export', 'organizations.view', 'subscriptions.view', 'payments.view', 'invoices.view', 'revenue.view', 'dashboard.view') WHERE r.`Code` = 'PLATFORM_AUDITOR';

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    INSERT INTO `PlatformUserRoles` (`SuperAdminId`, `RoleId`, `AssignedAt`, `AssignedBy`) SELECT s.`SuperAdminId`, r.`RoleId`, UTC_TIMESTAMP(6), NULL FROM `SuperAdmins` s JOIN `PlatformRoles` r ON r.`Code` = 'SUPER_ADMIN';

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    INSERT INTO `PlanFeatures` (`PlanId`, `FeatureId`, `CreatedAt`) SELECT pl.`PlanId`, f.`FeatureId`, UTC_TIMESTAMP(6) FROM `SubscriptionPlans` pl JOIN `PlatformFeatures` f ON f.`Code` IN ('academic.student-portal', 'academic.mentor-portal', 'academic.courses', 'academic.batches', 'academic.class-scheduling', 'academic.live-classes', 'academic.recordings', 'academic.course-materials', 'academic.syllabus', 'academic.student-attendance', 'academic.assessments', 'academic.quizzes', 'academic.certificates', 'academic.student-progress', 'academic.mentor-chat', 'admin.dashboard', 'admin.admissions', 'admin.enrollment-approvals', 'admin.payment-verification', 'admin.fees-payments', 'admin.invoices') WHERE pl.`Code` = 'BASIC';

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    INSERT INTO `PlanFeatures` (`PlanId`, `FeatureId`, `CreatedAt`) SELECT pl.`PlanId`, f.`FeatureId`, UTC_TIMESTAMP(6) FROM `SubscriptionPlans` pl JOIN `PlatformFeatures` f ON f.`Code` IN ('academic.student-portal', 'academic.mentor-portal', 'academic.courses', 'academic.batches', 'academic.class-scheduling', 'academic.live-classes', 'academic.recordings', 'academic.course-materials', 'academic.syllabus', 'academic.student-attendance', 'academic.assessments', 'academic.quizzes', 'academic.certificates', 'academic.student-progress', 'academic.mentor-chat', 'admin.dashboard', 'admin.admissions', 'admin.enrollment-approvals', 'admin.payment-verification', 'admin.fees-payments', 'admin.invoices', 'admin.revenue-reports', 'admin.branches', 'admin.employees', 'admin.operations-portal', 'hr.dashboard', 'hr.onboarding', 'hr.attendance', 'hr.leave', 'hr.holidays', 'hr.payroll', 'hr.payslips', 'hr.recruitment', 'hr.appraisals', 'hr.assets', 'hr.exit', 'hr.tickets', 'hr.reports', 'adv.advanced-reports', 'adv.data-export', 'adv.upi-gateway') WHERE pl.`Code` = 'PROFESSIONAL';

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    INSERT INTO `PlanFeatures` (`PlanId`, `FeatureId`, `CreatedAt`) SELECT pl.`PlanId`, f.`FeatureId`, UTC_TIMESTAMP(6) FROM `SubscriptionPlans` pl JOIN `PlatformFeatures` f ON f.`Code` IN ('academic.student-portal', 'academic.mentor-portal', 'academic.courses', 'academic.batches', 'academic.class-scheduling', 'academic.live-classes', 'academic.recordings', 'academic.course-materials', 'academic.syllabus', 'academic.student-attendance', 'academic.assessments', 'academic.quizzes', 'academic.certificates', 'academic.student-progress', 'academic.mentor-chat', 'admin.dashboard', 'admin.admissions', 'admin.enrollment-approvals', 'admin.payment-verification', 'admin.fees-payments', 'admin.invoices', 'admin.revenue-reports', 'admin.branches', 'admin.employees', 'admin.operations-portal', 'hr.dashboard', 'hr.onboarding', 'hr.attendance', 'hr.leave', 'hr.holidays', 'hr.payroll', 'hr.payslips', 'hr.recruitment', 'hr.appraisals', 'hr.assets', 'hr.exit', 'hr.tickets', 'hr.reports', 'adv.ai-career-coach', 'adv.chatbot', 'adv.analytics', 'adv.upi-gateway', 'adv.advanced-reports', 'adv.custom-branding', 'adv.data-export') WHERE pl.`Code` = 'ENTERPRISE';

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125181714_AddFeatureAccessAndPlatformRoles') THEN

    INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
    VALUES ('20261125181714_AddFeatureAccessAndPlatformRoles', '8.0.18');

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

COMMIT;

