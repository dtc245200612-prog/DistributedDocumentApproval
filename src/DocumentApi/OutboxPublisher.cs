using RabbitMQ.Client;
using System.Text;
public sealed class OutboxPublisher(DocumentStore store, IConfiguration config, ILogger<OutboxPublisher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var items=store.PendingEvents();
                if (items.Count>0)
                {
                    var factory=new ConnectionFactory { HostName=config["RabbitMq:Host"]??"localhost", UserName=config["RabbitMq:User"]??"demo", Password=config["RabbitMq:Password"]??"demo-local" };
                    await using var connection=await factory.CreateConnectionAsync(ct);
                    await using var channel=await connection.CreateChannelAsync(new CreateChannelOptions(true,true),ct);
                    await channel.QueueDeclareAsync("document.events",true,false,false,cancellationToken:ct);
                    foreach(var item in items)
                    {
                        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
                        timeout.CancelAfter(TimeSpan.FromSeconds(10));
                        var props=new BasicProperties { Persistent=true, ContentType="application/json", MessageId=item.Id };
                        await channel.BasicPublishAsync("","document.events",true,props,Encoding.UTF8.GetBytes(item.Payload),timeout.Token);
                        store.MarkPublished(item.Id);
                        logger.LogInformation("Published event {EventId}",item.Id);
                    }
                }
            }
            catch(OperationCanceledException) when(ct.IsCancellationRequested) { break; }
            catch(Exception ex) { logger.LogWarning(ex,"RabbitMQ unavailable; will retry pending events"); }
            await Task.Delay(TimeSpan.FromSeconds(3),ct);
        }
    }
}
