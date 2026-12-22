namespace ASPHotelM2631.Domain.Entities;

public sealed class ActivityLog
{
    public long ActivityLogId { get; set; }
    public string? UserId { get; set; }
    public string ActivityType { get; set; } = "Request";
    public string ActionName { get; set; } = "";
    public string HttpMethod { get; set; } = "";
    public string RequestPath { get; set; } = "";
    public int StatusCode { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public long DurationMs { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
