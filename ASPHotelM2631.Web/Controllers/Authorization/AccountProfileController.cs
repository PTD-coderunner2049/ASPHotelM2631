using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using ASPHotelM2631.Application.Authentication;
using ASPHotelM2631.Domain.Constants;
using ASPHotelM2631.Infrastructure.Identity;
using ASPHotelM2631.Infrastructure.Identity.Accounts;
using ASPHotelM2631.Infrastructure.Identity.EmailVerification.Senders;
using ASPHotelM2631.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Web.Controllers.Authorization;

[ApiController]
[Route("api/account")]
// Luồng tài khoản: controller lấy user từ claim sub của JWT, Identity quản lý
// AspNetUsers/mật khẩu; AccountActionCodes lưu OTP theo mục đích riêng.
public sealed class AccountProfileController(
    UserManager<ApplicationUser> users,
    AppDbContext db,
    SmtpEmailSender mail,
    IConfiguration configuration,
    ILogger<AccountProfileController> logger) : ControllerBase
{
    private const string EmailChangeOld = "EmailChangeOld";
    private const string PasswordChange = "PasswordChange";
    private const string PasswordReset = "PasswordReset";
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);

    [Authorize]
    [HttpGet("me")]
    // GET /api/account/me: đọc tên/email/role từ DB để trang hồ sơ không phụ thuộc
    // thông tin user cũ được lưu trong sessionStorage của trình duyệt.
    public async Task<IActionResult> Me()
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        return Ok(new { user.Id, user.FullName, user.Email, Roles = await users.GetRolesAsync(user) });
    }

    // PUT /api/account/name: chỉ KhachHang. AspNetUsers.FullName dùng cho đăng nhập,
    // Guest.FullName dùng ở booking; hai bảng được sửa trong cùng transaction.
    [Authorize(Roles = RoleNames.Customer)]
    [HttpPut("name")]
    public async Task<IActionResult> ChangeName(ChangeNameRequest request)
    {
        var name = request.FullName?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 150)
            return BadRequest(new { message = "Tên phải từ 1 đến 150 ký tự." });
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();

        await using var tx = await db.Database.BeginTransactionAsync();
        user.FullName = name;
        var updated = await users.UpdateAsync(user);
        if (!updated.Succeeded) return BadRequest(new { message = IdentityError(updated) });
        var guest = await db.Guests.FirstOrDefaultAsync(item => item.UserId == user.Id);
        if (guest is not null) guest.FullName = name;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Ok(new { fullName = name });
    }

    // Bước 1: gửi OTP tới email đang dùng để chủ tài khoản cho phép thay đổi.
    [Authorize(Roles = RoleNames.Customer)]
    [HttpPost("email/old/code")]
    public async Task<IActionResult> RequestOldEmailCode(CurrentPasswordRequest request)
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        if (!await users.CheckPasswordAsync(user, request.CurrentPassword ?? ""))
            return BadRequest(new { message = "Mật khẩu hiện tại không đúng." });
        if (string.IsNullOrWhiteSpace(user.Email) || !user.EmailConfirmed)
            return Conflict(new { message = "Tài khoản chưa có email cũ đã xác thực." });
        if (!SmtpReady()) return MailUnavailable();
        return await SendCodeAsync(user, EmailChangeOld, user.Email);
    }

    [Authorize(Roles = RoleNames.Customer)]
    [HttpPut("email")]
    // Bước 2: nhận email mới và OTP đã gửi tới email cũ. Mã đúng thì đổi email ngay,
    // cập nhật Identity/Guest và security stamp; JWT cũ hết hiệu lực, FE đăng nhập lại.
    public async Task<IActionResult> ChangeEmail(ChangeEmailRequest request)
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        if (!await users.CheckPasswordAsync(user, request.CurrentPassword ?? ""))
            return BadRequest(new { message = "Mật khẩu hiện tại không đúng." });
        var email = IdentifierRules.Normalize(request.NewEmail);
        if (!email.Contains('@') || !IdentifierRules.IsValid(email))
            return BadRequest(new { message = "Email mới không hợp lệ." });
        if (string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase))
            return Conflict(new { message = "Đây là email hiện tại." });
        if (await EmailInUseAsync(email, user.Id))
            return Conflict(new { message = "Email này đã được sử dụng." });
        if (string.IsNullOrWhiteSpace(user.Email) || !user.EmailConfirmed)
            return Conflict(new { message = "Tài khoản chưa có email cũ đã xác thực." });
        if (!await ConsumeCodeAsync(user.Id, EmailChangeOld, user.Email, request.Code))
            return BadRequest(new { message = "Mã OTP email cũ không đúng hoặc đã hết hạn." });
        await using var tx = await db.Database.BeginTransactionAsync();
        user.Email = email;
        user.EmailConfirmed = true; // đổi địa chỉ sau khi xác thực OTP email cũ theo luồng đã chọn
        // Tài khoản đăng nhập bằng email đổi luôn UserName; tài khoản đăng nhập
        // bằng số điện thoại vẫn giữ số cũ làm tên đăng nhập.
        if (user.UserName?.Contains('@') == true) user.UserName = email;
        var updated = await users.UpdateAsync(user);
        if (!updated.Succeeded) return Conflict(new { message = IdentityError(updated) });
        var guest = await db.Guests.FirstOrDefaultAsync(item => item.UserId == user.Id);
        if (guest is not null) guest.Email = email;
        await db.SaveChangesAsync();
        var stampUpdated = await users.UpdateSecurityStampAsync(user); // token cũ không còn hiệu lực
        if (!stampUpdated.Succeeded) return Conflict(new { message = IdentityError(stampUpdated) });
        await tx.CommitAsync();
        return NoContent();
    }

    // POST /api/account/password/code: mọi user đã đăng nhập đều có thể yêu cầu OTP
    // sau khi nhập mật khẩu hiện tại. Staff không có quyền gọi route đổi tên/email.
    [Authorize]
    [HttpPost("password/code")]
    public async Task<IActionResult> RequestPasswordCode(CurrentPasswordRequest request)
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        if (!await users.CheckPasswordAsync(user, request.CurrentPassword ?? ""))
            return BadRequest(new { message = "Mật khẩu hiện tại không đúng." });
        if (string.IsNullOrWhiteSpace(user.Email))
            return Conflict(new { message = "Tài khoản chưa có email để nhận OTP." });
        if (!SmtpReady()) return MailUnavailable();
        return await SendCodeAsync(user, PasswordChange, user.Email);
    }

    [Authorize]
    [HttpPut("password")]
    // PUT /api/account/password: cần mật khẩu cũ, OTP từ email đang lưu và mật khẩu mới.
    // UserManager băm mật khẩu mới và đổi security stamp để buộc đăng nhập lại.
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request)
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        if (!await users.CheckPasswordAsync(user, request.CurrentPassword ?? ""))
            return BadRequest(new { message = "Mật khẩu hiện tại không đúng." });
        if (!IdentifierRules.IsStrongPassword(request.NewPassword))
            return BadRequest(new { message = "Mật khẩu mới cần ít nhất 8 ký tự, gồm chữ và số." });
        if (await users.CheckPasswordAsync(user, request.NewPassword))
            return BadRequest(new { message = "Mật khẩu mới phải khác mật khẩu hiện tại." });
        if (string.IsNullOrWhiteSpace(user.Email))
            return Conflict(new { message = "Tài khoản chưa có email để nhận OTP." });

        if (!await ConsumeCodeAsync(user.Id, PasswordChange, user.Email, request.Code))
            return BadRequest(new { message = "Mã OTP không đúng hoặc đã hết hạn." });
        await using var tx = await db.Database.BeginTransactionAsync();
        var changed = await users.ChangePasswordAsync(user, request.CurrentPassword ?? "", request.NewPassword);
        if (!changed.Succeeded) return BadRequest(new { message = IdentityError(changed) });
        user.MustChangePassword = false;
        var updated = await users.UpdateAsync(user);
        if (!updated.Succeeded) return BadRequest(new { message = IdentityError(updated) });
        await tx.CommitAsync();
        return NoContent(); // Identity đã đổi security stamp: đăng nhập lại bằng mật khẩu mới
    }

    // POST /api/password-resets: quên mật khẩu không cần JWT. Chỉ email đã xác thực
    // mới nhận OTP; phản hồi giống nhau dù email có tài khoản hay không để tránh dò user.
    [AllowAnonymous]
    [EnableRateLimiting("account-reset")]
    [HttpPost("/api/password-resets")]
    public async Task<IActionResult> RequestReset(PasswordResetCodeRequest request)
    {
        var email = IdentifierRules.Normalize(request.Email);
        if (!email.Contains('@') || !IdentifierRules.IsValid(email))
            return BadRequest(new { message = "Email không hợp lệ." });
        // Kiểm tra cấu hình trước khi tìm user: 503 không tiết lộ email có tồn tại.
        if (!SmtpReady()) return MailUnavailable();
        var user = await users.FindByEmailAsync(email);
        if (user is { IsActive: true, EmailConfirmed: true })
        {
            try { await IssueCodeAsync(user, PasswordReset, email); }
            catch (Exception error)
            {
                // Cùng phản hồi với email không tồn tại, kể cả khi SMTP gặp lỗi.
                logger.LogError(error, "Không gửi được OTP đặt lại mật khẩu cho user {UserId}", user.Id);
            }
        }
        return Accepted(new { message = "Nếu email có tài khoản, mã đặt lại mật khẩu đã được gửi." });
    }

    [AllowAnonymous]
    [EnableRateLimiting("account-reset")]
    [HttpPost("/api/password-resets/confirm")]
    // POST /api/password-resets/confirm: OTP hợp lệ chứng minh quyền với email.
    // Identity tạo token nội bộ rồi đặt mật khẩu mới; JWT cũ mất hiệu lực.
    public async Task<IActionResult> ConfirmReset(PasswordResetRequest request)
    {
        if (!IdentifierRules.IsStrongPassword(request.NewPassword))
            return BadRequest(new { message = "Mật khẩu mới cần ít nhất 8 ký tự, gồm chữ và số." });
        var email = IdentifierRules.Normalize(request.Email);
        var user = await users.FindByEmailAsync(email);
        if (user is not { IsActive: true, EmailConfirmed: true })
            return BadRequest(new { message = "Mã OTP không đúng hoặc đã hết hạn." });

        if (!await ConsumeCodeAsync(user.Id, PasswordReset, email, request.Code))
            return BadRequest(new { message = "Mã OTP không đúng hoặc đã hết hạn." });
        await using var tx = await db.Database.BeginTransactionAsync();
        var resetToken = await users.GeneratePasswordResetTokenAsync(user);
        var changed = await users.ResetPasswordAsync(user, resetToken, request.NewPassword);
        if (!changed.Succeeded) return BadRequest(new { message = IdentityError(changed) });
        user.MustChangePassword = false;
        var updated = await users.UpdateAsync(user);
        if (!updated.Succeeded) return BadRequest(new { message = IdentityError(updated) });
        await tx.CommitAsync();
        return Ok(new { message = "Đã đặt lại mật khẩu. Hãy đăng nhập." });
    }

    private Task<ApplicationUser?> CurrentUserAsync() =>
        users.FindByIdAsync(User.FindFirstValue("sub") ?? "");

    private Task<bool> EmailInUseAsync(string email, string currentUserId) =>
        db.Users.AnyAsync(user => user.Id != currentUserId &&
            (user.NormalizedEmail == email.ToUpperInvariant()
                || user.NormalizedUserName == email.ToUpperInvariant()));

    private async Task<IActionResult> SendCodeAsync(ApplicationUser user, string purpose, string email)
    {
        try
        {
            return await IssueCodeAsync(user, purpose, email)
                ? Accepted(new { message = "Mã OTP đã được gửi qua email. Mã có hiệu lực 5 phút." })
                : StatusCode(429, new { message = "Vui lòng đợi 60 giây trước khi yêu cầu mã mới." });
        }
        catch (Exception error)
        {
            logger.LogError(error, "Không gửi được OTP {Purpose} cho user {UserId}", purpose, user.Id);
            return MailUnavailable();
        }
    }

    private bool SmtpReady() =>
        new[] { "Smtp:Host", "Smtp:From", "Smtp:User", "Smtp:Password" }
            .All(key => !string.IsNullOrWhiteSpace(configuration[key]));

    private IActionResult MailUnavailable() =>
        StatusCode(503, new { message = "Chưa gửi được email xác nhận. Hãy kiểm tra cấu hình SMTP hoặc thử lại sau." });

    private async Task<bool> IssueCodeAsync(ApplicationUser user, string purpose, string email)
    {
        // Purpose tách mã đổi email, đổi mật khẩu và quên mật khẩu. Khóa AspNetUsers
        // khi xét cooldown để hai request đồng thời không phát hai mã khác nhau.
        await using var tx = await db.Database.BeginTransactionAsync();
        // Khóa user trước khi kiểm tra cooldown để hai request đồng thời không phát hai mã.
        await db.Database.SqlQuery<string>(
            $"SELECT Id AS Value FROM AspNetUsers WITH (UPDLOCK, ROWLOCK) WHERE Id = {user.Id}")
            .SingleAsync();
        var now = DateTime.UtcNow;
        var last = await db.AccountActionCodes.AsNoTracking()
            .Where(item => item.UserId == user.Id && item.Purpose == purpose)
            .OrderByDescending(item => item.CreatedAt).FirstOrDefaultAsync();
        if (last is not null && now - last.CreatedAt < ResendCooldown) return false;

        // Mã cũ chưa dùng bị đánh dấu UsedAt; mỗi user/purpose chỉ có mã mới nhất.
        await db.AccountActionCodes
            .Where(item => item.UserId == user.Id && item.Purpose == purpose && item.UsedAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(item => item.UsedAt, now));
        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        // Chỉ lưu HMAC trong DB, không lưu OTP rõ. TargetEmail gắn mã với địa chỉ
        // nhận mã, nên không thể dùng OTP đổi email A để xác nhận email B.
        var entry = new AccountActionCode
        {
            UserId = user.Id, Purpose = purpose, TargetEmail = email,
            CodeHash = Hash(user.Id, purpose, email, code),
            CreatedAt = now, ExpiresAt = now + CodeLifetime
        };
        db.AccountActionCodes.Add(entry);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        try
        {
            // Đây là SMTP thật; không dùng LogEmailSender cho thao tác bảo mật.
            await mail.SendAsync(email, "Mã xác nhận tài khoản Aurora",
                $"<p>Mã xác nhận của bạn:</p><h2>{code}</h2><p>Mã có hiệu lực 5 phút. Nếu không yêu cầu, hãy bỏ qua email này.</p>");
        }
        catch
        {
            // Mail không tới nơi thì bỏ mã vừa tạo để lần gửi lại không bị cooldown chặn.
            await db.AccountActionCodes.Where(item => item.Id == entry.Id).ExecuteDeleteAsync();
            throw;
        }
        return true;
    }

    private async Task<bool> ConsumeCodeAsync(string userId, string purpose, string email, string? code)
    {
        // Chỉ chọn mã đúng user, purpose, email, còn hạn và chưa dùng. Mã sai tăng
        // FailedAttempts trực tiếp trong DB; sau 5 lần sai mã không còn dùng được.
        var now = DateTime.UtcNow;
        var entry = await db.AccountActionCodes.AsNoTracking()
            .Where(item => item.UserId == userId && item.Purpose == purpose
                && item.TargetEmail == email && item.UsedAt == null && item.ExpiresAt > now)
            .OrderByDescending(item => item.CreatedAt).FirstOrDefaultAsync();
        if (entry is null || entry.FailedAttempts >= 5) return false;
        var expected = Convert.FromHexString(entry.CodeHash);
        var actual = Convert.FromHexString(Hash(userId, purpose, email, code ?? ""));
        if (!CryptographicOperations.FixedTimeEquals(expected, actual))
        {
            await db.AccountActionCodes.Where(item => item.Id == entry.Id)
                .ExecuteUpdateAsync(update => update.SetProperty(item => item.FailedAttempts, item => item.FailedAttempts + 1));
            return false;
        }
        // UPDATE có điều kiện claim mã đúng đúng một lần kể cả khi hai request
        // xác nhận đến đồng thời; lần sau thấy UsedAt khác null sẽ thất bại.
        return await db.AccountActionCodes.Where(item => item.Id == entry.Id
                && item.UsedAt == null && item.ExpiresAt > now && item.FailedAttempts < 5)
            .ExecuteUpdateAsync(update => update.SetProperty(item => item.UsedAt, now)) == 1;
    }

    private string Hash(string userId, string purpose, string email, string code)
    {
        var key = Encoding.UTF8.GetBytes(configuration["Jwt:Key"]
            ?? throw new InvalidOperationException("Thiếu Jwt:Key."));
        return Convert.ToHexString(HMACSHA256.HashData(key,
            Encoding.UTF8.GetBytes($"{userId}:{purpose}:{email}:{code}")));
    }

    private static string IdentityError(IdentityResult result) =>
        string.Join("; ", result.Errors.Select(error => error.Description));
}

public sealed record ChangeNameRequest(string? FullName);
public sealed record ChangeEmailRequest(string? NewEmail, string? CurrentPassword, string? Code);
public sealed record CurrentPasswordRequest(string? CurrentPassword);
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword, string? Code);
public sealed record PasswordResetCodeRequest(string? Email);
public sealed record PasswordResetRequest(string? Email, string NewPassword, string? Code);
