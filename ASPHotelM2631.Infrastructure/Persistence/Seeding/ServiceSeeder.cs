using ASPHotelM2631.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Infrastructure.Persistence.Seeding;

/// <summary>Development catalog for the hotel's optional services.</summary>
public static class ServiceSeeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        // Match by name and leave existing records alone so admin edits survive restarts.
        var existingNames = await db.Services.Select(service => service.Name).ToListAsync();
        var names = new HashSet<string>(existingNames, StringComparer.OrdinalIgnoreCase);

        var services = new (string Name, string Description, decimal UnitPrice)[]
        {
            ("Breakfast", "Daily breakfast per guest", 150_000),
            ("Airport transfer", "One-way airport transfer", 300_000),
            ("Laundry", "Laundry service per order", 100_000),
            ("Minibar", "Minibar items per order", 80_000),
            ("Late checkout", "Late checkout fee", 250_000),
            ("Extra bed", "Extra bed per night", 200_000),
            ("Parking", "Parking per day", 50_000),
            ("Spa", "Spa treatment per guest", 450_000),
            ("Room service", "In-room food delivery per order", 120_000),
            ("Tour booking", "Local tour booking assistance", 350_000)
        };

        foreach (var (name, description, unitPrice) in services)
        {
            if (names.Add(name))
                db.Services.Add(new Service { Name = name, Description = description, UnitPrice = unitPrice });
        }

        await db.SaveChangesAsync();
    }
}
