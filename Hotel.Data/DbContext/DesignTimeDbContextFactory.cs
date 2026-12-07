using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Hotel.Data;

public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<HotelDbContext>
{
    public HotelDbContext CreateDbContext(string[] args)
    {
        var cs = "Server=localhost;Database=hotel_db;User=root;Password=sihameajrad;";
        var options = new DbContextOptionsBuilder<HotelDbContext>()
            .UseMySql(cs, ServerVersion.AutoDetect(cs)).Options;
        return new HotelDbContext(options);
    }
}