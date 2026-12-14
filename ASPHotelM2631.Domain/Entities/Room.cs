namespace ASPHotelM2631.Domain.Entities;

public enum RoomStatus { Available, Maintenance, Occupied, Dirty, Cleaning }

public class Room
{
    public int Id { get; set; }
    public string RoomNumber { get; set; } = "";
    public int Floor { get; set; }
    public int RoomTypeId { get; set; }
    public RoomType RoomType { get; set; } = null!;
    public RoomStatus Status { get; set; } = RoomStatus.Available;
    // Mốc xử lý buồng phòng gần nhất: lúc Available là ngày hoàn tất dọn (hoặc ngày
    // worker khởi tạo dữ liệu cũ). Worker dùng mốc đó để tính 3 ngày trống và tránh
    // đánh dấu chuẩn bị booking online lặp lại trong cùng một ngày.
    public DateOnly? PreparationMarkedForDate { get; set; }
    public bool IsActive { get; set; } = true;
}
