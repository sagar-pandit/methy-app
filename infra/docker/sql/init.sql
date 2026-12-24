-- Methy platform database initialization
-- The sql-init container runs this on every `docker compose up`, so it must be safe to repeat.
-- Tables will be created by Entity Framework Core migrations in later phases.

IF DB_ID(N'methy') IS NULL
    CREATE DATABASE methy;
GO

-- Catalog has its own database and a login that can only read it (ADR-005).
IF DB_ID(N'methy_catalog') IS NULL
    CREATE DATABASE methy_catalog;
GO

-- sqlcmd fills in $(CATALOG_DB_PASSWORD) from the environment.
IF SUSER_ID(N'methy_catalog') IS NULL
    CREATE LOGIN methy_catalog WITH PASSWORD = N'$(CATALOG_DB_PASSWORD)';
ELSE
    ALTER LOGIN methy_catalog WITH PASSWORD = N'$(CATALOG_DB_PASSWORD)';
GO

USE methy_catalog;
GO

IF USER_ID(N'methy_catalog') IS NULL
    CREATE USER methy_catalog FOR LOGIN methy_catalog;
ALTER ROLE db_datareader ADD MEMBER methy_catalog;
GO

-- Future tables (Phase 2+):
-- Orders, OrderItems, Carts (Ordering Service)
-- Payments, Transactions (Payment Service)
-- Notifications, NotificationTemplates (Notification Service)
-- Deliveries, DriverLocations (Delivery Service)
