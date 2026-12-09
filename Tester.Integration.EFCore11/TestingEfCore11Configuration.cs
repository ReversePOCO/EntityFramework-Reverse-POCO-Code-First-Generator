using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Azure10;

public partial class TestingEfCore11Configuration
{
    partial void InitializePartial(EntityTypeBuilder<TestingEfCore11> builder)
    {
        builder.Property(x => x.ShippingAddress).HasColumnName("ShippingAddress").HasColumnType("json").IsRequired();
    }
}