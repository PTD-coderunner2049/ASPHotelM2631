namespace ASPHotelM2631.Application.Rooms;

public enum DetailStatus { Ok, NotFound, Invalid }

public sealed record DetailResult<T>(DetailStatus Status, T? Data = default, string? Error = null);

public sealed class RoomDetailService(IRoomTypeQueries types) : IRoomDetailService
{
    public async Task<DetailResult<RoomTypeDetailDto>> GetRoomTypeAsync(int id, RoomTypeDetailRequest r)
    {
        // F421-F423: dùng StayRules để kiểm tra ngày và số khách trước khi tìm RoomType.
        // Loại phòng ngừng bán sẽ trả NotFound, không đưa chi tiết nội bộ ra API public.
        var error = StayRules.Validate(r.CheckIn, r.CheckOut, r.Guests, out var nights);
        if (error is not null) return new(DetailStatus.Invalid, Error: error);

        var t = await types.GetActiveAsync(id);
        if (t is null) return new(DetailStatus.NotFound);

        AvailabilityDto? availability = null;
        // Nếu có đủ hai ngày, query dùng RoomAvailability như bước giữ chỗ để đếm
        // số phòng còn lại theo từng đêm; giá dự kiến = BasePrice * số đêm.
        if (r.CheckIn is { } checkIn && r.CheckOut is { } checkOut)
        {
            var left = await types.CountAvailableAsync(id, checkIn, checkOut);
            availability = new AvailabilityDto(
                checkIn, checkOut, nights,
                TotalPrice: t.BasePrice * nights,
                AvailableRooms: left,
                CanAccommodate: r.Guests is null || r.Guests <= t.MaxGuests);
        }

        var amenities = (t.Amenities ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return new(DetailStatus.Ok, new RoomTypeDetailDto(
            t.Id, t.Name, t.Description, amenities, t.ImageUrl, t.MaxGuests, t.BasePrice, availability));
    }
}
