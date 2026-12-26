using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Methi.Services.Catalog.Data.Migrations
{
    /// <inheritdoc />
    public partial class ManageRestaurants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MenuSections_RestaurantId",
                table: "MenuSections");

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "MenuSections",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "Cities",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Restaurants_CityId_Name_AddressLine",
                table: "Restaurants",
                columns: new[] { "CityId", "Name", "AddressLine" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MenuSections_RestaurantId_Name",
                table: "MenuSections",
                columns: new[] { "RestaurantId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MenuItems_SectionId_Name",
                table: "MenuItems",
                columns: new[] { "SectionId", "Name" },
                unique: true,
                filter: "[IsActive] = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Restaurants_CityId_Name_AddressLine",
                table: "Restaurants");

            migrationBuilder.DropIndex(
                name: "IX_MenuSections_RestaurantId_Name",
                table: "MenuSections");

            migrationBuilder.DropIndex(
                name: "IX_MenuItems_SectionId_Name",
                table: "MenuItems");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "MenuSections");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "Cities");

            migrationBuilder.CreateIndex(
                name: "IX_MenuSections_RestaurantId",
                table: "MenuSections",
                column: "RestaurantId");
        }
    }
}
