using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Methi.Services.Catalog.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCities : Migration
    {
        // One city for each name, however it was typed. Then the other common spellings of the cities found.
        private const string MoveNamesIntoCities =
            """
            DECLARE @found TABLE (Name nvarchar(100), Id uniqueidentifier DEFAULT NEWID());

            -- The binary order prefers "Pune" to "pune".
            INSERT INTO @found (Name)
            SELECT MIN(LTRIM(RTRIM(City)) COLLATE Latin1_General_BIN2)
            FROM Restaurants
            GROUP BY LTRIM(RTRIM(City));

            INSERT INTO Cities (Id, IsActive) SELECT Id, 1 FROM @found;
            INSERT INTO CityNames (Name, CityId, IsPrimary) SELECT Name, Id, 1 FROM @found;

            INSERT INTO CityNames (Name, CityId, IsPrimary)
            SELECT spelling.Alternative, city.CityId, 0
            FROM (VALUES
                (N'Bengaluru', N'Bangalore'), (N'Mumbai', N'Bombay'), (N'Kolkata', N'Calcutta'),
                (N'Chennai', N'Madras'), (N'Kochi', N'Cochin'), (N'Pune', N'Poona'), (N'Delhi', N'New Delhi')
            ) AS spelling (Name, Alternative)
            JOIN CityNames AS city ON city.Name = spelling.Name
            WHERE NOT EXISTS (SELECT 1 FROM CityNames AS taken WHERE taken.Name = spelling.Alternative);

            UPDATE restaurant SET CityId = city.CityId
            FROM Restaurants AS restaurant
            JOIN CityNames AS city ON city.Name = LTRIM(RTRIM(restaurant.City));
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Cities",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cities", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CityNames",
                columns: table => new
                {
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CityNames", x => x.Name);
                    table.ForeignKey(
                        name: "FK_CityNames_Cities_CityId",
                        column: x => x.CityId,
                        principalTable: "Cities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Nullable until every restaurant has been given its city.
            migrationBuilder.AddColumn<Guid>(
                name: "CityId",
                table: "Restaurants",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.Sql(MoveNamesIntoCities);

            migrationBuilder.AlterColumn<Guid>(
                name: "CityId",
                table: "Restaurants",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.DropColumn(
                name: "City",
                table: "Restaurants");

            migrationBuilder.CreateIndex(
                name: "IX_Restaurants_CityId_IsActive_Name",
                table: "Restaurants",
                columns: new[] { "CityId", "IsActive", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_CityNames_CityId",
                table: "CityNames",
                column: "CityId");

            migrationBuilder.CreateIndex(
                name: "IX_CityNames_CityId_Primary",
                table: "CityNames",
                column: "CityId",
                unique: true,
                filter: "[IsPrimary] = 1");

            migrationBuilder.AddForeignKey(
                name: "FK_Restaurants_Cities_CityId",
                table: "Restaurants",
                column: "CityId",
                principalTable: "Cities",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "City",
                table: "Restaurants",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql(
                """
                UPDATE restaurant SET City = city.Name
                FROM Restaurants AS restaurant
                JOIN CityNames AS city ON city.CityId = restaurant.CityId AND city.IsPrimary = 1
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_Restaurants_Cities_CityId",
                table: "Restaurants");

            migrationBuilder.DropTable(
                name: "CityNames");

            migrationBuilder.DropTable(
                name: "Cities");

            migrationBuilder.DropIndex(
                name: "IX_Restaurants_CityId_IsActive_Name",
                table: "Restaurants");

            migrationBuilder.DropColumn(
                name: "CityId",
                table: "Restaurants");
        }
    }
}
