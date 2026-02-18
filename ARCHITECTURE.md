# Architecture Decision: Secure Azure Event Grid Delivery to Private Endpoints

## Executive Summary

Azure Event Grid **Custom Topics cannot push events to Function Apps protected by private endpoints**.
This is a hard platform constraint, not a configuration issue.
The recommended production pattern is:

> **Event Grid Topic → Service Bus Queue (private endpoint) → Function App (Service Bus trigger)**

---

## 1. The Core Problem

### What We Want

```
Internet/Publisher ──► Event Grid Topic ──► Function App (private, no public endpoint)
```

### Why It Fails

Event Grid **push delivery** works by making an outbound HTTPS call to a webhook URL.
When the Function App is behind a private endpoint:

- The Function App has **no public IP or DNS** reachable from the Event Grid control plane.
- Event Grid's push infrastructure lives **outside your VNet** — it cannot reach private endpoints.
- This is true regardless of NSG rules, App Service access restrictions, or VNET integration.

**Result**: Event Grid push to a private Function App is architecturally impossible with Custom Topics today.

---

## 2. Pattern Comparison

| Pattern | Private-Safe | Event-Driven | Complexity | Recommended For |
|---------|:---:|:---:|:---:|---|
| **1. EG Push → Public Function App** | ❌ | ✅ | Low | Dev/Test only |
| **2. EG Push → Private Function App** | ❌ (fails) | ✅ | — | **Not viable** |
| **3. EG Namespace Pull Model** | ✅ | ⚠ polling | Medium | Low-throughput, simple infra |
| **4. EG → Service Bus → Function App** | ✅ | ✅ | Medium | **Production (recommended)** |
| **5. Hybrid (Pattern 4 + DLQ + retry)** | ✅ | ✅ | Medium-High | Production-grade |

---

## 3. Pattern Deep-Dive

### Pattern 1 — Event Grid Push to Public Function App

```
Publisher ──► Event Grid Custom Topic ──► HTTP Webhook ──► Function App (public)
```

- **Works today** in this PoC (options 1–5 in the menu).
- Function App must have a publicly reachable HTTPS endpoint.
- Suitable for dev/test or non-sensitive workloads where public exposure is acceptable.
- **Not acceptable** when the Function App must be private.

---

### Pattern 2 — Event Grid Push to Private Function App ⛔

```
Publisher ──► Event Grid Custom Topic ──► HTTP Webhook ──► Function App (private) ✗ FAILS
```

**Root cause**: Event Grid's delivery infrastructure cannot route to RFC 1918 addresses.
Even with VNet Integration on the Function App, the *inbound* webhook endpoint remains
unreachable from Event Grid's managed delivery plane.

No configuration workaround exists for Custom Topics.

---

### Pattern 3 — Event Grid Namespace Pull Model

```
Publisher ──► Event Grid Namespace Topic ──► Subscription (queue)
                                                      ▲
                                           Function App polls (pull)
                                           (can be fully private)
```

- Demonstrated in this PoC (options 6–8).
- The **consumer initiates** the connection (outbound from VNet), so private endpoints work.
- Event Grid Namespace itself supports private endpoints.
- **Limitations**:
  - Requires polling — not truly event-driven.
  - Long-polling adds latency complexity.
  - Scales less naturally than a trigger-based model.
- **When to use**: Lower-throughput scenarios, when Service Bus licensing is a concern,
  or when the team already operates Event Grid Namespaces.

**Azure CLI Setup**:
```bash
az eventgrid namespace create \
  --name egns-poc --resource-group rg-poc --location eastus

az eventgrid namespace topic create \
  --namespace-name egns-poc --resource-group rg-poc --name orders

az eventgrid namespace topic subscription create \
  --namespace-name egns-poc --resource-group rg-poc \
  --topic-name orders --name orders-sub --delivery-mode Queue

# Add private endpoint
az network private-endpoint create \
  --name pe-eventgrid --resource-group rg-poc \
  --vnet-name vnet-poc --subnet snet-services \
  --private-connection-resource-id $(az eventgrid namespace show \
    --name egns-poc --resource-group rg-poc --query id -o tsv) \
  --group-id topicSpace --connection-name egns-poc-conn
```

---

### Pattern 4 — Event Grid → Service Bus → Function App ✅ RECOMMENDED

```
Publisher
    │
    ▼
Event Grid Custom Topic  (public ingress — publishers reach this)
    │
    │  Event Grid Subscription (endpoint = Service Bus queue)
    ▼
Service Bus Queue ◄──── Private Endpoint (inside VNet)
    │
    │  Service Bus Trigger (outbound from Function App)
    ▼
Function App  (private, VNet-integrated, no public endpoint)
    │
    ▼
Downstream Systems (databases, APIs — all private)
```

**Why this works**:
- Event Grid → Service Bus is a **server-to-server** call between Azure managed services,
  not subject to private endpoint constraints on the consumer side.
- Service Bus supports **private endpoints** — the Function App connects to it from inside the VNet.
- The Function App uses a **Service Bus trigger** (outbound connection), never exposing an inbound endpoint.

**Key properties**:
| Property | Value |
|---|---|
| Event-driven | ✅ Trigger fires immediately on new message |
| Private Function App | ✅ No inbound public endpoint needed |
| Private Service Bus | ✅ Private endpoint supported on Standard/Premium |
| At-least-once delivery | ✅ Built into Service Bus |
| Dead-letter queue | ✅ Automatic after MaxDeliveryCount |
| Message ordering | ✅ Sessions on Service Bus Premium |
| Scale-out | ✅ KEDA/Functions scale rules on queue depth |

**Demonstrated in this PoC** (options A, B, C in the menu).

**Azure CLI Setup**:
```bash
# 1. Create Service Bus namespace (Standard tier minimum for private endpoints)
az servicebus namespace create \
  --name sb-poc --resource-group rg-poc \
  --location eastus --sku Standard

# 2. Create the queue
az servicebus queue create \
  --namespace-name sb-poc --resource-group rg-poc \
  --name eventgrid-forwarded \
  --max-delivery-count 3 \
  --dead-lettering-on-message-expiration true

# 3. Private endpoint for Service Bus
az network private-endpoint create \
  --name pe-servicebus --resource-group rg-poc \
  --vnet-name vnet-poc --subnet snet-services \
  --private-connection-resource-id $(az servicebus namespace show \
    --name sb-poc --resource-group rg-poc --query id -o tsv) \
  --group-id namespace --connection-name sb-poc-conn

# 4. Event Grid subscription forwarding to Service Bus
az eventgrid event-subscription create \
  --name orders-to-servicebus \
  --source-resource-id $(az eventgrid topic show \
    --name topic-poc --resource-group rg-poc --query id -o tsv) \
  --endpoint-type servicebusqueue \
  --endpoint $(az servicebus queue show \
    --namespace-name sb-poc --resource-group rg-poc \
    --name eventgrid-forwarded --query id -o tsv)
```

**Function App trigger (C#)**:
```csharp
[Function("ProcessOrder")]
public async Task Run(
    [ServiceBusTrigger("eventgrid-forwarded", Connection = "ServiceBusConnection")] ServiceBusReceivedMessage message,
    ServiceBusMessageActions messageActions)
{
    var cloudEvent = JsonSerializer.Deserialize<CloudEvent>(message.Body);
    // process...
    await messageActions.CompleteMessageAsync(message);
}
```

---

### Pattern 5 — Production-Grade Hybrid (Recommended for Critical Path)

Extends Pattern 4 with:

```
Event Grid Topic
    │ (filter by event type per subscription)
    ├──► Service Bus Queue: orders          ──► Function App: OrderProcessor
    ├──► Service Bus Queue: inventory       ──► Function App: InventoryProcessor
    └──► Service Bus Topic: audit-log       ──► Function App: AuditLogger
              │
              └──► Dead-Letter Queue ──► Function App: DLQRemediation (alerts + replay)
```

**Additional hardening**:
- **Managed Identity** — no connection strings; both Event Grid and Function App use MI to authenticate to Service Bus.
- **Event filtering** — Event Grid subscriptions filter by `eventType` or `subject` prefix, reducing noise per queue.
- **Dead-letter monitoring** — Azure Monitor alert on DLQ depth > 0.
- **Retry policy** — Event Grid retries to Service Bus for up to 24 hours with exponential backoff.
- **Message sessions** — Service Bus Premium sessions for ordered processing per entity (e.g., per `orderId`).

---

## 4. Managed Identity Configuration (No Secrets)

Replace connection strings with Managed Identity for production:

```bash
# Grant Function App's MI the Service Bus Data Receiver role
az role assignment create \
  --assignee <function-app-principal-id> \
  --role "Azure Service Bus Data Receiver" \
  --scope $(az servicebus queue show \
    --namespace-name sb-poc --resource-group rg-poc \
    --name eventgrid-forwarded --query id -o tsv)

# Grant Event Grid's MI the Service Bus Data Sender role
az role assignment create \
  --assignee <eventgrid-topic-principal-id> \
  --role "Azure Service Bus Data Sender" \
  --scope $(az servicebus namespace show \
    --name sb-poc --resource-group rg-poc --query id -o tsv)
```

**Function App host.json** (use MI instead of connection string):
```json
{
  "Values": {
    "ServiceBusConnection__fullyQualifiedNamespace": "sb-poc.servicebus.windows.net"
  }
}
```

---

## 5. Decision Matrix

Use this to guide the final recommendation:

| Requirement | Pattern 3 (Pull) | Pattern 4 (EG→SB→Func) |
|---|:---:|:---:|
| Function App must be private | ✅ | ✅ |
| Truly event-driven (no polling) | ❌ | ✅ |
| Simple infrastructure | ⚠ medium | ⚠ medium |
| High throughput (>1000 events/sec) | ❌ | ✅ |
| Message ordering guarantees | ❌ | ✅ (Premium) |
| Dead-letter queue built-in | ✅ | ✅ |
| Managed Identity support | ✅ | ✅ |
| Cost (no Service Bus) | ✅ cheaper | ❌ adds SB cost |
| Multi-subscriber fan-out | ❌ | ✅ (SB Topics) |

**Recommendation**: **Pattern 4** for any production workload requiring private endpoints.
**Pattern 3** only if throughput is very low and Service Bus cost/complexity is a concern.

---

## 6. Network Architecture (Full Private)

```
┌─────────────────────────────────────────────────────────┐
│  Azure VNet (10.0.0.0/16)                               │
│                                                         │
│  ┌─────────────────┐    ┌──────────────────────────┐   │
│  │  snet-functions │    │  snet-services           │   │
│  │  10.0.1.0/24   │    │  10.0.2.0/24             │   │
│  │                 │    │                          │   │
│  │  Function App   │    │  ● PE: Service Bus       │   │
│  │  (VNet-Integrated)──►│    sb-poc.svc.windows.net│   │
│  │  ServiceBusTrigger   │                          │   │
│  └─────────────────┘    └──────────────────────────┘   │
│                                                         │
│  Private DNS Zone: servicebus.windows.net               │
└─────────────────────────────────────────────────────────┘
          ▲ outbound only
          │ (Service Bus trigger)
          │
┌─────────────────────────────────────────────────────────┐
│  Azure Managed Services (outside VNet)                  │
│                                                         │
│  Event Grid Topic ──(subscription)──► Service Bus       │
│  (public endpoint for publishers)     (Standard/Premium)│
└─────────────────────────────────────────────────────────┘
          ▲
          │ publish events
          │
     Publishers (internal or external)
```

---

## 7. This PoC Demonstrates

| Menu Option | Pattern | Description |
|---|---|---|
| 1–5 | Pattern 1 | Event Grid push (public) |
| 6–8 | Pattern 3 | Event Grid Namespace pull model |
| A–C | Pattern 4 | Event Grid → Service Bus → Function App (simulated) |

The Service Bus options (A–C) simulate exactly what happens in production when Event Grid
forwards to a Service Bus queue and a private Function App consumes it. The only difference
in production is that step A/B is handled automatically by the Event Grid subscription —
the application code only needs to implement the consumer (what option C demonstrates).

---

## 8. References

- [Azure Event Grid delivery and retry](https://learn.microsoft.com/azure/event-grid/delivery-and-retry)
- [Event Grid event handlers — Service Bus](https://learn.microsoft.com/azure/event-grid/handler-service-bus)
- [Event Grid Namespace private endpoints](https://learn.microsoft.com/azure/event-grid/configure-private-endpoints-pull)
- [Service Bus private endpoints](https://learn.microsoft.com/azure/service-bus-messaging/private-link-service)
- [Functions Service Bus trigger](https://learn.microsoft.com/azure/azure-functions/functions-bindings-service-bus-trigger)
- [Managed Identity with Service Bus](https://learn.microsoft.com/azure/service-bus-messaging/service-bus-managed-service-identity)
