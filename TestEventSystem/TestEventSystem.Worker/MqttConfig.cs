namespace TestEventSystem.Worker;

public class MqttConfig
{
    public string Server { get; set; } = "mosquitto";
    public int Port { get; set; } = 1883;
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string PublishTopic { get; set; } = "events/test";
    public string PublishCron { get; set; } = "*/10 * * * * *";
    public string SubscribeTopic { get; set; } = "events/other";
    public string ClientId { get; set; } = Guid.NewGuid().ToString();
}
