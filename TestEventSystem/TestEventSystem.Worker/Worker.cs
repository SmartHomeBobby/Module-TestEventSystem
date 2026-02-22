using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Cronos;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MQTTnet;
using MQTTnet.Client;

namespace TestEventSystem.Worker;

public class MqttWorker : BackgroundService
{
    private readonly ILogger<MqttWorker> _logger;
    private readonly MqttConfig _config;
    private readonly IMqttClient _mqttClient;
    private readonly CronExpression _cronExpression;
    private readonly MqttClientOptions _mqttOptions;

    public MqttWorker(ILogger<MqttWorker> logger, IOptions<MqttConfig> config)
    {
        _logger = logger;
        _config = config.Value;

        _cronExpression = CronExpression.Parse(_config.PublishCron, CronFormat.IncludeSeconds);

        var factory = new MqttFactory();
        _mqttClient = factory.CreateMqttClient();

        var optionsBuilder = new MqttClientOptionsBuilder()
            .WithClientId(_config.ClientId)
            .WithTcpServer(_config.Server, _config.Port)
            .WithCleanSession();

        if (!string.IsNullOrEmpty(_config.Username) && !string.IsNullOrEmpty(_config.Password))
        {
            optionsBuilder.WithCredentials(_config.Username, _config.Password);
        }

        _mqttOptions = optionsBuilder.Build();

        _mqttClient.ApplicationMessageReceivedAsync += e =>
        {
            var topic = e.ApplicationMessage.Topic;
            var payload = Encoding.UTF8.GetString(e.ApplicationMessage.PayloadSegment);
            _logger.LogInformation(
                "Received MQTT event on topic '{Topic}': {Payload}",
                topic,
                payload
            );
            return Task.CompletedTask;
        };

        _mqttClient.DisconnectedAsync += async e =>
        {
            _logger.LogWarning("Disconnected from MQTT server. Reason: {Reason}", e.Reason);
            await Task.Delay(TimeSpan.FromSeconds(5));
            try
            {
                await ConnectAndSubscribeAsync(CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Reconnection failed.");
            }
        };
    }

    private async Task ConnectAndSubscribeAsync(CancellationToken cancellationToken)
    {
        if (!_mqttClient.IsConnected)
        {
            _logger.LogInformation(
                "Connecting to MQTT server at {Server}:{Port}...",
                _config.Server,
                _config.Port
            );
            await _mqttClient.ConnectAsync(_mqttOptions, cancellationToken);
            _logger.LogInformation("Connected successfully.");

            if (!string.IsNullOrEmpty(_config.SubscribeTopic))
            {
                var subscribeOptions = new MqttFactory()
                    .CreateSubscribeOptionsBuilder()
                    .WithTopicFilter(f => f.WithTopic(_config.SubscribeTopic))
                    .Build();

                await _mqttClient.SubscribeAsync(subscribeOptions, cancellationToken);
                _logger.LogInformation("Subscribed to topic '{Topic}'.", _config.SubscribeTopic);
            }
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await ConnectAndSubscribeAsync(stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            var nextOccurrence = _cronExpression.GetNextOccurrence(DateTime.UtcNow);
            if (nextOccurrence.HasValue)
            {
                var delay = nextOccurrence.Value - DateTime.UtcNow;
                if (delay > TimeSpan.Zero)
                {
                    await Task.Delay(delay, stoppingToken);
                }

                if (!stoppingToken.IsCancellationRequested)
                {
                    await PublishEventAsync(stoppingToken);
                }
            }
            else
            {
                // No more occurrences (should not happen with regular cron)
                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            }
        }
    }

    private async Task PublishEventAsync(CancellationToken cancellationToken)
    {
        if (!_mqttClient.IsConnected)
        {
            _logger.LogWarning("Cannot publish event. MQTT client is not connected.");
            return;
        }

        var messagePayload =
            $"{{\"timestamp\": \"{DateTime.UtcNow:O}\", \"action\": \"cron_event\"}}";
        var message = new MqttApplicationMessageBuilder()
            .WithTopic(_config.PublishTopic)
            .WithPayload(messagePayload)
            .WithQualityOfServiceLevel(MQTTnet.Protocol.MqttQualityOfServiceLevel.AtLeastOnce)
            .WithRetainFlag(false)
            .Build();

        _logger.LogInformation(
            "Publishing event to topic '{Topic}': {Payload}",
            _config.PublishTopic,
            messagePayload
        );
        await _mqttClient.PublishAsync(message, cancellationToken);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_mqttClient != null && _mqttClient.IsConnected)
        {
            var disconnectOptions = new MqttFactory()
                .CreateClientDisconnectOptionsBuilder()
                .Build();
            await _mqttClient.DisconnectAsync(disconnectOptions, cancellationToken);
            _logger.LogInformation("Disconnected from MQTT server.");
        }

        await base.StopAsync(cancellationToken);
    }
}
