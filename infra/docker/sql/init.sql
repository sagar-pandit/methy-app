-- Methi platform database initialization
-- The sql-init container runs this on every `docker compose up`, so it must be safe to repeat.
-- Tables will be created by Entity Framework Core migrations in later phases.

IF DB_ID(N'methi') IS NULL
    CREATE DATABASE methi;
GO

-- Each service has its own database and a login that can read and write its rows, not change its
-- tables (ADR-005).
IF DB_ID(N'methi_catalog') IS NULL
    CREATE DATABASE methi_catalog;
GO

-- sqlcmd fills in $(CATALOG_DB_PASSWORD) from the environment.
IF SUSER_ID(N'methi_catalog') IS NULL
    CREATE LOGIN methi_catalog WITH PASSWORD = N'$(CATALOG_DB_PASSWORD)';
ELSE
    ALTER LOGIN methi_catalog WITH PASSWORD = N'$(CATALOG_DB_PASSWORD)';
GO

USE methi_catalog;
GO

IF USER_ID(N'methi_catalog') IS NULL
    CREATE USER methi_catalog FOR LOGIN methi_catalog;
ALTER ROLE db_datareader ADD MEMBER methi_catalog;
ALTER ROLE db_datawriter ADD MEMBER methi_catalog;
GO

-- Ordering: baskets, orders and its copy of the menus.
IF DB_ID(N'methi_ordering') IS NULL
    CREATE DATABASE methi_ordering;
GO

IF SUSER_ID(N'methi_ordering') IS NULL
    CREATE LOGIN methi_ordering WITH PASSWORD = N'$(ORDERING_DB_PASSWORD)';
ELSE
    ALTER LOGIN methi_ordering WITH PASSWORD = N'$(ORDERING_DB_PASSWORD)';
GO

USE methi_ordering;
GO

IF USER_ID(N'methi_ordering') IS NULL
    CREATE USER methi_ordering FOR LOGIN methi_ordering;
ALTER ROLE db_datareader ADD MEMBER methi_ordering;
ALTER ROLE db_datawriter ADD MEMBER methi_ordering;
GO

-- Payment: payments and the mock provider's records.
IF DB_ID(N'methi_payment') IS NULL
    CREATE DATABASE methi_payment;
GO

IF SUSER_ID(N'methi_payment') IS NULL
    CREATE LOGIN methi_payment WITH PASSWORD = N'$(PAYMENT_DB_PASSWORD)';
ELSE
    ALTER LOGIN methi_payment WITH PASSWORD = N'$(PAYMENT_DB_PASSWORD)';
GO

USE methi_payment;
GO

IF USER_ID(N'methi_payment') IS NULL
    CREATE USER methi_payment FOR LOGIN methi_payment;
ALTER ROLE db_datareader ADD MEMBER methi_payment;
ALTER ROLE db_datawriter ADD MEMBER methi_payment;
GO

-- Keycloak keeps the accounts in its own database, and creates its own tables.
IF DB_ID(N'methi_keycloak') IS NULL
    CREATE DATABASE methi_keycloak;
GO

-- Keycloak requires this, so that readers do not block writers.
IF EXISTS (SELECT 1 FROM sys.databases WHERE name = N'methi_keycloak' AND is_read_committed_snapshot_on = 0)
    ALTER DATABASE methi_keycloak SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;
GO

IF SUSER_ID(N'methi_keycloak') IS NULL
    CREATE LOGIN methi_keycloak WITH PASSWORD = N'$(KEYCLOAK_DB_PASSWORD)';
ELSE
    ALTER LOGIN methi_keycloak WITH PASSWORD = N'$(KEYCLOAK_DB_PASSWORD)';
GO

USE methi_keycloak;
GO

IF USER_ID(N'methi_keycloak') IS NULL
    CREATE USER methi_keycloak FOR LOGIN methi_keycloak;
ALTER ROLE db_owner ADD MEMBER methi_keycloak;
GO

-- Future databases:
-- Notification Service: notifications and templates
-- Delivery Service: drivers, assignments and locations
