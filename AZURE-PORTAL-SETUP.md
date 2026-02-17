# Azure Event Grid Setup - Azure Portal Guide

This guide shows how to create Event Grid resources using the Azure Portal (for users who prefer GUI over CLI).

## Option 1: Basic Setup (Topic Only)

### Step 1: Create Resource Group

1. Go to [Azure Portal](https://portal.azure.com)
2. Search for "Resource groups" in the top search bar
3. Click **+ Create**
4. Fill in:
   - **Subscription**: Select your subscription
   - **Resource group**: `rg-eventgrid-poc`
   - **Region**: `East US` (or your preferred region)
5. Click **Review + create** → **Create**

### Step 2: Create Event Grid Topic

1. In the search bar, type "Event Grid Topics"
2. Click **+ Create**
3. Fill in:
   - **Subscription**: Your subscription
   - **Resource group**: `rg-eventgrid-poc`
   - **Name**: `topic-eventgrid-poc`
   - **Region**: `East US` (same as resource group)
4. Click **Review + create** → **Create**
5. Wait for deployment to complete (~1 minute)

### Step 3: Get Topic Credentials

1. Go to your Event Grid Topic (`topic-eventgrid-poc`)
2. Copy the **Topic Endpoint**:
   - Click **Overview**
   - Find "Topic Endpoint" (looks like: `https://topic-eventgrid-poc.eastus-1.eventgrid.azure.net/api/events`)
   - Click the copy icon
3. Copy the **Access Key**:
   - Click **Access keys** in the left menu
   - Copy **Key 1** value

### Step 4: Configure Application

Update your `appsettings.json`:

```json
{
  "EventGrid": {
    "TopicEndpoint": "paste-your-topic-endpoint-here",
    "TopicKey": "paste-your-key-1-here",
    "NamespaceEndpoint": "",
    "TopicName": "",
    "SubscriptionName": ""
  }
}
```

**You're done!** You can now run the application and use options 1-5.

---

## Option 2: Full Setup (Topic + Namespace)

Complete **Option 1** first, then continue:

### Step 5: Create Event Grid Namespace

1. Search for "Event Grid Namespaces" in the Azure Portal
2. Click **+ Create**
3. Fill in:
   - **Subscription**: Your subscription
   - **Resource group**: `rg-eventgrid-poc`
   - **Name**: `egns-eventgrid-poc`
   - **Region**: `East US`
4. On the **Networking** tab:
   - Leave defaults (Public access enabled)
5. On the **Advanced** tab:
   - Enable **Topic Spaces**
6. Click **Review + create** → **Create**
7. Wait for deployment to complete (~2-3 minutes)

### Step 6: Create Namespace Topic

1. Go to your Event Grid Namespace (`egns-eventgrid-poc`)
2. In the left menu, click **Topics** under **Entities**
3. Click **+ Topic**
4. Fill in:
   - **Name**: `employees`
   - Leave other settings as default
5. Click **Create**

### Step 7: Create Topic Subscription

1. Still in your namespace, click on the **employees** topic
2. Click **+ Subscription**
3. Fill in:
   - **Name**: `employees-sub`
   - **Delivery mode**: Select **Queue**
   - **Lock duration**: 60 seconds (default)
   - **Max delivery count**: 10 (default)
4. Click **Create**

### Step 8: Get Namespace Credentials

1. Go back to your Event Grid Namespace overview
2. Copy the **Namespace Endpoint**:
   - Find "Topics endpoint" in the Essentials section
   - It looks like: `https://egns-eventgrid-poc.eastus-1.eventgrid.azure.net`
   - Copy the full URL
3. Copy the **Access Key**:
   - Click **Access keys** in the left menu
   - Copy **Key 1** value

### Step 9: Configure Application (Full)

Update your `appsettings.json`:

```json
{
  "EventGrid": {
    "TopicEndpoint": "your-topic-endpoint-from-step-3",
    "TopicKey": "your-topic-key-from-step-3",
    "NamespaceEndpoint": "https://egns-eventgrid-poc.eastus-1.eventgrid.azure.net",
    "TopicName": "employees",
    "SubscriptionName": "employees-sub"
  }
}
```

**You're done!** You can now run the application and use all options 1-9.

---

## Monitoring Your Events

### View Metrics

1. Go to your Event Grid Topic or Namespace
2. Click **Metrics** in the left menu
3. Click **Add metric**
4. Select metrics:
   - **Publish Success Count** - Events successfully published
   - **Publish Failed Count** - Failed publishes
   - **Delivery Success Count** - Events successfully delivered
   - **Delivery Failed Count** - Failed deliveries

### View Logs

1. Go to your Event Grid Topic
2. Click **Diagnostic settings** in the left menu
3. Click **+ Add diagnostic setting**
4. Give it a name: `event-grid-logs`
5. Check:
   - **DeliveryFailures**
   - **PublishFailures**
6. Select destination (e.g., Log Analytics workspace)
7. Click **Save**

---

## Testing the Setup

### Quick Test - Topic

After completing Option 1:

1. Run the application: `dotnet run`
2. Select option **1** (Publish EventGridEvent single)
3. You should see: `✓ Published EventGridEvent for Order: [guid]`

### Quick Test - Namespace

After completing Option 2:

1. Run the application
2. Select option **6** (Send event to Namespace)
3. You should see: `✓ Sent event to namespace topic`
4. Select option **8** (Receive events from Namespace)
5. You should see your event received and acknowledged

---

## Troubleshooting

### Cannot find Event Grid Namespaces

**Issue**: "Event Grid Namespaces" not available in search

**Solution**: Namespaces are a newer feature. Ensure:
- Your subscription has access to the latest Event Grid features
- You're searching for "Event Grid Namespaces" (with an 's')
- Your region supports namespaces (try East US, West US 2, North Europe)

### Access Denied / 403 Error

**Issue**: `✗ Authorization failed - check RBAC permissions`

**Solution**:
1. Go to your Event Grid Topic
2. Click **Access control (IAM)**
3. Click **+ Add** → **Add role assignment**
4. Select **Event Grid Data Sender**
5. Click **Next**
6. Click **+ Select members**
7. Search for and select your user account
8. Click **Review + assign**

### Events Not Appearing

**Issue**: Published events but can't see them in namespace

**Solution**:
- Events in namespaces are pulled, not pushed
- Use option 8 to explicitly receive them
- Check that you're sending to the correct topic name
- Verify namespace endpoint is correct in appsettings.json

---

## Clean Up

When you're done testing:

1. Go to **Resource groups**
2. Select `rg-eventgrid-poc`
3. Click **Delete resource group**
4. Type the resource group name to confirm
5. Click **Delete**

This removes all resources and stops billing.

---

## Cost Information

**Event Grid Pricing** (as of 2024):
- First 100,000 operations/month: **Free**
- Additional operations: ~$0.60 per million

For this PoC, you'll likely stay within the free tier. Total cost: **$0**

**Learn more**: [Event Grid Pricing](https://azure.microsoft.com/pricing/details/event-grid/)
