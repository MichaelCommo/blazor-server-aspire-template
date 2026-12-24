var builder = DistributedApplication.CreateBuilder(args);

// A volume of its own, named after this folder, so the schema and data survive restarts.
var postgres = builder.AddPostgres("postgres")
    .WithDataVolume()
    .AddDatabase("appdb");

var web = builder.AddDotnetProject("web", "../Project.Web/Project.Web.csproj")
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/alive")
    .WithReference(postgres)
    .WaitFor(postgres);

// Waits for the web app, which creates the tables before it answers its health check.
builder.AddDotnetProject("worker", "../Project.Worker/Project.Worker.csproj")
    .WithReference(postgres)
    .WaitFor(web);

builder.Build().Run();
