START TRANSACTION;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    ALTER TABLE `Subscriptions` ADD `BillingCycle` varchar(20) CHARACTER SET utf8mb4 NOT NULL DEFAULT 'Monthly';

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    ALTER TABLE `Subscriptions` ADD `CancelReason` varchar(500) CHARACTER SET utf8mb4 NULL;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    ALTER TABLE `Subscriptions` ADD `CancelledAt` datetime(6) NULL;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    ALTER TABLE `Subscriptions` ADD `ConcurrencyStamp` varchar(32) CHARACTER SET utf8mb4 NOT NULL DEFAULT '';

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    ALTER TABLE `Subscriptions` ADD `CreatedAt` datetime(6) NOT NULL DEFAULT '0001-01-01 00:00:00';

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    ALTER TABLE `Subscriptions` ADD `Currency` varchar(3) CHARACTER SET utf8mb4 NOT NULL DEFAULT 'INR';

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    ALTER TABLE `Subscriptions` ADD `GraceEndsAt` datetime(6) NULL;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    ALTER TABLE `Subscriptions` ADD `PlanId` int NULL;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    ALTER TABLE `Subscriptions` ADD `ScheduledChangeAt` datetime(6) NULL;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    ALTER TABLE `Subscriptions` ADD `ScheduledPlanId` int NULL;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    ALTER TABLE `Subscriptions` ADD `Status` varchar(30) CHARACTER SET utf8mb4 NOT NULL DEFAULT 'Active';

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    ALTER TABLE `Subscriptions` ADD `UpdatedAt` datetime(6) NOT NULL DEFAULT '0001-01-01 00:00:00';

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    ALTER TABLE `Organizations` ADD `SubscriptionPolicy` varchar(20) CHARACTER SET utf8mb4 NOT NULL DEFAULT 'Enforced';

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE TABLE `PlatformPaymentSettings` (
        `Id` int NOT NULL,
        `OwnerName` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
        `BusinessName` varchar(200) CHARACTER SET utf8mb4 NOT NULL,
        `BusinessAddress` varchar(500) CHARACTER SET utf8mb4 NULL,
        `GstNumber` varchar(20) CHARACTER SET utf8mb4 NULL,
        `UpiId` varchar(150) CHARACTER SET utf8mb4 NULL,
        `QrCodePath` varchar(500) CHARACTER SET utf8mb4 NULL,
        `BankName` varchar(150) CHARACTER SET utf8mb4 NULL,
        `AccountHolderName` varchar(150) CHARACTER SET utf8mb4 NULL,
        `AccountNumberProtected` varchar(1000) CHARACTER SET utf8mb4 NULL,
        `AccountNumberLast4` varchar(4) CHARACTER SET utf8mb4 NULL,
        `Ifsc` varchar(11) CHARACTER SET utf8mb4 NULL,
        `ShowBankDetails` tinyint(1) NOT NULL,
        `Instructions` varchar(2000) CHARACTER SET utf8mb4 NULL,
        `Currency` varchar(3) CHARACTER SET utf8mb4 NOT NULL,
        `InvoicePrefix` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
        `NextInvoiceSequence` int NOT NULL,
        `TaxEnabled` tinyint(1) NOT NULL,
        `TaxLabel` varchar(30) CHARACTER SET utf8mb4 NULL,
        `TaxPercent` decimal(5,2) NOT NULL,
        `UpdatedBy` int NULL,
        `UpdatedAt` datetime(6) NOT NULL,
        `ConcurrencyStamp` varchar(32) CHARACTER SET utf8mb4 NOT NULL,
        CONSTRAINT `PK_PlatformPaymentSettings` PRIMARY KEY (`Id`)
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
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE TABLE `SubscriptionHistory` (
        `Id` bigint NOT NULL AUTO_INCREMENT,
        `SubscriptionId` int NOT NULL,
        `OrganizationId` int NOT NULL,
        `Action` varchar(40) CHARACTER SET utf8mb4 NOT NULL,
        `FromStatus` varchar(30) CHARACTER SET utf8mb4 NULL,
        `ToStatus` varchar(30) CHARACTER SET utf8mb4 NULL,
        `FromPlanId` int NULL,
        `ToPlanId` int NULL,
        `PeriodStart` datetime(6) NULL,
        `PeriodEnd` datetime(6) NULL,
        `OrderId` int NULL,
        `ActorType` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
        `ActorId` int NULL,
        `Notes` varchar(1000) CHARACTER SET utf8mb4 NULL,
        `CreatedAt` datetime(6) NOT NULL,
        CONSTRAINT `PK_SubscriptionHistory` PRIMARY KEY (`Id`),
        CONSTRAINT `FK_SubscriptionHistory_Subscriptions_SubscriptionId` FOREIGN KEY (`SubscriptionId`) REFERENCES `Subscriptions` (`SubscriptionId`) ON DELETE RESTRICT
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
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE TABLE `SubscriptionNotifications` (
        `Id` bigint NOT NULL AUTO_INCREMENT,
        `SubscriptionId` int NOT NULL,
        `Kind` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
        `PeriodEnd` datetime(6) NOT NULL,
        `Channel` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
        `SentAt` datetime(6) NOT NULL,
        CONSTRAINT `PK_SubscriptionNotifications` PRIMARY KEY (`Id`),
        CONSTRAINT `FK_SubscriptionNotifications_Subscriptions_SubscriptionId` FOREIGN KEY (`SubscriptionId`) REFERENCES `Subscriptions` (`SubscriptionId`) ON DELETE RESTRICT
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
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE TABLE `SubscriptionPlans` (
        `PlanId` int NOT NULL AUTO_INCREMENT,
        `Code` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
        `Name` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
        `Description` varchar(1000) CHARACTER SET utf8mb4 NULL,
        `Currency` varchar(3) CHARACTER SET utf8mb4 NOT NULL,
        `MonthlyPrice` decimal(18,2) NOT NULL,
        `AnnualPrice` decimal(18,2) NOT NULL,
        `DiscountPercent` decimal(5,2) NOT NULL,
        `TrialDays` int NOT NULL,
        `GraceDays` int NOT NULL,
        `MaxStudents` int NULL,
        `MaxMentors` int NULL,
        `MaxEmployees` int NULL,
        `MaxBranches` int NULL,
        `MaxCourses` int NULL,
        `MaxBatches` int NULL,
        `MaxStorageMb` int NULL,
        `FeaturesJson` varchar(4000) CHARACTER SET utf8mb4 NULL,
        `Status` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
        `SortOrder` int NOT NULL,
        `CreatedAt` datetime(6) NOT NULL,
        `UpdatedAt` datetime(6) NOT NULL,
        `ConcurrencyStamp` varchar(32) CHARACTER SET utf8mb4 NOT NULL,
        CONSTRAINT `PK_SubscriptionPlans` PRIMARY KEY (`PlanId`)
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
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE TABLE `SubscriptionOrders` (
        `OrderId` int NOT NULL AUTO_INCREMENT,
        `OrderNumber` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
        `OrganizationId` int NOT NULL,
        `SubscriptionId` int NULL,
        `PlanId` int NOT NULL,
        `Kind` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
        `BillingCycle` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
        `PeriodMonths` int NOT NULL,
        `PlanCode` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
        `PlanName` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
        `BaseAmount` decimal(18,2) NOT NULL,
        `DiscountAmount` decimal(18,2) NOT NULL,
        `TaxLabel` varchar(30) CHARACTER SET utf8mb4 NULL,
        `TaxPercent` decimal(5,2) NOT NULL,
        `TaxAmount` decimal(18,2) NOT NULL,
        `TotalAmount` decimal(18,2) NOT NULL,
        `Currency` varchar(3) CHARACTER SET utf8mb4 NOT NULL,
        `CreditDays` int NOT NULL,
        `Status` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
        `ExpiresAt` datetime(6) NOT NULL,
        `AccessKeyHash` varchar(64) CHARACTER SET utf8mb4 NULL,
        `IdempotencyKeyHash` varchar(64) CHARACTER SET utf8mb4 NULL,
        `CreatedBySuperAdminId` int NULL,
        `CreatedAt` datetime(6) NOT NULL,
        `UpdatedAt` datetime(6) NOT NULL,
        `ConcurrencyStamp` varchar(32) CHARACTER SET utf8mb4 NOT NULL,
        CONSTRAINT `PK_SubscriptionOrders` PRIMARY KEY (`OrderId`),
        CONSTRAINT `FK_SubscriptionOrders_Organizations_OrganizationId` FOREIGN KEY (`OrganizationId`) REFERENCES `Organizations` (`OrganizationId`) ON DELETE RESTRICT,
        CONSTRAINT `FK_SubscriptionOrders_SubscriptionPlans_PlanId` FOREIGN KEY (`PlanId`) REFERENCES `SubscriptionPlans` (`PlanId`) ON DELETE RESTRICT,
        CONSTRAINT `FK_SubscriptionOrders_Subscriptions_SubscriptionId` FOREIGN KEY (`SubscriptionId`) REFERENCES `Subscriptions` (`SubscriptionId`) ON DELETE RESTRICT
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
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE TABLE `SubscriptionPayments` (
        `PaymentId` int NOT NULL AUTO_INCREMENT,
        `OrderId` int NOT NULL,
        `OrganizationId` int NOT NULL,
        `Utr` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
        `Amount` decimal(18,2) NOT NULL,
        `PaidOn` datetime(6) NOT NULL,
        `ProofPath` varchar(500) CHARACTER SET utf8mb4 NOT NULL,
        `ProofContentType` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
        `ProofSizeBytes` bigint NOT NULL,
        `ProofSha256` varchar(64) CHARACTER SET utf8mb4 NOT NULL,
        `Status` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
        `RejectionReason` varchar(500) CHARACTER SET utf8mb4 NULL,
        `VerifiedBy` int NULL,
        `VerifiedAt` datetime(6) NULL,
        `SubmittedAt` datetime(6) NOT NULL,
        `ActiveUtrKey` varchar(30) CHARACTER SET utf8mb4 NULL,
        `VerifiedOrderKey` int NULL,
        `UpdatedAt` datetime(6) NOT NULL,
        `ConcurrencyStamp` varchar(32) CHARACTER SET utf8mb4 NOT NULL,
        CONSTRAINT `PK_SubscriptionPayments` PRIMARY KEY (`PaymentId`),
        CONSTRAINT `FK_SubscriptionPayments_Organizations_OrganizationId` FOREIGN KEY (`OrganizationId`) REFERENCES `Organizations` (`OrganizationId`) ON DELETE RESTRICT,
        CONSTRAINT `FK_SubscriptionPayments_SubscriptionOrders_OrderId` FOREIGN KEY (`OrderId`) REFERENCES `SubscriptionOrders` (`OrderId`) ON DELETE RESTRICT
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
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE TABLE `SubscriptionInvoices` (
        `InvoiceId` int NOT NULL AUTO_INCREMENT,
        `InvoiceNumber` varchar(40) CHARACTER SET utf8mb4 NOT NULL,
        `OrganizationId` int NOT NULL,
        `OrderId` int NOT NULL,
        `PaymentId` int NULL,
        `SellerName` varchar(200) CHARACTER SET utf8mb4 NOT NULL,
        `SellerAddress` varchar(500) CHARACTER SET utf8mb4 NULL,
        `SellerGstNumber` varchar(20) CHARACTER SET utf8mb4 NULL,
        `BuyerName` varchar(200) CHARACTER SET utf8mb4 NOT NULL,
        `BuyerCode` varchar(30) CHARACTER SET utf8mb4 NULL,
        `BuyerAddress` varchar(700) CHARACTER SET utf8mb4 NULL,
        `BuyerGstNumber` varchar(20) CHARACTER SET utf8mb4 NULL,
        `BuyerEmail` varchar(256) CHARACTER SET utf8mb4 NULL,
        `PlanName` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
        `BillingCycle` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
        `PeriodStart` datetime(6) NOT NULL,
        `PeriodEnd` datetime(6) NOT NULL,
        `BaseAmount` decimal(18,2) NOT NULL,
        `DiscountAmount` decimal(18,2) NOT NULL,
        `TaxLabel` varchar(30) CHARACTER SET utf8mb4 NULL,
        `TaxPercent` decimal(5,2) NOT NULL,
        `TaxAmount` decimal(18,2) NOT NULL,
        `TotalAmount` decimal(18,2) NOT NULL,
        `Currency` varchar(3) CHARACTER SET utf8mb4 NOT NULL,
        `PaymentReference` varchar(30) CHARACTER SET utf8mb4 NULL,
        `Status` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
        `IssuedAt` datetime(6) NOT NULL,
        `EmailedAt` datetime(6) NULL,
        CONSTRAINT `PK_SubscriptionInvoices` PRIMARY KEY (`InvoiceId`),
        CONSTRAINT `FK_SubscriptionInvoices_Organizations_OrganizationId` FOREIGN KEY (`OrganizationId`) REFERENCES `Organizations` (`OrganizationId`) ON DELETE RESTRICT,
        CONSTRAINT `FK_SubscriptionInvoices_SubscriptionOrders_OrderId` FOREIGN KEY (`OrderId`) REFERENCES `SubscriptionOrders` (`OrderId`) ON DELETE RESTRICT,
        CONSTRAINT `FK_SubscriptionInvoices_SubscriptionPayments_PaymentId` FOREIGN KEY (`PaymentId`) REFERENCES `SubscriptionPayments` (`PaymentId`) ON DELETE RESTRICT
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
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE INDEX `IX_Subscriptions_ExpiryDate` ON `Subscriptions` (`ExpiryDate`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE INDEX `IX_Subscriptions_OrganizationId_Status` ON `Subscriptions` (`OrganizationId`, `Status`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE INDEX `IX_Subscriptions_PlanId` ON `Subscriptions` (`PlanId`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE INDEX `IX_Subscriptions_ScheduledPlanId` ON `Subscriptions` (`ScheduledPlanId`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE INDEX `IX_SubscriptionHistory_OrganizationId_CreatedAt` ON `SubscriptionHistory` (`OrganizationId`, `CreatedAt`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE INDEX `IX_SubscriptionHistory_SubscriptionId_CreatedAt` ON `SubscriptionHistory` (`SubscriptionId`, `CreatedAt`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE UNIQUE INDEX `IX_SubscriptionInvoices_InvoiceNumber` ON `SubscriptionInvoices` (`InvoiceNumber`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE INDEX `IX_SubscriptionInvoices_IssuedAt` ON `SubscriptionInvoices` (`IssuedAt`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE UNIQUE INDEX `IX_SubscriptionInvoices_OrderId` ON `SubscriptionInvoices` (`OrderId`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE INDEX `IX_SubscriptionInvoices_OrganizationId_IssuedAt` ON `SubscriptionInvoices` (`OrganizationId`, `IssuedAt`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE INDEX `IX_SubscriptionInvoices_PaymentId` ON `SubscriptionInvoices` (`PaymentId`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE UNIQUE INDEX `IX_SubscriptionNotifications_SubscriptionId_Kind_PeriodEnd_Chan~` ON `SubscriptionNotifications` (`SubscriptionId`, `Kind`, `PeriodEnd`, `Channel`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE INDEX `IX_SubscriptionOrders_AccessKeyHash` ON `SubscriptionOrders` (`AccessKeyHash`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE UNIQUE INDEX `IX_SubscriptionOrders_OrderNumber` ON `SubscriptionOrders` (`OrderNumber`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE UNIQUE INDEX `IX_SubscriptionOrders_OrganizationId_IdempotencyKeyHash` ON `SubscriptionOrders` (`OrganizationId`, `IdempotencyKeyHash`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE INDEX `IX_SubscriptionOrders_OrganizationId_Status` ON `SubscriptionOrders` (`OrganizationId`, `Status`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE INDEX `IX_SubscriptionOrders_PlanId` ON `SubscriptionOrders` (`PlanId`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE INDEX `IX_SubscriptionOrders_SubscriptionId` ON `SubscriptionOrders` (`SubscriptionId`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE UNIQUE INDEX `IX_SubscriptionPayments_ActiveUtrKey` ON `SubscriptionPayments` (`ActiveUtrKey`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE INDEX `IX_SubscriptionPayments_OrderId` ON `SubscriptionPayments` (`OrderId`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE INDEX `IX_SubscriptionPayments_OrganizationId` ON `SubscriptionPayments` (`OrganizationId`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE INDEX `IX_SubscriptionPayments_Status_SubmittedAt` ON `SubscriptionPayments` (`Status`, `SubmittedAt`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE INDEX `IX_SubscriptionPayments_Utr` ON `SubscriptionPayments` (`Utr`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE UNIQUE INDEX `IX_SubscriptionPayments_VerifiedOrderKey` ON `SubscriptionPayments` (`VerifiedOrderKey`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE UNIQUE INDEX `IX_SubscriptionPlans_Code` ON `SubscriptionPlans` (`Code`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    CREATE INDEX `IX_SubscriptionPlans_Status` ON `SubscriptionPlans` (`Status`);

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    ALTER TABLE `Subscriptions` ADD CONSTRAINT `FK_Subscriptions_SubscriptionPlans_PlanId` FOREIGN KEY (`PlanId`) REFERENCES `SubscriptionPlans` (`PlanId`) ON DELETE RESTRICT;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    ALTER TABLE `Subscriptions` ADD CONSTRAINT `FK_Subscriptions_SubscriptionPlans_ScheduledPlanId` FOREIGN KEY (`ScheduledPlanId`) REFERENCES `SubscriptionPlans` (`PlanId`) ON DELETE RESTRICT;

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    UPDATE `Organizations` SET `SubscriptionPolicy` = 'Legacy';

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

DROP PROCEDURE IF EXISTS MigrationsScript;
DELIMITER //
CREATE PROCEDURE MigrationsScript()
BEGIN
    IF NOT EXISTS(SELECT 1 FROM `__EFMigrationsHistory` WHERE `MigrationId` = '20261125015207_AddPlatformSubscriptionBilling') THEN

    INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
    VALUES ('20261125015207_AddPlatformSubscriptionBilling', '8.0.18');

    END IF;
END //
DELIMITER ;
CALL MigrationsScript();
DROP PROCEDURE MigrationsScript;

COMMIT;

