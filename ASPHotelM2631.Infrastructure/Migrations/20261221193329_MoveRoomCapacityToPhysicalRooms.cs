using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ASPHotelM2631.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MoveRoomCapacityToPhysicalRooms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MaxGuests",
                table: "Rooms",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql(@"
                UPDATE Rooms
                SET MaxGuests = RoomTypes.MaxGuests
                FROM Rooms
                INNER JOIN RoomTypes ON Rooms.RoomTypeId = RoomTypes.RoomTypeId;");

            migrationBuilder.DropColumn(
                name: "MaxGuests",
                table: "RoomTypes");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MaxGuests",
                table: "RoomTypes",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql(@"
                UPDATE RoomTypes
                SET MaxGuests = COALESCE((
                    SELECT MAX(Rooms.MaxGuests)
                    FROM Rooms
                    WHERE Rooms.RoomTypeId = RoomTypes.RoomTypeId
                ), 1);");

            migrationBuilder.DropColumn(
                name: "MaxGuests",
                table: "Rooms");
        }
    }
}
