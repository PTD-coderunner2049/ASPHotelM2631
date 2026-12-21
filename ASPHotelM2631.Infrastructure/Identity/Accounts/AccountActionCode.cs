namespace ASPHotelM2631.Infrastructure.Identity.Accounts;

// OTP tách khỏi mã xác thực đăng ký. Purpose/TargetEmail giới hạn nơi dùng mã;
// CodeHash là HMAC, UsedAt chống dùng lại và FailedAttempts giới hạn đoán mã.
public sealed class AccountActionCode
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = "";
    public string Purpose { get; set; } = "";
    public string TargetEmail { get; set; } = "";
    public string CodeHash { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
    public int FailedAttempts { get; set; }
}
