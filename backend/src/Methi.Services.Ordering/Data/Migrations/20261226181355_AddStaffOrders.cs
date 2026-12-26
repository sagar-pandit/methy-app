using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Methi.Services.Ordering.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddStaffOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AcceptedAt",
                table: "Orders",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReachedRestaurantAt",
                table: "Orders",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReadyAt",
                table: "Orders",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "StaffCopy",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    RestaurantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffCopy", x => x.UserId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_RestaurantId_Status_ReachedRestaurantAt",
                table: "Orders",
                columns: new[] { "RestaurantId", "Status", "ReachedRestaurantAt" });

            // Orders already with a restaurant, or that waited there in vain (research.md, R9).
            migrationBuilder.Sql(
                """
                UPDATE Orders SET ReachedRestaurantAt = PlacedAt
                WHERE Status = 'AwaitingRestaurant' OR CancellationReason = 'RestaurantDidNotRespond';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StaffCopy");

            migrationBuilder.DropIndex(
                name: "IX_Orders_RestaurantId_Status_ReachedRestaurantAt",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "AcceptedAt",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "ReachedRestaurantAt",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "ReadyAt",
                table: "Orders");
        }
    }
}
