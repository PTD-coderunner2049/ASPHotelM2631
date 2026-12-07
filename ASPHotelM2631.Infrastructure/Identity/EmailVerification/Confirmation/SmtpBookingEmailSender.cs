using System.Globalization;
using System.Net;
using ASPHotelM2631.Application.Payments;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MimeKit;

namespace ASPHotelM2631.Infrastructure.EmailVerification.Confirmation;

public sealed class SmtpBookingEmailSender(
    IConfiguration config, ILogger<SmtpBookingEmailSender> logger) : IBookingEmailSender
{
    public async Task SendConfirmationAsync(BookingConfirmation b)
    {
        try
        {
            // Use the same SMTP settings as the email verification sender.
            var from = RequiredSetting("Smtp:From");
            var host = RequiredSetting("Smtp:Host");
            var username = RequiredSetting("Smtp:User");
            var password = RequiredSetting("Smtp:Password");

            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(config["Smtp:FromName"] ?? "Hotel", from));
            message.To.Add(MailboxAddress.Parse(b.Email));
            message.Subject = $"Xác nhận đặt phòng {b.BookingCode}";

            var total = b.TotalAmount.ToString("N0", CultureInfo.GetCultureInfo("vi-VN"));
            message.Body = new TextPart("html")
            {
                Text = $"""
                    <h2>Đặt phòng thành công</h2>
                    <p>Mã đặt phòng: <b>{WebUtility.HtmlEncode(b.BookingCode)}</b></p>
                    <p>Nhận phòng: {b.CheckIn}</p>
                    <p>Trả phòng: {b.CheckOut}</p>
                    <p>Đã thanh toán: <b>{total} VND</b></p>
                    <p>Cảm ơn quý khách!</p>
                    """
            };

            using var client = new SmtpClient { Timeout = 10000 };
            await client.ConnectAsync(host,
                int.Parse(config["Smtp:Port"] ?? "587"), SecureSocketOptions.StartTls);
            await client.AuthenticateAsync(username, password);
            await client.SendAsync(message);
            await client.DisconnectAsync(true);
        }
        catch (Exception ex)
        {
            // Lỗi gửi mail không được làm hỏng kết quả thanh toán
            logger.LogError(ex, "Không gửi được mail xác nhận cho booking {Code}", b.BookingCode);
        }
    }

    private string RequiredSetting(string key) =>
        !string.IsNullOrWhiteSpace(config[key])
            ? config[key]!
            : throw new InvalidOperationException($"Missing required email setting '{key}'.");
}
