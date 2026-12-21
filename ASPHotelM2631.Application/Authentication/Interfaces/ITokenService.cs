namespace ASPHotelM2631.Application.Authentication;

public interface ITokenService
{
    /// <summary>
    /// Tạo access JWT sau khi Identity xác thực thành công. Project hiện chưa có
    /// refresh token hoặc API cấp lại token; hết hạn thì người dùng đăng nhập lại.
    /// </summary>
    /// <param name="userId">Id tài khoản Identity, được đặt vào claim sub.</param>
    /// <param name="userName">Tên đăng nhập, được đặt vào claim name.</param>
    /// <param name="fullName">Tên hiển thị của tài khoản.</param>
    /// <param name="roles">Vai trò đọc từ Identity DB, được đặt vào các claim role.</param>
    /// <param name="securityStamp">Stamp dùng để vô hiệu JWT cũ sau khi đăng xuất.</param>
    /// <returns>JWT để gửi dưới dạng Bearer và thời điểm hết hạn UTC.</returns>
    (string Token, DateTime ExpiresAt) CreateToken(
        string userId, string userName, string fullName,
        IEnumerable<string> roles, string securityStamp);
}
