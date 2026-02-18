using Azure.Messaging.ServiceBus;
using System.Text.Json;

namespace EventGridPoC.Services;

/// <summary>
/// Demonstrates the Event Grid → Service Bus → Function App pattern.
///
/// WHY THIS PATTERN?
/// Event Grid Custom Topics cannot push to Function Apps behind private endpoints
/// because Event Grid's push delivery requires a publicly reachable HTTP endpoint.
/// 
/// SOLUTION: Configure an Event Grid subscription with a Service Bus queue as its
/// endpoint. Service Bus supports private endpoints, and Azure Functions can consume
/// messages from Service Bus via a Service Bus trigger — entirely within a VNet.
///
/// FLOW:
///   Publisher → Event Grid Topic → [EG Subscription] → Service Bus Queue
///                                                             ↓
///                                              Function App (Service Bus trigger)
///                                              (all private, no public exposure)
/// </summary>
public class ServiceBusService
{
    private readonly ServiceBusSender _sender;
    private readonly ServiceBusReceiver _receiver;
    private readonly string _queueName;

    public ServiceBusService(string connectionString, string queueName)
    {
        _queueName = queueName;
        var client = new ServiceBusClient(connectionString);
        _sender = client.CreateSender(queueName);
        _receiver = client.CreateReceiver(queueName);
    }

    /// <summary>
    /// Simulates what Event Grid does when forwarding to Service Bus:
    /// wraps the event payload as a Service Bus message with CloudEvent metadata.
    /// In production, this forwarding is automatic via an Event Grid subscription.
    /// </summary>
    public async Task SendEventAsMessageAsync()
    {
        Console.WriteLine($"\n=== [Pattern 3] Sending Event to Service Bus Queue: {_queueName} ===");
        Console.WriteLine("  (Simulates what Event Grid does when forwarding to Service Bus)");

        var eventPayload = new
        {
            specversion = "1.0",
            id = Guid.NewGuid().ToString(),
            source = "/orders/system",
            type = "Order.Created",
            datacontenttype = "application/json",
            subject = $"orders/{Guid.NewGuid()}",
            time = DateTimeOffset.UtcNow,
            data = new
            {
                orderId = Guid.NewGuid().ToString(),
                amount = 299.99m,
                customerName = "Private App Customer",
                status = "Created"
            }
        };

        var messageBody = BinaryData.FromObjectAsJson(eventPayload);
        var message = new ServiceBusMessage(messageBody)
        {
            ContentType = "application/cloudevents+json",
            Subject = eventPayload.type,
            MessageId = eventPayload.id
        };

        try
        {
            await _sender.SendMessageAsync(message);
            Console.WriteLine($"  ✓ Message sent to Service Bus queue '{_queueName}'");
            Console.WriteLine($"  ✓ MessageId: {message.MessageId}");
            Console.WriteLine($"  → In production: Event Grid subscription forwards here automatically");
        }
        catch (ServiceBusException ex)
        {
            Console.WriteLine($"  ✗ Service Bus error: {ex.Reason} - {ex.Message}");
        }
    }

    /// <summary>
    /// Sends a batch of events to Service Bus — mirrors Event Grid batch forwarding.
    /// </summary>
    public async Task SendEventBatchAsMessagesAsync()
    {
        Console.WriteLine($"\n=== [Pattern 3] Sending Event Batch to Service Bus Queue: {_queueName} ===");

        var orders = new[]
        {
            new { orderId = "ORD-001", amount = 150.00m, customerName = "Alice (Private)" },
            new { orderId = "ORD-002", amount = 275.50m, customerName = "Bob (Private)"   },
            new { orderId = "ORD-003", amount = 89.99m,  customerName = "Carol (Private)" }
        };

        using ServiceBusMessageBatch messageBatch = await _sender.CreateMessageBatchAsync();

        foreach (var order in orders)
        {
            var cloudEvent = new
            {
                specversion = "1.0",
                id = Guid.NewGuid().ToString(),
                source = "/orders/system",
                type = "Order.Created",
                datacontenttype = "application/json",
                time = DateTimeOffset.UtcNow,
                data = order
            };

            var msg = new ServiceBusMessage(BinaryData.FromObjectAsJson(cloudEvent))
            {
                ContentType = "application/cloudevents+json",
                Subject = "Order.Created",
                MessageId = cloudEvent.id
            };

            if (!messageBatch.TryAddMessage(msg))
            {
                Console.WriteLine("  ⚠ Batch full — message skipped (would send as separate batch in production)");
            }
        }

        try
        {
            await _sender.SendMessagesAsync(messageBatch);
            Console.WriteLine($"  ✓ Sent batch of {messageBatch.Count} messages to Service Bus queue '{_queueName}'");
        }
        catch (ServiceBusException ex)
        {
            Console.WriteLine($"  ✗ Service Bus error: {ex.Reason} - {ex.Message}");
        }
    }

    /// <summary>
    /// Simulates a private Function App consuming from Service Bus.
    /// In production this is a Function App with a ServiceBusTrigger — no HTTP endpoint needed.
    /// </summary>
    public async Task ReceiveAndProcessMessagesAsync(int maxMessages = 5)
    {
        Console.WriteLine($"\n=== [Pattern 3] Receiving Events from Service Bus Queue: {_queueName} ===");
        Console.WriteLine("  (Simulates a private Function App with ServiceBusTrigger)");

        try
        {
            var messages = await _receiver.ReceiveMessagesAsync(maxMessages, maxWaitTime: TimeSpan.FromSeconds(5));

            if (!messages.Any())
            {
                Console.WriteLine("  No messages available. Send some first (option A or B).");
                return;
            }

            Console.WriteLine($"  Received {messages.Count} message(s)\n");

            foreach (var message in messages)
            {
                Console.WriteLine($"  ── Message ──────────────────────────────");
                Console.WriteLine($"  MessageId    : {message.MessageId}");
                Console.WriteLine($"  Subject      : {message.Subject}");
                Console.WriteLine($"  DeliveryCount: {message.DeliveryCount}");
                Console.WriteLine($"  EnqueuedAt   : {message.EnqueuedTime:u}");

                try
                {
                    // Parse and display the CloudEvent payload
                    using var doc = JsonDocument.Parse(message.Body);
                    var root = doc.RootElement;
                    Console.WriteLine($"  EventType    : {(root.TryGetProperty("type", out var t) ? t : root.GetProperty("specversion"))}");
                    Console.WriteLine($"  EventSource  : {(root.TryGetProperty("source", out var s) ? s : "n/a")}");
                    if (root.TryGetProperty("data", out var data))
                        Console.WriteLine($"  Data         : {data}");

                    await SimulateProcessingAsync(message.MessageId);

                    // Complete = acknowledge (removes from queue)
                    await _receiver.CompleteMessageAsync(message);
                    Console.WriteLine($"  ✓ Completed (acknowledged)\n");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"  ✗ Processing failed: {ex.Message}");

                    if (message.DeliveryCount >= 3)
                    {
                        // Dead-letter after max retries
                        await _receiver.DeadLetterMessageAsync(message, "ProcessingFailed", ex.Message);
                        Console.WriteLine($"  → Dead-lettered after {message.DeliveryCount} attempts\n");
                    }
                    else
                    {
                        // Abandon = release for retry
                        await _receiver.AbandonMessageAsync(message);
                        Console.WriteLine($"  → Abandoned (will retry, attempt {message.DeliveryCount}/3)\n");
                    }
                }
            }
        }
        catch (ServiceBusException ex)
        {
            Console.WriteLine($"  ✗ Service Bus error: {ex.Reason} - {ex.Message}");
        }
    }

    private static async Task SimulateProcessingAsync(string messageId)
    {
        await Task.Delay(50);
        // 20% simulated failure rate for demonstration
        if (Random.Shared.Next(0, 10) < 2)
            throw new Exception($"Simulated downstream failure for {messageId}");
    }
}
