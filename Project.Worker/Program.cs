using Microsoft.EntityFrameworkCore;
using Project.Data;
using Project.Worker;

// The content root is this program's own folder: the Docker image starts it from the web app's, which has another appsettings.json.
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

builder.AddServiceDefaults();

var connectionString = builder.Configuration.GetConnectionString("appdb")
    ?? throw new InvalidOperationException("ConnectionStrings:appdb is not set.");
builder.Services.AddDbContextFactory<AppDbContext>(options => options.UseNpgsql(connectionString));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHostedService<ExampleJob>();

builder.Build().Run();
