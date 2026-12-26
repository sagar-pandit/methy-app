-- Sample restaurants and menus for local development and tests.
-- Safe to run again: it inserts only the rows that are missing.
-- No GO lines, so that the integration tests can run it as one batch.
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;

BEGIN TRANSACTION;

DECLARE @restaurants TABLE (
    Number int PRIMARY KEY, Name nvarchar(100), Cuisine nvarchar(50), AddressLine nvarchar(200),
    City nvarchar(100), Pincode char(6), Hours varchar(10), Menu varchar(10), IsActive bit,
    Id AS CAST(CONCAT('10000000-0000-0000-0000-', RIGHT(CONCAT('000000000000', Number), 12)) AS uniqueidentifier));

-- The last restaurant is inactive and must never appear.
INSERT INTO @restaurants (Number, Name, Cuisine, AddressLine, City, Pincode, Hours, Menu, IsActive) VALUES
    (1, N'Spice Garden', N'South Indian', N'12 MG Road', N'Bengaluru', '560001', 'split', 'south', 1),
    (2, N'Spice Garden', N'North Indian', N'8 FC Road', N'Pune', '411004', 'day', 'north', 1),
    (3, N'Midnight Biryani House', N'Hyderabadi', N'45 Charminar Road', N'Hyderabad', '500002', 'always', 'south', 1),
    (4, N'All Day Cafe', N'Cafe', N'3 Park Street', N'Kolkata', '700016', 'always', 'cafe', 1),
    (5, N'Closed Kitchen', N'North Indian', N'19 Station Road', N'Jaipur', '302006', 'none', 'north', 1),
    (6, N'Coming Soon Diner', N'Cafe', N'7 Ashram Road', N'Ahmedabad', '380009', 'day', 'empty', 1),
    (7, N'Night Owl Noodles', N'Chinese', N'22 Linking Road', N'Mumbai', '400050', 'late', 'chinese', 1),
    (8, N'Dosa Corner', N'South Indian', N'5 Anna Salai', N'Chennai', '600002', 'day', 'south', 1),
    (9, N'Tandoor Nights', N'North Indian', N'61 Connaught Place', N'Delhi', '110001', 'late', 'north', 1),
    (10, N'Office Lunch Box', N'North Indian', N'90 Outer Ring Road', N'Bengaluru', '560103', 'weekdays', 'north', 1),
    (11, N'Banana Leaf', N'South Indian', N'14 Marine Drive', N'Kochi', '682031', 'split', 'south', 1),
    (12, N'Pizza Piazza', N'Italian', N'33 Koregaon Park', N'Pune', '411001', 'day', 'italian', 1),
    (13, N'Wok and Roll', N'Chinese', N'18 Indiranagar', N'Bengaluru', '560038', 'split', 'chinese', 1),
    (14, N'Chai Point Corner', N'Cafe', N'2 Residency Road', N'Bengaluru', '560025', 'weekdays', 'cafe', 1),
    (15, N'Punjab Da Dhaba', N'North Indian', N'77 GT Road', N'Delhi', '110006', 'day', 'north', 1),
    (16, N'Coastal Curry', N'Seafood', N'11 Beach Road', N'Chennai', '600041', 'split', 'south', 1),
    (17, N'Lucknow Kebab Room', N'Mughlai', N'9 Hazratganj', N'Lucknow', '226001', 'late', 'north', 1),
    (18, N'Green Bowl', N'Healthy', N'4 Jubilee Hills', N'Hyderabad', '500033', 'day', 'cafe', 1),
    (19, N'Roma Trattoria', N'Italian', N'26 Colaba Causeway', N'Mumbai', '400005', 'split', 'italian', 1),
    (20, N'Dragon Bowl', N'Chinese', N'55 Salt Lake', N'Kolkata', '700091', 'day', 'chinese', 1),
    (21, N'Udupi Palace', N'South Indian', N'38 Jayanagar', N'Bengaluru', '560041', 'day', 'south', 1),
    (22, N'Rajasthani Rasoi', N'Rajasthani', N'6 MI Road', N'Jaipur', '302001', 'split', 'north', 1),
    (23, N'Bombay Bites', N'Street Food', N'101 Juhu Tara Road', N'Mumbai', '400049', 'always', 'cafe', 1),
    (24, N'Gujarati Thali House', N'Gujarati', N'15 CG Road', N'Ahmedabad', '380006', 'split', 'north', 1),
    (25, N'Kerala Kitchen', N'South Indian', N'23 Broadway', N'Kochi', '682011', 'day', 'south', 1),
    (26, N'Slice Station', N'Italian', N'47 HSR Layout', N'Bengaluru', '560102', 'late', 'italian', 1),
    (27, N'Hakka House', N'Chinese', N'29 Camp Road', N'Pune', '411040', 'day', 'chinese', 1),
    (28, N'Morning Brew', N'Cafe', N'13 Nungambakkam', N'Chennai', '600034', 'weekdays', 'cafe', 1),
    (29, N'Nizam Table', N'Hyderabadi', N'52 Banjara Hills', N'Hyderabad', '500034', 'split', 'south', 1),
    (30, N'Old Delhi Flavours', N'Mughlai', N'8 Chandni Chowk', N'Delhi', '110006', 'day', 'north', 1),
    (31, N'Sweet Tooth Studio', N'Desserts', N'21 Hill Road', N'Mumbai', '400050', 'day', 'cafe', 1),
    (32, N'Curry Leaf Express', N'South Indian', N'64 Electronic City', N'Bengaluru', '560100', 'always', 'south', 1),
    (33, N'Momo Magic', N'Tibetan', N'17 Gariahat Road', N'Kolkata', '700019', 'day', 'chinese', 1),
    (34, N'Pasta Lane', N'Italian', N'31 Boat Club Road', N'Pune', '411001', 'split', 'italian', 1),
    (35, N'Highway Rotis', N'North Indian', N'120 Ajmer Road', N'Jaipur', '302019', 'late', 'north', 1),
    (36, N'Idli Express', N'South Indian', N'10 T Nagar', N'Chennai', '600017', 'day', 'south', 1),
    (37, N'The Night Canteen', N'Street Food', N'42 Powai', N'Mumbai', '400076', 'late', 'chinese', 1),
    (38, N'Saffron Court', N'Mughlai', N'73 Civil Lines', N'Lucknow', '226001', 'day', 'north', 1),
    (39, N'Filter Coffee Club', N'Cafe', N'5 Basavanagudi', N'Bengaluru', '560004', 'split', 'cafe', 1),
    (40, N'Bamboo Basket', N'Chinese', N'36 Vashi', N'Mumbai', '400703', 'day', 'chinese', 1),
    (41, N'Paratha Junction', N'North Indian', N'28 Karol Bagh', N'Delhi', '110005', 'always', 'north', 1),
    (42, N'Malabar Treats', N'South Indian', N'19 MG Road', N'Kochi', '682016', 'day', 'south', 1),
    (43, N'Forno Rustico', N'Italian', N'84 Whitefield', N'Bengaluru', '560066', 'split', 'italian', 1),
    (44, N'Kolkata Rolls', N'Street Food', N'2 Esplanade', N'Kolkata', '700069', 'day', 'cafe', 1),
    (45, N'Hill View Cafe', N'Cafe', N'50 Law College Road', N'Pune', '411004', 'weekdays', 'cafe', 1),
    (46, N'Royal Biryani', N'Hyderabadi', N'66 Tolichowki', N'Hyderabad', '500008', 'split', 'south', 1),
    (47, N'Sardar Kitchen', N'North Indian', N'39 Navrangpura', N'Ahmedabad', '380009', 'day', 'north', 1),
    (48, N'Zen Noodle Bar', N'Chinese', N'91 Adyar', N'Chennai', '600020', 'day', 'chinese', 1),
    (49, N'Vada Pav Stop', N'Street Food', N'7 Dadar', N'Mumbai', '400014', 'split', 'cafe', 1),
    (50, N'Yellow Chilli Home', N'North Indian', N'58 Gomti Nagar', N'Lucknow', '226010', 'none', 'north', 1),
    (51, N'Shut Down Grill', N'North Indian', N'1 Old Airport Road', N'Bengaluru', '560017', 'always', 'north', 0);

-- Days count from Sunday (0). A closing time that is not later than the opening time is the next day.
DECLARE @hours TABLE (Hours varchar(10), Day int, OpensAt time(0), ClosesAt time(0));
INSERT INTO @hours (Hours, Day, OpensAt, ClosesAt)
SELECT pattern.Hours, days.Day, pattern.OpensAt, pattern.ClosesAt
FROM (VALUES
    ('always', '00:00', '00:00'),
    ('day', '09:00', '22:00'),
    ('split', '12:00', '15:00'),
    ('split', '19:00', '23:00'),
    ('late', '18:00', '02:00'),
    ('weekdays', '08:00', '20:00')
) AS pattern (Hours, OpensAt, ClosesAt)
CROSS JOIN (VALUES (0), (1), (2), (3), (4), (5), (6)) AS days (Day)
WHERE pattern.Hours <> 'weekdays' OR days.Day BETWEEN 1 AND 5;

-- The "empty" menu has no rows here.
DECLARE @items TABLE (
    Menu varchar(10), SectionNumber int, SectionName nvarchar(100), ItemNumber int, Name nvarchar(100),
    Description nvarchar(500), Price decimal(10, 2), IsVegetarian bit, IsAvailable bit, IsActive bit);
INSERT INTO @items VALUES
    ('south', 1, N'Tiffin', 1, N'Idli (2 pieces)', N'Steamed rice cakes with sambar and chutney', 60, 1, 1, 1),
    ('south', 1, N'Tiffin', 2, N'Masala Dosa', N'Crisp crepe filled with spiced potato', 120, 1, 1, 1),
    ('south', 1, N'Tiffin', 3, N'Egg Dosa', N'Dosa topped with beaten egg', 130, 0, 1, 1),
    ('south', 2, N'Rice', 4, N'Biryani (half)', N'Fragrant rice with vegetables', 160, 1, 1, 1),
    ('south', 2, N'Rice', 5, N'Biryani (full)', N'Fragrant rice with vegetables', 280, 1, 1, 1),
    ('south', 2, N'Rice', 6, N'Chicken Biryani', N'Fragrant rice with chicken', 340, 0, 1, 1),
    ('south', 2, N'Rice', 7, N'Tamarind Rice', N'No longer on the menu', 140, 1, 1, 0),
    ('south', 3, N'Drinks', 8, N'Filter Coffee', N'South Indian coffee with milk', 40, 1, 0, 1),
    ('south', 3, N'Drinks', 9, N'Buttermilk', N'', 30, 1, 1, 1),
    ('south', 4, N'Seasonal', 10, N'Mango Payasam', N'Summer only', 90, 1, 1, 0),
    ('north', 1, N'Starters', 1, N'Paneer Tikka', N'Chargrilled cottage cheese', 220, 1, 1, 1),
    ('north', 1, N'Starters', 2, N'Chicken Tikka', N'Chargrilled chicken', 260, 0, 1, 1),
    ('north', 2, N'Mains', 3, N'Dal Makhani', N'Slow cooked black lentils', 210, 1, 1, 1),
    ('north', 2, N'Mains', 4, N'Butter Chicken', N'Chicken in a tomato and butter gravy', 360, 0, 0, 1),
    ('north', 2, N'Mains', 5, N'Egg Curry', N'Boiled eggs in an onion gravy', 190, 0, 1, 1),
    ('north', 2, N'Mains', 6, N'Family Thali', N'Complete meal for four', 1250, 1, 1, 1),
    ('north', 3, N'Breads', 7, N'Butter Naan', N'', 50, 1, 1, 1),
    ('north', 3, N'Breads', 8, N'Tandoori Roti', N'', 25, 1, 1, 1),
    ('chinese', 1, N'Starters', 1, N'Vegetable Spring Rolls', N'Four crisp rolls', 150, 1, 1, 1),
    ('chinese', 1, N'Starters', 2, N'Chilli Chicken', N'Fried chicken tossed with chillies', 240, 0, 1, 1),
    ('chinese', 2, N'Noodles and Rice', 3, N'Vegetable Hakka Noodles', N'Stir fried noodles', 170, 1, 1, 1),
    ('chinese', 2, N'Noodles and Rice', 4, N'Egg Fried Rice', N'Rice fried with egg', 180, 0, 1, 1),
    ('chinese', 2, N'Noodles and Rice', 5, N'Chicken Manchurian', N'Chicken in a soy and garlic sauce', 250, 0, 0, 1),
    ('cafe', 1, N'Hot Drinks', 1, N'Masala Chai', N'Spiced milk tea', 40, 1, 1, 1),
    ('cafe', 1, N'Hot Drinks', 2, N'Cappuccino', N'', 140, 1, 1, 1),
    ('cafe', 2, N'Snacks', 3, N'Vegetable Sandwich', N'Grilled, with green chutney', 110, 1, 1, 1),
    ('cafe', 2, N'Snacks', 4, N'Bun Maska', N'Soft bun with butter', 60, 1, 1, 1),
    ('cafe', 2, N'Snacks', 5, N'Chocolate Brownie', N'Contains egg', 130, 0, 0, 1),
    ('italian', 1, N'Pizza', 1, N'Margherita', N'Tomato, mozzarella and basil', 299, 1, 1, 1),
    ('italian', 1, N'Pizza', 2, N'Farmhouse', N'Onion, capsicum, mushroom and corn', 379, 1, 1, 1),
    ('italian', 1, N'Pizza', 3, N'Chicken Pepperoni', N'Spiced chicken slices', 449, 0, 1, 1),
    ('italian', 2, N'Pasta and Desserts', 4, N'Penne Arrabbiata', N'Pasta in a spicy tomato sauce', 260, 1, 1, 1),
    ('italian', 2, N'Pasta and Desserts', 5, N'Tiramisu', N'Contains egg', 220, 0, 0, 1);

-- Each city with its other common spelling, if it has one.
DECLARE @cities TABLE (
    Number int PRIMARY KEY, Name nvarchar(100), Alternative nvarchar(100) NULL,
    Id AS CAST(CONCAT('40000000-0000-0000-0000-', RIGHT(CONCAT('000000000000', Number), 12)) AS uniqueidentifier));

INSERT INTO @cities (Number, Name, Alternative) VALUES
    (1, N'Ahmedabad', NULL), (2, N'Bengaluru', N'Bangalore'), (3, N'Chennai', N'Madras'),
    (4, N'Delhi', N'New Delhi'), (5, N'Hyderabad', NULL), (6, N'Jaipur', NULL), (7, N'Kochi', N'Cochin'),
    (8, N'Kolkata', N'Calcutta'), (9, N'Lucknow', NULL), (10, N'Mumbai', N'Bombay'), (11, N'Pune', N'Poona');

INSERT INTO Cities (Id, IsActive)
SELECT sample.Id, 1
FROM @cities AS sample
WHERE NOT EXISTS (SELECT 1 FROM CityNames AS saved WHERE saved.Name = sample.Name)
    AND NOT EXISTS (SELECT 1 FROM Cities AS saved WHERE saved.Id = sample.Id);

INSERT INTO CityNames (Name, CityId, IsPrimary)
SELECT sample.Name, sample.Id, 1
FROM @cities AS sample
WHERE NOT EXISTS (SELECT 1 FROM CityNames AS saved WHERE saved.Name = sample.Name);

INSERT INTO CityNames (Name, CityId, IsPrimary)
SELECT sample.Alternative, saved.CityId, 0
FROM @cities AS sample
JOIN CityNames AS saved ON saved.Name = sample.Name AND saved.IsPrimary = 1
WHERE sample.Alternative IS NOT NULL
    AND NOT EXISTS (SELECT 1 FROM CityNames AS taken WHERE taken.Name = sample.Alternative);

INSERT INTO Restaurants (Id, Name, Cuisine, AddressLine, CityId, Pincode, IsActive)
SELECT sample.Id, sample.Name, sample.Cuisine, sample.AddressLine, city.CityId, sample.Pincode, sample.IsActive
FROM @restaurants AS sample
JOIN CityNames AS city ON city.Name = sample.City
WHERE NOT EXISTS (SELECT 1 FROM Restaurants AS saved WHERE saved.Id = sample.Id);

INSERT INTO OpeningPeriods (RestaurantId, Day, OpensAt, ClosesAt)
SELECT restaurant.Id, hours.Day, hours.OpensAt, hours.ClosesAt
FROM @restaurants AS restaurant
JOIN @hours AS hours ON hours.Hours = restaurant.Hours
WHERE NOT EXISTS (
    SELECT 1 FROM OpeningPeriods AS saved
    WHERE saved.RestaurantId = restaurant.Id AND saved.Day = hours.Day AND saved.OpensAt = hours.OpensAt);

INSERT INTO MenuSections (Id, RestaurantId, Name, SortOrder)
SELECT sample.Id, sample.RestaurantId, sample.SectionName, sample.SectionNumber
FROM (
    SELECT DISTINCT
        CAST(CONCAT('20000000-0000-0000-0000-',
            RIGHT(CONCAT('000000000000', restaurant.Number * 100 + item.SectionNumber), 12)) AS uniqueidentifier) AS Id,
        restaurant.Id AS RestaurantId, item.SectionName, item.SectionNumber
    FROM @restaurants AS restaurant
    JOIN @items AS item ON item.Menu = restaurant.Menu
) AS sample
WHERE NOT EXISTS (SELECT 1 FROM MenuSections AS saved WHERE saved.Id = sample.Id);

INSERT INTO MenuItems
    (Id, SectionId, Name, Description, Price, IsVegetarian, IsAvailable, IsActive, SortOrder)
SELECT sample.Id, sample.SectionId, sample.Name, sample.Description, sample.Price,
    sample.IsVegetarian, sample.IsAvailable, sample.IsActive, sample.ItemNumber
FROM (
    SELECT
        CAST(CONCAT('30000000-0000-0000-0000-',
            RIGHT(CONCAT('000000000000', restaurant.Number * 100 + item.ItemNumber), 12)) AS uniqueidentifier) AS Id,
        CAST(CONCAT('20000000-0000-0000-0000-',
            RIGHT(CONCAT('000000000000', restaurant.Number * 100 + item.SectionNumber), 12)) AS uniqueidentifier) AS SectionId,
        item.Name, item.Description, item.Price, item.IsVegetarian, item.IsAvailable, item.IsActive, item.ItemNumber
    FROM @restaurants AS restaurant
    JOIN @items AS item ON item.Menu = restaurant.Menu
) AS sample
WHERE NOT EXISTS (SELECT 1 FROM MenuItems AS saved WHERE saved.Id = sample.Id);

-- The sample staff user of the Keycloak realm works at the Spice Garden in Pune.
INSERT INTO Staff (UserId, RestaurantId, Name, IsActive, Version)
SELECT '40000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000002', N'Vikram Nair', 1, 1
WHERE NOT EXISTS (SELECT 1 FROM Staff WHERE UserId = '40000000-0000-0000-0000-000000000001');

COMMIT TRANSACTION;
