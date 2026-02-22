using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TestEventSystem.Worker;

var host = Host.CreateDefaultBuilder(args)
    .ConfigureAppConfiguration(
        (hostingContext, config) =>
        {
            config.AddEnvironmentVariables(prefix: "TestEventSystem_");
        }
    )
    .ConfigureServices(
        (hostContext, services) =>
        {
            services.Configure<MqttConfig>(hostContext.Configuration.GetSection("Mqtt"));
            services.AddHostedService<MqttWorker>();
        }
    )
    .Build();

host.Run();
