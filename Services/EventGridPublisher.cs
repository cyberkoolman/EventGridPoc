using Azure;
using Azure.Messaging;
using Azure.Messaging.EventGrid;
using EventGridPoC.Models;

namespace EventGridPoC.Services;

public class EventGridPublisher
{
    private readonly EventGridPublisherClient _client;

    public EventGridPublisher(string endpoint, string key)
    {
        _client = new EventGridPublisherClient(
            new Uri(endpoint),
            new AzureKeyCredential(key));
    }

    /// <summary>
    /// Publish a single EventGridEvent
    /// </summary>
    public async Task PublishEventGridEventAsync()
    {
        Console.WriteLine("\n=== Publishing EventGridEvent (Azure Schema) ===");
        
        var orderData = new OrderData
        {
            OrderId = Guid.NewGuid().ToString(),
            Amount = 99.99m,
            CustomerName = "John Doe",
            OrderDate = DateTime.UtcNow,
            Status = "Created"
        };

        EventGridEvent egEvent = new(
            subject: $"orders/{orderData.OrderId}",
            eventType: "Order.Created",
            dataVersion: "1.0",
            data: orderData);

        try
        {
            await _client.SendEventAsync(egEvent);
            Console.WriteLine($"✓ Published EventGridEvent for Order: {orderData.OrderId}");
        }
        catch (RequestFailedException ex)
        {
            Console.WriteLine($"✗ Error publishing event: {ex.Status} - {ex.Message}");
        }
    }

    /// <summary>
    /// Publish multiple EventGridEvents in a batch
    /// </summary>
    public async Task PublishEventGridEventBatchAsync()
    {
        Console.WriteLine("\n=== Publishing EventGridEvent Batch ===");
        
        List<EventGridEvent> events = new()
        {
            new EventGridEvent(
                subject: "orders/001",
                eventType: "Order.Created",
                dataVersion: "1.0",
                data: new OrderData 
                { 
                    OrderId = "001", 
                    Amount = 149.99m, 
                    CustomerName = "Alice Smith",
                    OrderDate = DateTime.UtcNow 
                }),
            new EventGridEvent(
                subject: "orders/002",
                eventType: "Order.Created",
                dataVersion: "1.0",
                data: new OrderData 
                { 
                    OrderId = "002", 
                    Amount = 79.50m,
                    CustomerName = "Bob Johnson",
                    OrderDate = DateTime.UtcNow
                }),
            new EventGridEvent(
                subject: "inventory/item-100",
                eventType: "Inventory.Updated",
                dataVersion: "1.0",
                data: new InventoryData 
                { 
                    ItemId = "item-100", 
                    ItemName = "Widget A",
                    Quantity = 50,
                    Location = "Warehouse-1"
                })
        };

        try
        {
            await _client.SendEventsAsync(events);
            Console.WriteLine($"✓ Published batch of {events.Count} EventGridEvents");
        }
        catch (RequestFailedException ex)
        {
            Console.WriteLine($"✗ Error publishing batch: {ex.Status} - {ex.Message}");
        }
    }

    /// <summary>
    /// Publish a single CloudEvent (CNCF standard)
    /// </summary>
    public async Task PublishCloudEventAsync()
    {
        Console.WriteLine("\n=== Publishing CloudEvent (CNCF Schema) ===");
        
        var orderData = new OrderData
        {
            OrderId = Guid.NewGuid().ToString(),
            Amount = 199.99m,
            CustomerName = "Jane Wilson",
            OrderDate = DateTime.UtcNow,
            Status = "Created"
        };

        CloudEvent cloudEvent = new(
            source: "/orders/system",
            type: "Order.Created",
            data: BinaryData.FromObjectAsJson(orderData),
            dataContentType: "application/json")
        {
            Subject = $"orders/{orderData.OrderId}",
            Id = Guid.NewGuid().ToString(),
            Time = DateTimeOffset.UtcNow
        };

        try
        {
            await _client.SendEventAsync(cloudEvent);
            Console.WriteLine($"✓ Published CloudEvent for Order: {orderData.OrderId}");
        }
        catch (RequestFailedException ex)
        {
            Console.WriteLine($"✗ Error publishing CloudEvent: {ex.Status} - {ex.Message}");
        }
    }

    /// <summary>
    /// Publish multiple CloudEvents in a batch
    /// </summary>
    public async Task PublishCloudEventBatchAsync()
    {
        Console.WriteLine("\n=== Publishing CloudEvent Batch ===");
        
        List<CloudEvent> cloudEvents = new()
        {
            new CloudEvent(
                "/employees/hr-system",
                "Employee.Created",
                BinaryData.FromObjectAsJson(new EmployeeData 
                { 
                    EmployeeId = "E001", 
                    Name = "Alice Brown",
                    Department = "Engineering",
                    Age = 30
                }),
                "application/json")
            {
                Id = Guid.NewGuid().ToString(),
                Time = DateTimeOffset.UtcNow
            },
            new CloudEvent(
                "/employees/hr-system",
                "Employee.Created",
                BinaryData.FromObjectAsJson(new EmployeeData 
                { 
                    EmployeeId = "E002", 
                    Name = "Bob Davis",
                    Department = "Marketing",
                    Age = 28
                }),
                "application/json")
            {
                Id = Guid.NewGuid().ToString(),
                Time = DateTimeOffset.UtcNow
            }
        };

        try
        {
            await _client.SendEventsAsync(cloudEvents);
            Console.WriteLine($"✓ Published batch of {cloudEvents.Count} CloudEvents");
        }
        catch (RequestFailedException ex)
        {
            Console.WriteLine($"✗ Error publishing CloudEvent batch: {ex.Status} - {ex.Message}");
        }
    }

    /// <summary>
    /// Demonstrate error handling
    /// </summary>
    public async Task DemonstrateErrorHandlingAsync()
    {
        Console.WriteLine("\n=== Demonstrating Error Handling ===");
        
        try
        {
            var testEvent = new CloudEvent("/test", "Test.Event", BinaryData.FromObjectAsJson(new { Message = "Test" }), "application/json");
            await _client.SendEventAsync(testEvent);
            Console.WriteLine("✓ Test event published successfully");
        }
        catch (RequestFailedException ex) when (ex.Status == 401)
        {
            Console.WriteLine("✗ Authentication failed - check credentials");
        }
        catch (RequestFailedException ex) when (ex.Status == 403)
        {
            Console.WriteLine("✗ Authorization failed - check RBAC permissions");
        }
        catch (RequestFailedException ex) when (ex.Status == 413)
        {
            Console.WriteLine("✗ Payload too large - max 1MB per event, 1MB total batch");
        }
        catch (RequestFailedException ex)
        {
            Console.WriteLine($"✗ Event Grid error: {ex.Status} - {ex.Message}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"✗ Unexpected error: {ex.Message}");
        }
    }
}
