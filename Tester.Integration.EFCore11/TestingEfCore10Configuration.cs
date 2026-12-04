using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Azure10;

public partial class TestingEFCore11Configuration
{
    partial void InitializePartial(EntityTypeBuilder<TestingEFCore11> builder)
    {
        builder.Property(x => x.ShippingAddress).HasColumnName("ShippingAddress").HasColumnType("json").IsRequired();
    }
}