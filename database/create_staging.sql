-- One-time local setup for the migration test (run as MySQL root on this PC only).
-- Creates an empty database for a copy of the live backup and lets the app user use it.
CREATE DATABASE IF NOT EXISTS kini_staging CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci;
GRANT ALL PRIVILEGES ON kini_staging.* TO 'kini_app'@'localhost';
SELECT 'kini_staging ready' AS result;
