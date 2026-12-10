using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderManagement.Domain.Orders.Entities;
using OrderManagement.Domain.Orders.ValueObjects;
using System.Globalization;

namespace OrderManagement.Infrastructure.Persistence.Configurations;

public sealed class OrderItemConfiguration
    : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        ConfigureTable(builder);
        ConfigureProperties(builder);
        ConfigureUnitPrice(builder);
        ConfigureIndexes(builder);
    }

    private static void ConfigureTable(
        EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("OrderItems", "dbo", table =>
        {
            table.HasCheckConstraint(
                "CK_OrderItems_Id",
                "[Id] <> '00000000-0000-0000-0000-000000000000'");

            table.HasCheckConstraint(
                "CK_OrderItems_OrderId",
                "[OrderId] <> '00000000-0000-0000-0000-000000000000'");

            table.HasCheckConstraint(
                "CK_OrderItems_ProductId",
                "[ProductId] <> '00000000-0000-0000-0000-000000000000'");

            table.HasCheckConstraint(
                "CK_OrderItems_Quantity",
                "[Quantity] > 0");

            table.HasCheckConstraint(
                "CK_OrderItems_UnitPriceAmount",
                "[UnitPriceAmount] >= 0");

            table.HasCheckConstraint(
                "CK_OrderItems_UnitPriceCurrency",
                "[UnitPriceCurrency] COLLATE Latin1_General_100_BIN2 " +
                "LIKE '[A-Z][A-Z][A-Z]'");

            table.HasCheckConstraint(
                "CK_OrderItems_Subtotal",
                "[UnitPriceAmount] * [Quantity] <= " +
                Money.MaxAmount.ToString(CultureInfo.InvariantCulture));
        });

        builder.HasKey(item => item.Id)
            .HasName("PK_OrderItems");
    }

    private static void ConfigureProperties(
        EntityTypeBuilder<OrderItem> builder)
    {
        builder.Property(item => item.Id)
            .HasColumnType("uniqueidentifier")
            .ValueGeneratedNever();

        builder.Property<OrderId>("OrderId")
            .HasColumnType("uniqueidentifier")
            .IsRequired();

        builder.Property(item => item.ProductId)
            .HasColumnType("uniqueidentifier")
            .IsRequired();

        builder.Property(item => item.Quantity)
            .HasColumnType("int")
            .IsRequired();

        builder.Ignore(item => item.Subtotal);
    }

    private static void ConfigureUnitPrice(
        EntityTypeBuilder<OrderItem> builder)
    {
        builder.ComplexProperty(
            item => item.UnitPrice,
            money =>
            {
                money.IsRequired();

                money.Property(value => value.Amount)
                    .HasColumnName("UnitPriceAmount")
                    .HasPrecision(Money.Precision, Money.Scale)
                    .IsRequired();

                money.Property(value => value.Currency)
                    .HasColumnName("UnitPriceCurrency")
                    .HasMaxLength(3)
                    .IsUnicode(false)
                    .IsFixedLength()
                    .IsRequired();
            });
    }

    private static void ConfigureIndexes(
        EntityTypeBuilder<OrderItem> builder)
    {
        builder.HasIndex("OrderId", nameof(OrderItem.ProductId))
            .IsUnique()
            .HasDatabaseName("UX_OrderItems_OrderId_ProductId");
    }
}
