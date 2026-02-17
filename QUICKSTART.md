# Quick Start Cheat Sheet

## 🚀 Fast Track Setup (5 minutes)

### Prerequisites
```bash
# Check .NET version
dotnet --version  # Should be 8.0 or higher

# Login to Azure
az login
```

### Automated Setup (Recommended)
```bash
cd EventGridPoC
chmod +x setup-azure-resources.sh
./setup-azure-resources.sh
```

Follow the prompts and the script will:
- ✅ Create all Azure resources
- ✅ Display configuration values
- ✅ Optionally update appsettings.json

### Manual Setup
See [AZURE-PORTAL-SETUP.md](AZURE-PORTAL-SETUP.md) for step-by-step GUI instructions.

---

## 🎯 Running the Application

```bash
# Restore and run
dotnet restore
dotnet run
```

---

## 📋 Configuration Template

**appsettings.json** (Basic Setup)
```json
{
  "EventGrid": {
    "TopicEndpoint": "https://topic-eventgrid-poc.eastus-1.eventgrid.azure.net/api/events",
    "TopicKey": "your-key-here",
    "NamespaceEndpoint": "",
    "TopicName": "",
    "SubscriptionName": ""
  }
}
```

**appsettings.json** (Full Setup)
```json
{
  "EventGrid": {
    "TopicEndpoint": "https://topic-eventgrid-poc.eastus-1.eventgrid.azure.net/api/events",
    "TopicKey": "your-topic-key-here",
    "NamespaceEndpoint": "https://egns-eventgrid-poc.eastus-1.eventgrid.azure.net",
    "TopicName": "employees",
    "SubscriptionName": "employees-sub"
  }
}
```

---

## 🎮 Menu Options

| Option | Description | Requires |
|--------|-------------|----------|
| 1 | Publish EventGridEvent (single) | Topic |
| 2 | Publish EventGridEvent (batch) | Topic |
| 3 | Publish CloudEvent (single) | Topic |
| 4 | Publish CloudEvent (batch) | Topic |
| 5 | Test error handling | Topic |
| 6 | Send event to Namespace (single) | Namespace |
| 7 | Send events to Namespace (batch) | Namespace |
| 8 | Receive events from Namespace | Namespace |
| 9 | Run all publishing demos | Topic |
| 0 | Exit | - |

---

## 🧪 Testing Workflow

### Test Push Delivery (Topic)
1. Run application: `dotnet run`
2. Select option **9** (Run all demos)
3. Observe success messages
4. Check Azure Portal metrics

### Test Pull Delivery (Namespace)
1. Run application
2. Send events: Select option **6** or **7**
3. Receive events: Select option **8**
4. Observe acknowledgment/rejection logic

---

## 🔧 Common Commands

```bash
# Build project
dotnet build

# Run with watch (auto-reload on changes)
dotnet watch run

# Clean build artifacts
dotnet clean

# Restore packages
dotnet restore
```

---

## 🏷️ Azure CLI Quick Reference

```bash
# Set variables
export RG="rg-eventgrid-poc"
export TOPIC="topic-eventgrid-poc"
export NS="egns-eventgrid-poc"

# Check resources
az eventgrid topic show --name $TOPIC --resource-group $RG
az eventgrid namespace show --name $NS --resource-group $RG

# View metrics
az monitor metrics list \
  --resource "/subscriptions/$(az account show --query id -o tsv)/resourceGroups/$RG/providers/Microsoft.EventGrid/topics/$TOPIC" \
  --metric "PublishSuccessCount"

# Delete everything
az group delete --name $RG --yes --no-wait
```

---

## 🐛 Troubleshooting Quick Fixes

| Error | Quick Fix |
|-------|-----------|
| 401 Authentication | Check TopicKey/NamespaceKey in appsettings.json |
| 403 Authorization | Add "Event Grid Data Sender" role |
| "No events" | Send events first (option 6/7) before receiving (option 8) |
| Connection timeout | Verify endpoint URLs (include `https://`) |
| Invalid JSON | Validate appsettings.json syntax |

---

## 📊 Event Schema Quick Reference

### EventGridEvent
```csharp
new EventGridEvent(
    subject: "orders/12345",      // What the event is about
    eventType: "Order.Created",   // Event type
    dataVersion: "1.0",           // Schema version
    data: yourDataObject)         // Event payload
```

### CloudEvent (Recommended)
```csharp
new CloudEvent(
    source: "/orders/system",     // Event source
    type: "Order.Created",        // Event type
    data: yourDataObject)         // Event payload
{
    Subject = "orders/12345",     // Optional
    Id = Guid.NewGuid().ToString()
}
```

---

## 💰 Cost Estimate

**Free Tier**: First 100,000 operations/month

For this PoC (~100-1000 events):
- **Cost**: $0 (within free tier)
- **Estimated monthly**: $0

---

## 🧹 Cleanup

```bash
# Quick cleanup - delete everything
az group delete --name rg-eventgrid-poc --yes --no-wait
```

---

## 📚 Resources

- [Full README](README.md) - Detailed documentation
- [Azure Portal Setup](AZURE-PORTAL-SETUP.md) - GUI setup guide
- [Event Grid Docs](https://learn.microsoft.com/azure/event-grid/)
- [NuGet Package](https://www.nuget.org/packages/Azure.Messaging.EventGrid)
