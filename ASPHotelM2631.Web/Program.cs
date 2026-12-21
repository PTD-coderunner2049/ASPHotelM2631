using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using ASPHotelM2631.Application.Bookings;
using ASPHotelM2631.Application.RoomServices;
using ASPHotelM2631.Infrastructure.Persistence.RoomServices;
using ASPHotelM2631.Application.Authentication;
using ASPHotelM2631.Application.Rooms;
using ASPHotelM2631.Application.Payments;
using ASPHotelM2631.Infrastructure.Identity;
using ASPHotelM2631.Infrastructure.Identity.Accounts;
using ASPHotelM2631.Infrastructure.Identity.EmailVerification;
using ASPHotelM2631.Infrastructure.Identity.EmailVerification.Senders;
using ASPHotelM2631.Infrastructure.Identity.Tokens;
using ASPHotelM2631.Infrastructure.EmailVerification.Confirmation;
using ASPHotelM2631.Infrastructure.Persistence;
using ASPHotelM2631.Infrastructure.Persistence.Bookings;
using ASPHotelM2631.Infrastructure.Persistence.Rooms;
using ASPHotelM2631.Infrastructure.Persistence.RoomOperations;
using ASPHotelM2631.Infrastructure.Persistence.Payments;
using ASPHotelM2631.Application.Stays;
using ASPHotelM2631.Infrastructure.Persistence.Stays;
using ASPHotelM2631.Infrastructure.Persistence.Seeding;
using ASPHotelM2631.Application.Admin.RoomTypes;
using ASPHotelM2631.Infrastructure.Persistence.Admin.RoomTypes;
using ASPHotelM2631.Application.Admin.Rooms;
using ASPHotelM2631.Infrastructure.Persistence.Admin.Rooms;
using ASPHotelM2631.Application.Admin.Services;
using ASPHotelM2631.Infrastructure.Persistence.Admin.Services;
using ASPHotelM2631.Application.Admin.Staff;
using ASPHotelM2631.Application.Admin.Users;
using ASPHotelM2631.Infrastructure.Payments;
using ASPHotelM2631.Web.Middleware;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace ASPHotelM2631.Web;

public class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not configured.");
        var jwtKey = builder.Configuration["Jwt:Key"]
            ?? throw new InvalidOperationException("Missing Jwt:Key in configuration.");
        var jwtIssuer = builder.Configuration["Jwt:Issuer"]
            ?? throw new InvalidOperationException("Missing Jwt:Issuer in configuration.");

        // Database
        builder.Services.AddDbContext<AppDbContext>(options =>
            options.UseSqlServer(connectionString));
        builder.Services.AddScoped<OnlineArrivalPreparationJob>();
        if (!builder.Environment.IsEnvironment("Testing"))
            builder.Services.AddHostedService<RoomPreparationWorker>();

        // Identity and authentication
        builder.Services
            .AddIdentity<ApplicationUser, IdentityRole>(options =>
            {
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;

                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);

                options.User.RequireUniqueEmail = false;
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        // JWT là cách xác thực mặc định cho API sau khi Identity đã được đăng ký.
        builder.Services
            .AddAuthentication(options =>
            {
                options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtIssuer,
                    ValidateAudience = true,
                    ValidAudience = builder.Configuration["Jwt:Audience"],
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "name",
                    RoleClaimType = "role"
                };

                // Mỗi request có JWT đều kiểm tra user còn hoạt động và security stamp chưa đổi.
                // Vì vậy đăng xuất/khóa tài khoản có hiệu lực dù token chưa tới hạn.
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async context =>
                    {
                        var userManager = context.HttpContext.RequestServices
                            .GetRequiredService<UserManager<ApplicationUser>>();
                        var userId = context.Principal?.FindFirstValue("sub");
                        var tokenStamp = context.Principal?.FindFirstValue("securityStamp");
                        var user = userId is null
                            ? null
                            : await userManager.FindByIdAsync(userId);

                        if (user is null
                            || !user.IsActive
                            || user.SecurityStamp != tokenStamp
                            || await userManager.IsLockedOutAsync(user))
                        {
                            context.Fail("Token is no longer valid.");
                        }
                    }
                };
            });

        builder.Services.AddAuthorization();

        // Authentication services
        builder.Services.AddSingleton<ITokenService, JwtTokenService>();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<IAccountStore, IdentityAccountStore>();
        builder.Services.AddScoped<IEmailVerification, EmailOtpService>();
        builder.Services.AddScoped<IAuthenticationService, AuthenticationService>();

        if (string.IsNullOrWhiteSpace(builder.Configuration["Smtp:Host"]))
        {
            // Without SMTP settings, write verification emails to the application log.
            builder.Services.AddSingleton<IEmailSender, LogEmailSender>();
        }
        else
        {
            builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
        }

        // Room search services
        builder.Services.AddScoped<IRoomQueries, RoomQueries>();
        builder.Services.AddScoped<IRoomSearchService, RoomSearchService>();
        builder.Services.AddScoped<IRoomTypeQueries, RoomTypeQueries>();
        builder.Services.AddScoped<IRoomDetailService, RoomDetailService>();
        builder.Services.AddScoped<IRoomOperationStore, RoomOperationStore>();
        builder.Services.AddScoped<IRoomOperationService, RoomOperationService>();
        builder.Services.AddScoped<IStayStore, StayStore>();
        builder.Services.AddScoped<IStayService, StayService>();
        builder.Services.AddScoped<IRoomTypeAdminService, RoomTypeAdminService>();
        builder.Services.AddScoped<IRoomTypeAdminStore, RoomTypeAdminStore>();
        builder.Services.AddScoped<IRoomAdminService, RoomAdminService>();
        builder.Services.AddScoped<IRoomAdminStore, RoomAdminStore>();
        builder.Services.AddScoped<IServiceAdminService, ServiceAdminService>();
        builder.Services.AddScoped<IServiceAdminStore, ServiceAdminStore>();
        builder.Services.AddScoped<IStaffAdminService, StaffAdminService>();
        builder.Services.AddScoped<IStaffAdminStore, StaffAdminStore>();
        builder.Services.AddScoped<IUserAdminService, UserAdminService>();
        builder.Services.AddScoped<IUserAdminStore, UserAdminStore>();

        // Booking services
        builder.Services.AddScoped<IBookingStore, BookingStore>();
        builder.Services.AddScoped<IBookingService, BookingService>();
        builder.Services.AddScoped<EfCounterBookingStore>();
        builder.Services.AddScoped<ICounterBookingStore>(services => services.GetRequiredService<EfCounterBookingStore>());
        builder.Services.AddScoped<IGuestStore>(services => services.GetRequiredService<EfCounterBookingStore>());
        builder.Services.AddScoped<GuestService>();
        builder.Services.AddScoped<CounterBookingService>();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddScoped<IRoomServiceStore, RoomServiceStore>();
        builder.Services.AddScoped<RoomServiceService>();

        // Payment services
        builder.Services.AddScoped<IPaymentStore, PaymentStore>();
        builder.Services.AddScoped<IPaymentGateway, StripeGateway>();
        builder.Services.AddScoped<IBookingEmailSender, SmtpBookingEmailSender>();
        builder.Services.AddScoped<IPaymentService, PaymentService>();

        // Limit public search requests by client IP (default: 60 requests per minute).
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy("public-search", httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = builder.Configuration.GetValue("RateLimit:PerMinute", 60),
                        Window = TimeSpan.FromMinutes(1)
                    }));
        });

        builder.Services.AddControllers();
        builder.Services.AddProblemDetails();

        var app = builder.Build();

        // HTTP request pipeline
        if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))
        {
            app.UseDeveloperExceptionPage();
        }
        else
        {
            app.UseExceptionHandler();
            app.UseHsts();
        }

        app.UseHttpsRedirection();
        app.UseStaticFiles();
        app.UseRouting();
        app.UseRateLimiter();
        // Xác thực token trước, rồi [Authorize] trên controller quyết định vai trò được gọi API.
        app.UseAuthentication();
        app.UseMiddleware<ActivityLogMiddleware>();
        app.UseAuthorization();

        app.MapGet("/", () => Results.Redirect("/aurora/index.html"));
        app.MapControllers();

        // Apply migrations and seed development data.
        if (app.Environment.IsDevelopment())
        {
            await using var scope = app.Services.CreateAsyncScope();
            var services = scope.ServiceProvider;

            await services.GetRequiredService<AppDbContext>().Database.MigrateAsync();
            await IdentitySeeder.SeedAsync(services, includeTestUsers: true);
            await RoomSeeder.SeedAsync(app.Services);
            await DemoScenarioSeeder.SeedAsync(services);
        }

        app.Run();
    }
}
