using ArquicExagonal.Domain.Exceptions;

namespace ArquicExagonal.Domain.Entities;

public class Product : BaseEntity
{
    public string Name { get; private set; } = string.Empty;
    public decimal Price { get; private set; }
    public int Stock { get; private set; }
    public bool IsActive { get; private set; }

    private Product() { } // requerido por EF Core

    public static Product Create(string name, decimal price, int stock)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Product name is required.");
        if (price <= 0)
            throw new DomainException("Price must be greater than zero.");
        if (stock < 0)
            throw new DomainException("Stock cannot be negative.");

        return new Product
        {
            Name = name.Trim(),
            Price = price,
            Stock = stock,
            IsActive = true
        };
    }

    public void Update(string name, decimal price, int stock)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Product name is required.");
        if (price <= 0)
            throw new DomainException("Price must be greater than zero.");
        if (stock < 0)
            throw new DomainException("Stock cannot be negative.");

        Name = name.Trim();
        Price = price;
        Stock = stock;
    }

    public void Deactivate() => IsActive = false;
}
