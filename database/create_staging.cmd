@echo off
rem One-time local setup: creates the kini_staging test database. Asks for your MySQL root password.
"C:\Program Files\MySQL\MySQL Server 8.4\bin\mysql.exe" -u root -p < "%~dp0create_staging.sql"
