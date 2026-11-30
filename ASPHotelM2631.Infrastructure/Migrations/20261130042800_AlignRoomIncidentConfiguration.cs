using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ASPHotelM2631.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AlignRoomIncidentConfiguration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RoomIncidents_RoomId_CreatedAt",
                table: "RoomIncidents");

            migrationBuilder.AlterColumn<string>(
                name: "Resolution",
                table: "RoomIncidents",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(2000)",
                oldMaxLength: 2000,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "RoomIncidents",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(2000)",
                oldMaxLength: 2000);

            migrationBuilder.CreateIndex(
                name: "IX_RoomIncidents_RoomId_ResolvedAt",
                table: "RoomIncidents",
                columns: new[] { "RoomId", "ResolvedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RoomIncidents_RoomId_ResolvedAt",
                table: "RoomIncidents");

            migrationBuilder.AlterColumn<string>(
                name: "Resolution",
                table: "RoomIncidents",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(500)",
                oldMaxLength: 500,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "RoomIncidents",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(500)",
                oldMaxLength: 500);

            migrationBuilder.CreateIndex(
                name: "IX_RoomIncidents_RoomId_CreatedAt",
                table: "RoomIncidents",
                columns: new[] { "RoomId", "CreatedAt" });
        }
    }
}
