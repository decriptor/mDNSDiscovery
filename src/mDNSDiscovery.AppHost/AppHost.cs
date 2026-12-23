var builder = DistributedApplication.CreateBuilder(args);

builder.AddDotnetProject("mdnswebapp", "../mDNSDiscovery.WebApp/mDNSDiscovery.WebApp.csproj");

builder.Build().Run();
