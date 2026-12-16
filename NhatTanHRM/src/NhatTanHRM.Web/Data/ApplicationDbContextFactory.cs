using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace NhatTanHRM.Data;

public sealed class ApplicationDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args)
    {
        var basePath = Directory.GetCurrentDirectory();
        if (File.Exists(Path.Combine(basePath, "src", "NhatTanHRM.Web", "appsettings.json"))) basePath = Path.Combine(basePath, "src", "NhatTanHRM.Web");
        var environment=Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")??Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")??"Development";
        var settings=new ConfigurationBuilder().SetBasePath(basePath).AddJsonFile("appsettings.json",optional:false)
            .AddJsonFile("appsettings."+environment+".json",optional:true);
        if(environment=="Development")settings.AddUserSecrets(typeof(ApplicationDbContext).Assembly,optional:true);
        var configuration=settings.AddEnvironmentVariables().Build();
        var connection = configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Thiếu DefaultConnection.");
        NhatTanHRM.Services.DatabaseStartupStatus.RequireHrmDatabase(connection);
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options;
        return new ApplicationDbContext(options, new Microsoft.AspNetCore.Http.HttpContextAccessor());
    }
}
