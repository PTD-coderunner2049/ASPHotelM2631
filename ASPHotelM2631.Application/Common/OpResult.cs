namespace ASPHotelM2631.Application.Common;

public enum OpStatus { Ok, Invalid, NotFound, Conflict }

public sealed record OpResult<T>(OpStatus Status, T? Data = default, string? Error = null)
{
    public static OpResult<T> Ok(T data) => new(OpStatus.Ok, data);
    public static OpResult<T> Invalid(string error) => new(OpStatus.Invalid, Error: error);
    public static OpResult<T> NotFound(string error) => new(OpStatus.NotFound, Error: error);
    public static OpResult<T> Conflict(string error) => new(OpStatus.Conflict, Error: error);
}
