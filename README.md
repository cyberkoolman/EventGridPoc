# Azure Event Grid - Proof of Concept (PoC)

A comprehensive .NET 8 console application demonstrating Azure Event Grid capabilities including:
- Publishing EventGridEvents (Azure schema)
- Publishing CloudEvents (CNCF standard)
- Namespace topics with pull delivery
- Event receiving and processing with acknowledgment/rejection
- **Event Grid → Service Bus → private Function App pattern** (production-grade private endpoint delivery)

## 📐 Architecture Guide

> **If your goal is secure delivery to private endpoints, read this first.**

See **[ARCHITECTURE.md](ARCHITECTURE.md)** for a full analysis of:
- Why Event Grid push delivery cannot reach private Function Apps
- Pattern 3: Event Grid Namespace pull model
- **Pattern 4 (recommended)**: Event Grid → Service Bus → Function App
- Managed Identity configuration, network diagram, and decision matrix

## Prerequisites

- .NET 8 SDK or later
- Azure subscription
- Azure CLI (optional, for setup)

## Project Structure

```
EventGridPoC/
├── EventGridPoC.csproj          # Project file with dependencies
├── Program.cs                    # Main application entry point
├── appsettings.json              # Configuration file (placeholders)
├── appsettings.local.json        # Local secrets — gitignored
├── ARCHITECTURE.md               # Private endpoint architecture guide
├── Models/
│   └── EventDataModels.cs        # Data models for events
└── Services/
    ├── EventGridPublisher.cs         # Push delivery (Custom Topics)
    ├── EventGridNamespaceService.cs  # Pull delivery (Namespaces)
    └── ServiceBusService.cs          # EG→SB→Func pattern (private endpoint)
```

## Features Demonstrated

### 1. Push Delivery (Topics)
- ✅ Single EventGridEvent publishing
- ✅ Batch EventGridEvent publishing
- ✅ Single CloudEvent publishing
- ✅ Batch CloudEvent publishing
- ✅ Comprehensive error handling

### 2. Pull Delivery (Namespaces)
- ✅ Send events to namespace topics
- ✅ Receive events from subscriptions
- ✅ Acknowledge processed events
- ✅ Release events for retry
- ✅ Reject events (dead letter)

### 3. Service Bus Bridge (Private Endpoint Pattern)
- ✅ Send events to Service Bus (simulating EG subscription forwarding)
- ✅ Batch send to Service Bus
- ✅ Receive/process with complete, abandon, dead-letter
- ✅ Demonstrates the private Function App consumer pattern



### Option 1: Quick Start (Basic Topic)

This is the simplest setup for testing push delivery.

**Step 1: Create Event Grid Topic**

```bash
# Set variables
RESOURCE_GROUP="rg-eventgrid-poc"
LOCATION="eastus"
TOPIC_NAME="topic-eventgrid-poc"

# Create resource group
az group create --name $RESOURCE_GROUP --location $LOCATION

# Create Event Grid topic
az eventgrid topic create \
  --name $TOPIC_NAME \
  --resource-group $RESOURCE_GROUP \
  --location $LOCATION
```

**Step 2: Get Topic Endpoint and Key**

```bash
# Get endpoint
TOPIC_ENDPOINT=$(az eventgrid topic show \
  --name $TOPIC_NAME \
  --resource-group $RESOURCE_GROUP \
  --query "endpoint" \
  --output tsv)

# Get access key
TOPIC_KEY=$(az eventgrid topic key list \
  --name $TOPIC_NAME \
  --resource-group $RESOURCE_GROUP \
  --query "key1" \
  --output tsv)

echo "Topic Endpoint: $TOPIC_ENDPOINT"
echo "Topic Key: $TOPIC_KEY"
```

**Step 3: Configure Application**

Update `appsettings.json`:

```json
{
  "EventGrid": {
    "TopicEndpoint": "<TOPIC_ENDPOINT from above>",
    "TopicKey": "<TOPIC_KEY from above>",
    "NamespaceEndpoint": "",
    "TopicName": "",
    "SubscriptionName": ""
  }
}
```

### Option 2: Full Setup (Topic + Namespace)

For testing both push and pull delivery patterns.

**Step 1: Create Event Grid Topic (same as Option 1)**

**Step 2: Create Event Grid Namespace**

```bash
NAMESPACE_NAME="egns-eventgrid-poc"
NAMESPACE_TOPIC_NAME="employees"
SUBSCRIPTION_NAME="employees-sub"

# Create namespace
az eventgrid namespace create \
  --name $NAMESPACE_NAME \
  --resource-group $RESOURCE_GROUP \
  --location $LOCATION \
  --topic-spaces-configuration "{state:Enabled}"

# Create namespace topic
az eventgrid namespace topic create \
  --namespace-name $NAMESPACE_NAME \
  --resource-group $RESOURCE_GROUP \
  --name $NAMESPACE_TOPIC_NAME

# Create subscription
az eventgrid namespace topic subscription create \
  --namespace-name $NAMESPACE_NAME \
  --resource-group $RESOURCE_GROUP \
  --topic-name $NAMESPACE_TOPIC_NAME \
  --name $SUBSCRIPTION_NAME \
  --delivery-mode Queue
```

**Step 3: Get Namespace Credentials**

```bash
# Get namespace endpoint
NAMESPACE_ENDPOINT=$(az eventgrid namespace show \
  --name $NAMESPACE_NAME \
  --resource-group $RESOURCE_GROUP \
  --query "topicsConfiguration.hostname" \
  --output tsv)

# Get access key
NAMESPACE_KEY=$(az eventgrid namespace key list \
  --namespace-name $NAMESPACE_NAME \
  --resource-group $RESOURCE_GROUP \
  --query "key1" \
  --output tsv)

echo "Namespace Endpoint: https://$NAMESPACE_ENDPOINT"
echo "Namespace Key: $NAMESPACE_KEY"
echo "Topic Name: $NAMESPACE_TOPIC_NAME"
echo "Subscription Name: $SUBSCRIPTION_NAME"
```

**Step 4: Configure Application**

Update `appsettings.json` with all values:

```json
{
  "EventGrid": {
    "TopicEndpoint": "<TOPIC_ENDPOINT>",
    "TopicKey": "<TOPIC_KEY>",
    "NamespaceEndpoint": "https://<NAMESPACE_ENDPOINT>",
    "TopicName": "employees",
    "SubscriptionName": "employees-sub"
  }
}
```

## Running the Application

**Step 1: Restore packages**

```bash
cd EventGridPoC
dotnet restore
```

**Step 2: Build**

```bash
dotnet build
```

**Step 3: Run**

```bash
dotnet run
```

## Usage

The application provides an interactive menu:

```
Select an option:
  1. Publish EventGridEvent (single)
  2. Publish EventGridEvent (batch)
  3. Publish CloudEvent (single)
  4. Publish CloudEvent (batch)
  5. Test error handling
  6. Send event to Namespace (single)
  7. Send events to Namespace (batch)
  8. Receive events from Namespace
  9. Run all publishing demos
  0. Exit
```

### Recommended Testing Flow

1. **Start with Option 9** - Run all publishing demos to see different event types
2. **Try Option 1-4** - Experiment with individual event publishing
3. **Test Namespace (if configured)**:
   - Use Option 6 or 7 to send events
   - Use Option 8 to receive and process them
   - Observe acknowledgment, release, and rejection behaviors
4. **Test Service Bus pattern (if configured)**:
   - Use Option A or B to send events to Service Bus (simulating EG forwarding)
   - Use Option C to receive — this simulates a private Function App consumer
   - See [ARCHITECTURE.md](ARCHITECTURE.md) for the full production setup

## Monitoring Events

### Azure Portal

1. Go to your Event Grid Topic in the Azure Portal
2. Navigate to **Metrics**
3. Add metrics:
   - Publish Succeeded
   - Publish Failed
   - Delivery Succeeded
   - Delivery Failed

### Azure CLI

```bash
# View topic metrics
az monitor metrics list \
  --resource "/subscriptions/<subscription-id>/resourceGroups/$RESOURCE_GROUP/providers/Microsoft.EventGrid/topics/$TOPIC_NAME" \
  --metric "PublishSuccessCount"
```

## Troubleshooting

### Authentication Errors (401)

```
✗ Authentication failed - check credentials
```

**Solution**: Verify your TopicKey or NamespaceKey in appsettings.json

### Authorization Errors (403)

```
✗ Authorization failed - check RBAC permissions
```

**Solution**: Ensure your Azure account has Event Grid Data Sender role:

```bash
az role assignment create \
  --assignee <your-user-id> \
  --role "EventGrid Data Sender" \
  --scope "/subscriptions/<subscription-id>/resourceGroups/$RESOURCE_GROUP/providers/Microsoft.EventGrid/topics/$TOPIC_NAME"
```

### Payload Too Large (413)

```
✗ Payload too large - max 1MB per event, 1MB total batch
```

**Solution**: Reduce event payload size or split into smaller batches

### No Events to Receive

When using namespace pull delivery, if you see "No events available to receive":
- First send events using Option 6 or 7
- Then receive them using Option 8
- Events expire after the configured TTL (default: 1 hour)

## Clean Up Resources

```bash
# Delete the entire resource group
az group delete --name $RESOURCE_GROUP --yes --no-wait
```

## Best Practices Demonstrated

1. ✅ **Use CloudEvents** - Industry standard, better for interoperability
2. ✅ **Batch events** - More efficient than sending one at a time
3. ✅ **Proper error handling** - Different handling for different error types
4. ✅ **Idempotent processing** - Handle duplicate delivery scenarios
5. ✅ **Dead letter handling** - Reject events after multiple failures
6. ✅ **Configuration management** - Externalized configuration

## Event Schemas Comparison

| Feature | EventGridEvent | CloudEvent |
|---------|----------------|------------|
| Standard | Azure-specific | CNCF standard |
| Interoperability | Azure only | Cross-platform |
| Required fields | subject, eventType, dataVersion, data | source, type |
| Recommended | Legacy scenarios | New implementations |

## Additional Resources

- [Azure Event Grid Documentation](https://learn.microsoft.com/azure/event-grid/)
- [CloudEvents Specification](https://cloudevents.io/)
- [NuGet Package](https://www.nuget.org/packages/Azure.Messaging.EventGrid)
- [GitHub Source](https://github.com/Azure/azure-sdk-for-net/tree/main/sdk/eventgrid/Azure.Messaging.EventGrid)

## License

This is a Proof of Concept for demonstration purposes.
