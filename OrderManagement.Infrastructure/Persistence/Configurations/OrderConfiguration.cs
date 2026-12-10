using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderManagement.Domain.Orders;

namespace OrderManagement.Infrastructure.Persistence.Configurations;

public sealed class OrderConfiguration
    : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        ConfigureTable(builder);
        ConfigureProperties(builder);
        ConfigureRelationships(builder);
        ConfigureIndexes(builder);
        ConfigureConcurrency(builder);
    }

    private static void ConfigureTable(
        EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Orders", "dbo", table =>
        {
            table.HasCheckConstraint(
                "CK_Orders_Id",
                "[Id] <> '00000000-0000-0000-0000-000000000000'");

            table.HasCheckConstraint(
                "CK_Orders_CustomerId",
                "[CustomerId] <> '00000000-0000-0000-0000-000000000000'");

            table.HasCheckConstraint(
                "CK_Orders_Currency",
                "[Currency] COLLATE Latin1_General_100_BIN2 " +
                "LIKE '[A-Z][A-Z][A-Z]'");

            table.HasCheckConstraint(
                "CK_Orders_Status",
                "[Status] IN (1, 2, 3, 4, 5, 6)");

            table.HasCheckConstraint(
                "CK_Orders_CreatedAtUtc",
                "DATEPART(TZOFFSET, [CreatedAtUtc]) = 0 AND " +
                "[CreatedAtUtc] > '0001-01-01T00:00:00+00:00'");

            table.HasCheckConstraint(
                "CK_Orders_UpdatedAtUtc",
                "DATEPART(TZOFFSET, [UpdatedAtUtc]) = 0 AND " +
                "[UpdatedAtUtc] >= [CreatedAtUtc]");
        });

        builder.HasKey(order => order.Id)
            .HasName("PK_Orders");
    }

    private static void ConfigureProperties(
        EntityTypeBuilder<Order> builder)
    {
        builder.Property(order => order.Id)
            .HasColumnType("uniqueidentifier")
            .ValueGeneratedNever();

        builder.Property(order => order.CustomerId)
            .HasColumnType("uniqueidentifier")
            .IsRequired();

        builder.Property(order => order.Currency)
            .HasMaxLength(3)
            .IsUnicode(false)
            .IsFixedLength()
            .IsRequired();

        builder.Property(order => order.Status)
            .HasConversion<int>()
            .HasColumnType("int")
            .IsRequired();

        builder.Property(order => order.CreatedAtUtc)
            .HasColumnType("datetimeoffset(7)")
            .IsRequired();

        builder.Property(order => order.UpdatedAtUtc)
            .HasColumnType("datetimeoffset(7)")
            .IsRequired();

        builder.Ignore(order => order.TotalAmount);

        builder.Ignore(order => order.DomainEvents);
    }

    private static void ConfigureRelationships(
        EntityTypeBuilder<Order> builder)
    {
        builder.HasMany(order => order.Items)
            .WithOne()
            .HasForeignKey("OrderId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_OrderItems_Orders_OrderId");

        builder.Navigation(order => order.Items)
            .HasField("_items")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigureIndexes(
        EntityTypeBuilder<Order> builder)
    {
        builder.HasIndex(order => order.CustomerId)
            .HasDatabaseName("IX_Orders_CustomerId");
    }

    private static void ConfigureConcurrency(
        EntityTypeBuilder<Order> builder)
    {
        builder.Property<byte[]>("RowVersion")
            .HasColumnType("rowversion")
            .IsRowVersion()
            .IsRequired();
    }
}
