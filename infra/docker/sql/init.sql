-- Methy platform database initialization
-- The sql-init container runs this on every `docker compose up`, so it must be safe to repeat.
-- Tables will be created by Entity Framework Core migrations in later phases.

IF DB_ID(N'methy') IS NULL
    CREATE DATABASE methy;
GO

-- Each service has its own database and a login that can read and write its rows, not change its
-- tables (ADR-005).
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
ALTER ROLE db_datawriter ADD MEMBER methy_catalog;
GO

-- Ordering: baskets, orders and its copy of the menus.
IF DB_ID(N'methy_ordering') IS NULL
    CREATE DATABASE methy_ordering;
GO

IF SUSER_ID(N'methy_ordering') IS NULL
    CREATE LOGIN methy_ordering WITH PASSWORD = N'$(ORDERING_DB_PASSWORD)';
ELSE
    ALTER LOGIN methy_ordering WITH PASSWORD = N'$(ORDERING_DB_PASSWORD)';
GO

USE methy_ordering;
GO

IF USER_ID(N'methy_ordering') IS NULL
    CREATE USER methy_ordering FOR LOGIN methy_ordering;
ALTER ROLE db_datareader ADD MEMBER methy_ordering;
ALTER ROLE db_datawriter ADD MEMBER methy_ordering;
GO

-- Payment: payments and the mock provider's records.
IF DB_ID(N'methy_payment') IS NULL
    CREATE DATABASE methy_payment;
GO

IF SUSER_ID(N'methy_payment') IS NULL
    CREATE LOGIN methy_payment WITH PASSWORD = N'$(PAYMENT_DB_PASSWORD)';
ELSE
    ALTER LOGIN methy_payment WITH PASSWORD = N'$(PAYMENT_DB_PASSWORD)';
GO

USE methy_payment;
GO

IF USER_ID(N'methy_payment') IS NULL
    CREATE USER methy_payment FOR LOGIN methy_payment;
ALTER ROLE db_datareader ADD MEMBER methy_payment;
ALTER ROLE db_datawriter ADD MEMBER methy_payment;
GO

-- Keycloak keeps the accounts in its own database, and creates its own tables.
IF DB_ID(N'methy_keycloak') IS NULL
    CREATE DATABASE methy_keycloak;
GO

-- Keycloak requires this, so that readers do not block writers.
IF EXISTS (SELECT 1 FROM sys.databases WHERE name = N'methy_keycloak' AND is_read_committed_snapshot_on = 0)
    ALTER DATABASE methy_keycloak SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;
GO

IF SUSER_ID(N'methy_keycloak') IS NULL
    CREATE LOGIN methy_keycloak WITH PASSWORD = N'$(KEYCLOAK_DB_PASSWORD)';
ELSE
    ALTER LOGIN methy_keycloak WITH PASSWORD = N'$(KEYCLOAK_DB_PASSWORD)';
GO

USE methy_keycloak;
GO

IF USER_ID(N'methy_keycloak') IS NULL
    CREATE USER methy_keycloak FOR LOGIN methy_keycloak;
ALTER ROLE db_owner ADD MEMBER methy_keycloak;
GO

-- Future databases:
-- Notification Service: notifications and templates
-- Delivery Service: drivers, assignments and locations
