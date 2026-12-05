using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace MedicalApi.Data;

public sealed class MedicalDbContextFactory : IDesignTimeDbContextFactory<MedicalDbContext>
{
    public MedicalDbContext CreateDbContext(string[] args)
    {
        var config = new ConfigurationBuilder()
            .AddUserSecrets<MedicalDbContextFactory>(optional: true)
            .AddEnvironmentVariables()
            .Build();
        var connection = config.GetConnectionString("MedicalDb")
            ?? "Host=localhost;Database=medical_api;Username=postgres";
        return new MedicalDbContext(new DbContextOptionsBuilder<MedicalDbContext>().UseNpgsql(connection).Options);
    }
}
