using Dsw2025Tpi.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dsw2025Tpi.Data.Seeding;

public sealed class DatabaseSeeder
{
    private readonly Dsw2025TpiContext _context;
    private readonly ISeedDataReader _seedDataReader;

    public DatabaseSeeder(Dsw2025TpiContext context, ISeedDataReader seedDataReader)
    {
        _context = context;
        _seedDataReader = seedDataReader;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        if (!await _context.Customers.AnyAsync(cancellationToken))
        {
            var customers = _seedDataReader.ReadList<Customer>("customers.json");
            if (customers.Count > 0)
            {
                await _context.Customers.AddRangeAsync(customers, cancellationToken);
                await _context.SaveChangesAsync(cancellationToken);
            }
        }

        if (!await _context.Products.AnyAsync(cancellationToken))
        {
            var products = _seedDataReader.ReadList<Product>("products.json");
            if (products.Count > 0)
            {
                await _context.Products.AddRangeAsync(products, cancellationToken);
                await _context.SaveChangesAsync(cancellationToken);
            }
        }

        if (!await _context.Orders.AnyAsync(cancellationToken))
        {
            var orders = _seedDataReader.ReadList<Order>("orders.json");
            if (orders.Count > 0)
            {
                foreach (var order in orders)
                {
                    order.OrderItems = new List<OrderItem>();
                }

                await _context.Orders.AddRangeAsync(orders, cancellationToken);
                await _context.SaveChangesAsync(cancellationToken);
            }
        }

        if (!await _context.OrderItems.AnyAsync(cancellationToken))
        {
            var orderItems = _seedDataReader.ReadList<OrderItem>("orderItems.json");
            if (orderItems.Count > 0)
            {
                await _context.OrderItems.AddRangeAsync(orderItems, cancellationToken);
                await _context.SaveChangesAsync(cancellationToken);
            }
        }

        await transaction.CommitAsync(cancellationToken);
    }
}
