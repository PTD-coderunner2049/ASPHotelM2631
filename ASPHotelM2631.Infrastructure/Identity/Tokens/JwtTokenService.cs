using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ASPHotelM2631.Application.Authentication;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace ASPHotelM2631.Infrastructure.Identity.Tokens;

public sealed class JwtTokenService(IConfiguration config) : ITokenService
{
    public (string Token, DateTime ExpiresAt) CreateToken(
        string userId, string userName, string fullName,
        IEnumerable<string> roles, string securityStamp)
    {
        // F121/F123: tạo access token sau khi IdentityAccountStore xác thực thành công.
        // Khóa ký và thời hạn lấy từ cấu hình server, không nhận từ dữ liệu client gửi.
        var key = config["Jwt:Key"] ?? throw new InvalidOperationException("Missing Jwt:Key in configuration");

        var minutes = int.TryParse(config["Jwt:ExpireMinutes"], out var m) ? m : 15;

        var expires = DateTime.UtcNow.AddMinutes(minutes);

        var claims = new List<Claim>
        {
            // sub định danh chủ tài khoản; securityStamp giúp vô hiệu token khi đăng xuất/khóa.
            new("sub", userId),
            new("name", userName),
            new("fullName", fullName),
            new("securityStamp", securityStamp)
        };

        // Role lấy từ Identity DB lúc login. Middleware ánh xạ claim "role" để
        // [Authorize(Roles = ...)] kiểm tra quyền ở từng controller/endpoint.
        claims.AddRange(roles.Select(r => new Claim("role", r)));

        // Chữ ký HMAC bảo vệ nội dung claims; sửa role/sub trên token sẽ làm chữ ký sai.
        var jwt = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: config["Jwt:Audience"],
            claims: claims,
            expires: expires,
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
                SecurityAlgorithms.HmacSha256));
        
            return (new JwtSecurityTokenHandler().WriteToken(jwt), expires);
    }
}
