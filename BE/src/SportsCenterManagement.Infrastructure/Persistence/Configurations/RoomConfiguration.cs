using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Persistence.Configurations;

public sealed class RoomConfiguration : IEntityTypeConfiguration<Room>
{
    public void Configure(EntityTypeBuilder<Room> builder)
    {
        builder.ToTable("Rooms", "dbo", table =>
            table.HasCheckConstraint("CK_Rooms_Capacity", "Capacity > 0"));
        builder.HasKey(x => x.RoomId);
        builder.Property(x => x.RoomId).HasColumnType("uniqueidentifier").HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(x => x.Code).HasColumnType("nvarchar(30)").IsRequired();
        builder.Property(x => x.Name).HasColumnType("nvarchar(150)").IsRequired();
        builder.Property(x => x.Capacity).HasColumnType("int").IsRequired();
        builder.Property(x => x.Description).HasColumnType("nvarchar(2000)");
        builder.Property(x => x.IsActive).HasColumnType("bit").HasDefaultValue(true).ValueGeneratedNever();
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.HasIndex(x => x.Code, "UX_Rooms_Code").IsUnique();
    }
}
