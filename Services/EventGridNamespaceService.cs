using Azure;
using Azure.Messaging;
using Azure.Messaging.EventGrid.Namespaces;
using EventGridPoC.Models;

namespace EventGridPoC.Services;

public class EventGridNamespaceService
{
    private readonly EventGridSenderClient _senderClient;
    private readonly EventGridReceiverClient _receiverClient;

    public EventGridNamespaceService(
        string namespaceEndpoint, 
        string topicName, 
        string subscriptionName, 
        string key)
    {
        var credential = new AzureKeyCredential(key);

        _senderClient = new EventGridSenderClient(
            new Uri(namespaceEndpoint),
            topicName,
            credential);

        _receiverClient = new EventGridReceiverClient(
            new Uri(namespaceEndpoint),
            topicName,
            subscriptionName,
            credential);
    }

    /// <summary>
    /// Send a single event to namespace topic
    /// </summary>
    public async Task SendEventAsync()
    {
        Console.WriteLine("\n=== Sending Event to Namespace Topic ===");
        
        var employeeData = new EmployeeData
        {
            EmployeeId = Guid.NewGuid().ToString(),
            Name = "Charlie Anderson",
            Department = "Sales",
            Age = 32
        };

        CloudEvent cloudEvent = new(
            "employee_source",
            "Employee.Created",
            BinaryData.FromObjectAsJson(employeeData),
            "application/json")
        {
            Id = Guid.NewGuid().ToString(),
            Time = DateTimeOffset.UtcNow
        };

        try
        {
            await _senderClient.SendAsync(cloudEvent);
            Console.WriteLine($"✓ Sent event to namespace topic for Employee: {employeeData.EmployeeId}");
        }
        catch (RequestFailedException ex)
        {
            Console.WriteLine($"✗ Error sending event: {ex.Status} - {ex.Message}");
        }
    }

    /// <summary>
    /// Send multiple events in a batch to namespace topic
    /// </summary>
    public async Task SendEventBatchAsync()
    {
        Console.WriteLine("\n=== Sending Event Batch to Namespace Topic ===");
        
        var events = new[]
        {
            new CloudEvent("employee_source", "Employee.Created", 
                BinaryData.FromObjectAsJson(new EmployeeData 
                { 
                    EmployeeId = "E100", 
                    Name = "David Lee",
                    Department = "IT",
                    Age = 27
                }),
                "application/json")
            {
                Id = Guid.NewGuid().ToString(),
                Time = DateTimeOffset.UtcNow
            },
            new CloudEvent("employee_source", "Employee.Updated", 
                BinaryData.FromObjectAsJson(new EmployeeData 
                { 
                    EmployeeId = "E101", 
                    Name = "Emma White",
                    Department = "HR",
                    Age = 29
                }),
                "application/json")
            {
                Id = Guid.NewGuid().ToString(),
                Time = DateTimeOffset.UtcNow
            }
        };

        try
        {
            await _senderClient.SendAsync(events);
            Console.WriteLine($"✓ Sent batch of {events.Length} events to namespace topic");
        }
        catch (RequestFailedException ex)
        {
            Console.WriteLine($"✗ Error sending batch: {ex.Status} - {ex.Message}");
        }
    }

    /// <summary>
    /// Receive and process events from namespace subscription
    /// </summary>
    public async Task ReceiveAndProcessEventsAsync(int maxEvents = 5)
    {
        Console.WriteLine($"\n=== Receiving Events from Namespace Subscription (max: {maxEvents}) ===");
        
        try
        {
            ReceiveResult result = await _receiverClient.ReceiveAsync(maxEvents: maxEvents);

            if (!result.Details.Any())
            {
                Console.WriteLine("No events available to receive");
                return;
            }

            Console.WriteLine($"Received {result.Details.Count} event(s)");

            List<string> lockTokensToAck = new();
            List<string> lockTokensToRelease = new();
            List<string> lockTokensToReject = new();

            foreach (ReceiveDetails detail in result.Details)
            {
                CloudEvent cloudEvent = detail.Event;
                string lockToken = detail.BrokerProperties.LockToken;
                int deliveryCount = detail.BrokerProperties.DeliveryCount;

                Console.WriteLine($"\n  Event ID: {cloudEvent.Id}");
                Console.WriteLine($"  Type: {cloudEvent.Type}");
                Console.WriteLine($"  Source: {cloudEvent.Source}");
                Console.WriteLine($"  Delivery Count: {deliveryCount}");
                Console.WriteLine($"  Data: {cloudEvent.Data}");

                try
                {
                    // Simulate processing
                    await ProcessEventAsync(cloudEvent);
                    
                    // Successfully processed - acknowledge
                    lockTokensToAck.Add(lockToken);
                    Console.WriteLine($"  ✓ Processed successfully - will acknowledge");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"  ✗ Processing failed: {ex.Message}");
                    
                    // If failed multiple times, reject (dead letter)
                    if (deliveryCount >= 3)
                    {
                        lockTokensToReject.Add(lockToken);
                        Console.WriteLine($"  → Will reject (dead letter) - delivery count: {deliveryCount}");
                    }
                    else
                    {
                        lockTokensToRelease.Add(lockToken);
                        Console.WriteLine($"  → Will release for retry");
                    }
                }
            }

            // Acknowledge successfully processed events
            if (lockTokensToAck.Any())
            {
                await _receiverClient.AcknowledgeAsync(lockTokensToAck);
                Console.WriteLine($"\n✓ Acknowledged {lockTokensToAck.Count} event(s)");
            }

            // Release events for retry
            if (lockTokensToRelease.Any())
            {
                await _receiverClient.ReleaseAsync(lockTokensToRelease);
                Console.WriteLine($"↻ Released {lockTokensToRelease.Count} event(s) for retry");
            }

            // Reject events (send to dead letter)
            if (lockTokensToReject.Any())
            {
                await _receiverClient.RejectAsync(lockTokensToReject);
                Console.WriteLine($"✗ Rejected {lockTokensToReject.Count} event(s) to dead letter");
            }
        }
        catch (RequestFailedException ex)
        {
            Console.WriteLine($"✗ Error receiving events: {ex.Status} - {ex.Message}");
        }
    }

    private async Task ProcessEventAsync(CloudEvent cloudEvent)
    {
        // Simulate event processing
        await Task.Delay(100);
        
        // Simulate random failures for demonstration
        if (Random.Shared.Next(0, 10) < 2) // 20% failure rate
        {
            throw new Exception("Simulated processing failure");
        }
    }
}
