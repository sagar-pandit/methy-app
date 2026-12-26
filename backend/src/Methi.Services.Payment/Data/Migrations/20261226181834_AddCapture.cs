using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Methi.Services.Payment.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCapture : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CaptureAttempted",
                table: "Payments",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "CaptureRefused",
                table: "Payments",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "CaptureRequested",
                table: "Payments",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CaptureAttempted",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "CaptureRefused",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "CaptureRequested",
                table: "Payments");
        }
    }
}
