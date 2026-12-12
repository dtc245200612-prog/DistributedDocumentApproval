using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text.Json;
using Shared;
public sealed class EventConsumer(NotificationStore store,IConfiguration config,ILogger<EventConsumer> logger): BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while(!ct.IsCancellationRequested)
        {
            try
            {
                var factory=new ConnectionFactory { HostName=config["RabbitMq:Host"]??"localhost",UserName=config["RabbitMq:User"]??"demo",Password=config["RabbitMq:Password"]??"demo-local",AutomaticRecoveryEnabled=false };
                await using var connection=await factory.CreateConnectionAsync(ct);
                await using var channel=await connection.CreateChannelAsync(cancellationToken:ct);
                await channel.QueueDeclareAsync("document.events",true,false,false,cancellationToken:ct);
                await channel.BasicQosAsync(0,1,false,ct);
                var consumer=new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync+=async (_,args)=>
                {
                    DocumentEvent? evt;
                    try { evt=JsonSerializer.Deserialize<DocumentEvent>(args.Body.Span); if(evt is null || string.IsNullOrEmpty(evt.EventId) || string.IsNullOrEmpty(evt.Creator) || string.IsNullOrEmpty(evt.Approver)) throw new JsonException("Invalid event"); }
                    catch(JsonException ex) { logger.LogError(ex,"Invalid event discarded"); await channel.BasicRejectAsync(args.DeliveryTag,false,ct); return; }
                    try { store.Save(evt); }
                    catch(Exception ex) { logger.LogError(ex,"Cannot save notification; retrying"); await Task.Delay(2000,ct); await channel.BasicNackAsync(args.DeliveryTag,false,true,ct); return; }
                    await channel.BasicAckAsync(args.DeliveryTag,false,ct);
                    logger.LogInformation("Consumed {EventId}",evt.EventId);
                };
                await channel.BasicConsumeAsync("document.events",false,consumer,cancellationToken:ct);
                while(connection.IsOpen && channel.IsOpen && !ct.IsCancellationRequested) await Task.Delay(1000,ct);
            }
            catch(OperationCanceledException) when(ct.IsCancellationRequested) { break; }
            catch(Exception ex) { logger.LogWarning(ex,"Consumer reconnecting"); }
            await Task.Delay(3000,ct);
        }
    }
}
