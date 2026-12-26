using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Methi.Services.Ordering.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCityAliases : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CityAliases",
                table: "CopiedRestaurants",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CityAliases",
                table: "CopiedRestaurants");
        }
    }
}
