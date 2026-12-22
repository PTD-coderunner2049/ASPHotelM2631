namespace ASPHotelM2631.Application.Rooms;

public enum DetailStatus { Ok, NotFound, Invalid }

public sealed record DetailResult<T>(DetailStatus Status, T? Data = default, string? Error = null);

public sealed class RoomDetailService(IRoomTypeQueries types) : IRoomDetailService
{
    public async Task<DetailResult<RoomTypeDetailDto>> GetRoomTypeAsync(int id, RoomTypeDetailRequest r)
    {
        // Bộ lọc ngày và số khách dùng cùng quy tắc với trang tìm phòng.
        var error = StayRules.Validate(r.CheckIn, r.CheckOut, r.Guests, out var nights);
        if (error is not null) return new(DetailStatus.Invalid, Error: error);

        var t = await types.GetActiveAsync(id);
        if (t is null) return new(DetailStatus.NotFound);

        AvailabilityDto? availability = null;
        // Chỉ khi có đủ hai ngày mới tính số đêm, giá dự kiến và công suất còn lại.
        if (r.CheckIn is { } checkIn && r.CheckOut is { } checkOut)
        {
            var left = await types.CountAvailableAsync(id, checkIn, checkOut);
            availability = new AvailabilityDto(
                checkIn, checkOut, nights,
                TotalPrice: t.BasePrice * nights,
                AvailableRooms: left,
                CanAccommodate: left > 0 && (r.Guests is null || r.Guests <= t.MaxGuests));
        }

        var amenities = (t.Amenities ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return new(DetailStatus.Ok, new RoomTypeDetailDto(
            t.Id, t.Name, t.Description, amenities, t.ImageUrl, t.BasePrice, availability));
    }
}
