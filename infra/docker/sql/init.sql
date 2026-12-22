-- Methy platform database initialization
-- The sql-init container runs this on every `docker compose up`, so it must be safe to repeat.
-- Tables will be created by Entity Framework Core migrations in later phases.

IF DB_ID(N'methy') IS NULL
    CREATE DATABASE methy;
GO

-- Future tables (Phase 2+):
-- Users, Addresses, RefreshTokens (User Service)
-- Restaurants, MenuItems, Categories (Restaurant Service)
-- Orders, OrderItems, Carts (Order Service)
-- Payments, Transactions (Payment Service)
-- Notifications, NotificationTemplates (Notification Service)
-- Deliveries, DriverLocations (Delivery Service)
