using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ASPHotelM2631.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class LinkServiceUsageToRoom : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RoomId",
                table: "ServiceUsages",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ServiceUsages_RoomId",
                table: "ServiceUsages",
                column: "RoomId");

            migrationBuilder.AddForeignKey(
                name: "FK_ServiceUsages_Rooms_RoomId",
                table: "ServiceUsages",
                column: "RoomId",
                principalTable: "Rooms",
                principalColumn: "RoomId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ServiceUsages_Rooms_RoomId",
                table: "ServiceUsages");

            migrationBuilder.DropIndex(
                name: "IX_ServiceUsages_RoomId",
                table: "ServiceUsages");

            migrationBuilder.DropColumn(
                name: "RoomId",
                table: "ServiceUsages");
        }
    }
}
