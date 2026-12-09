using Microsoft.EntityFrameworkCore;

namespace V11EfrpgTest;

public partial class V11EfrpgTestDbContext
{
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Car>().HasQueryFilter(p => p.CarMake != string.Empty);
    }
}

