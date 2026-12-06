using Eelarveanaluutik.Worker;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddImportWorker(builder.Configuration);

var host = builder.Build();
host.Run();
