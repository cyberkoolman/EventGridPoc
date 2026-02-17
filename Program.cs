using Microsoft.Extensions.Configuration;
using EventGridPoC.Services;

namespace EventGridPoC;

class Program
{
    static async Task Main(string[] args)
    {
        Console.WriteLine("╔════════════════════════════════════════════════════════╗");
        Console.WriteLine("║   Azure Event Grid - Proof of Concept (PoC)           ║");
        Console.WriteLine("║   .NET 8 Console Application                          ║");
        Console.WriteLine("╚════════════════════════════════════════════════════════╝");

        // Load configuration
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile("appsettings.local.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var topicEndpoint = configuration["EventGrid:TopicEndpoint"] 
            ?? throw new InvalidOperationException("TopicEndpoint not configured");
        var topicKey = configuration["EventGrid:TopicKey"] 
            ?? throw new InvalidOperationException("TopicKey not configured");
        var namespaceEndpoint = configuration["EventGrid:NamespaceEndpoint"] ?? "";
        var topicName = configuration["EventGrid:TopicName"] ?? "";
        var subscriptionName = configuration["EventGrid:SubscriptionName"] ?? "";

        // Display menu
        while (true)
        {
            Console.WriteLine("\n" + new string('─', 60));
            Console.WriteLine("Select an option:");
            Console.WriteLine("  1. Publish EventGridEvent (single)");
            Console.WriteLine("  2. Publish EventGridEvent (batch)");
            Console.WriteLine("  3. Publish CloudEvent (single)");
            Console.WriteLine("  4. Publish CloudEvent (batch)");
            Console.WriteLine("  5. Test error handling");
            Console.WriteLine("  6. Send event to Namespace (single)");
            Console.WriteLine("  7. Send events to Namespace (batch)");
            Console.WriteLine("  8. Receive events from Namespace");
            Console.WriteLine("  9. Run all publishing demos");
            Console.WriteLine("  0. Exit");
            Console.WriteLine(new string('─', 60));
            Console.Write("Enter your choice: ");

            var choice = Console.ReadLine();

            try
            {
                switch (choice)
                {
                    case "1":
                    case "2":
                    case "3":
                    case "4":
                    case "5":
                    case "9":
                        await RunPublisherDemos(choice, topicEndpoint, topicKey);
                        break;

                    case "6":
                    case "7":
                    case "8":
                        if (string.IsNullOrEmpty(namespaceEndpoint))
                        {
                            Console.WriteLine("\n⚠ Namespace endpoint not configured in appsettings.json");
                            Console.WriteLine("Namespace features require Event Grid Namespace setup.");
                            break;
                        }
                        await RunNamespaceDemos(choice, namespaceEndpoint, topicName, subscriptionName, topicKey);
                        break;

                    case "0":
                        Console.WriteLine("\nExiting... Goodbye! 👋");
                        return;

                    default:
                        Console.WriteLine("\n⚠ Invalid choice. Please try again.");
                        break;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"\n✗ An error occurred: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
            }

            Console.WriteLine("\nPress any key to continue...");
            Console.ReadKey();
            Console.Clear();
        }
    }

    static async Task RunPublisherDemos(string choice, string endpoint, string key)
    {
        var publisher = new EventGridPublisher(endpoint, key);

        switch (choice)
        {
            case "1":
                await publisher.PublishEventGridEventAsync();
                break;
            case "2":
                await publisher.PublishEventGridEventBatchAsync();
                break;
            case "3":
                await publisher.PublishCloudEventAsync();
                break;
            case "4":
                await publisher.PublishCloudEventBatchAsync();
                break;
            case "5":
                await publisher.DemonstrateErrorHandlingAsync();
                break;
            case "9":
                await publisher.PublishEventGridEventAsync();
                await Task.Delay(500);
                await publisher.PublishEventGridEventBatchAsync();
                await Task.Delay(500);
                await publisher.PublishCloudEventAsync();
                await Task.Delay(500);
                await publisher.PublishCloudEventBatchAsync();
                break;
        }
    }

    static async Task RunNamespaceDemos(
        string choice, 
        string namespaceEndpoint, 
        string topicName, 
        string subscriptionName, 
        string key)
    {
        var namespaceService = new EventGridNamespaceService(
            namespaceEndpoint, 
            topicName, 
            subscriptionName, 
            key);

        switch (choice)
        {
            case "6":
                await namespaceService.SendEventAsync();
                break;
            case "7":
                await namespaceService.SendEventBatchAsync();
                break;
            case "8":
                Console.Write("Enter max events to receive (default 5): ");
                var input = Console.ReadLine();
                int maxEvents = int.TryParse(input, out var result) ? result : 5;
                await namespaceService.ReceiveAndProcessEventsAsync(maxEvents);
                break;
        }
    }
}
