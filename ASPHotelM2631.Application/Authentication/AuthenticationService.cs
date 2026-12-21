namespace ASPHotelM2631.Application.Authentication;

public sealed class AuthenticationService(IAccountStore store, IEmailVerification verification) : IAuthenticationService{
     // Identifier có thể là email hoặc số điện thoại. Normalize đưa về cùng định dạng
     // trước khi tìm tài khoản; chỉ email hợp lệ mới được chuyển tới nơi phát OTP.
     // Giá trị khác được xử lý im lặng để route không tiết lộ tài khoản tồn tại.
     public Task<AuthenticationStatus> SendVerificationCodeAsync(string identifier)
    {
        var id = IdentifierRules.Normalize(identifier);
        return id.Contains('@') && IdentifierRules.IsValid(id)
            ? verification.SendCodeAsync(id)
            : Task.FromResult(AuthenticationStatus.Succeeded);   // im lặng, không tiết lộ gì
    }

    // OTP chỉ dành cho email; service loại mã không đủ 6 ký tự trước khi đọc DB.
    // EmailOtpService tiếp tục kiểm tra mã còn hạn, chưa dùng và số lần nhập sai.
    public Task<AuthenticationStatus> ConfirmEmailAsync(string identifier, string code)
    {
        var id = IdentifierRules.Normalize(identifier);
        if (!id.Contains('@') || !IdentifierRules.IsValid(id) || code is null || code.Trim().Length != 6)
            return Task.FromResult(AuthenticationStatus.InvalidCode);

        return verification.ConfirmAsync(id, code.Trim());
    }
    // Tên, identifier và độ mạnh mật khẩu được kiểm tra tại tầng ứng dụng.
    // Chỉ input hợp lệ mới đi tới IdentityAccountStore để tạo AspNetUsers/Guest.
    public Task<AuthenticationStatus> RegisterAsync(string fullName, string identifier, string password)
    {
        var name = (fullName ?? "").Trim();
        var id = IdentifierRules.Normalize(identifier);

        if (name.Length is 0 or > 100 || !IdentifierRules.IsValid(id) ||
            !IdentifierRules.IsStrongPassword(password))
            return Task.FromResult(AuthenticationStatus.InvalidInput);

        return store.CreateAsync(name, id, password);
    }

    // Dùng cùng Normalize như lúc đăng ký để tìm đúng UserName trong Identity.
    // Store mới kiểm tra mật khẩu, khóa tài khoản, email và phát JWT có role.
    public Task<LoginResult> SignInAsync(string identifier, string password)
    {
        var id = IdentifierRules.Normalize(identifier);
        if (!IdentifierRules.IsValid(id) || string.IsNullOrEmpty(password))
            return Task.FromResult<LoginResult>(AuthenticationStatus.InvalidInput);

        return store.SignInAsync(id, password);
    }

    // Đăng xuất chuyển xuống Identity store để vô hiệu các JWT đã phát hành trước đó.
    public Task SignOutAsync() => store.SignOutAsync();
}
