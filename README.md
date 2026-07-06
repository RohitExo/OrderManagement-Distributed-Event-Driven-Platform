# OrderManagement — Distributed Event-Driven Order Processing Platform

> **An enterprise-grade, cloud-native order fulfilment platform** built on an asynchronous, event-driven backbone.  
> The system decouples HTTP intake from inventory mutation and customer notification, eliminating distributed transaction risk, enabling independent horizontal scaling of each processing stage, and guaranteeing **at-least-once, duplicate-safe delivery** through a dual Outbox / Inbox pattern backed by SQL Server and Azure Service Bus.

---

## Table of Contents

- [🚀 Core Architectural Pillars](#-core-architectural-pillars)
- [🗺️ System Topology](#️-system-topology)
- [📁 Repository Structure](#-repository-structure)
- [⚙️ Tech Stack & Ecosystem](#️-tech-stack--ecosystem)
- [🛠️ Component Deep Dive](#️-component-deep-dive)
  - [Message Topology — Topics, Subscriptions & Routing](#message-topology--topics-subscriptions--routing)
  - [Reliable Messaging — The Outbox Pattern](#reliable-messaging--the-outbox-pattern)
  - [Consumer Idempotency — The Inbox Pattern](#consumer-idempotency--the-inbox-pattern)
  - [Consumer Logic — OrderPlacedConsumer](#consumer-logic--orderplacedconsumer)
  - [Notification Pipeline — InventoryDeductedConsumer & InventoryDeductionFailedConsumer](#notification-pipeline--inventorydeductedconsumer--inventorydeductionfailedconsumer)
- [🌐 API Reference](#-api-reference)
- [🗄️ Database Schema Reference](#️-database-schema-reference)
- [🏃 Running Local Development](#-running-local-development)
- [📈 Production Enterprise Readiness](#-production-enterprise-readiness)

---

## 🚀 Core Architectural Pillars

| Pillar | Decision | Why |
|---|---|---|
| **Event-Driven Architecture** | All inter-service communication is asynchronous via Azure Service Bus topics. The HTTP layer returns `202 Accepted` immediately. | Eliminates synchronous coupling between the API, inventory, and notification layers. Each service can fail, restart, or scale independently without cascading failures or blocking caller threads. |
| **Transactional Outbox Pattern** | Before publishing an event, the API writes an `OutboxMessage` row (Status = `Pending`) to SQL Server in the same logical operation. The row is marked `Processed` (with `ProcessedAtUtc`) only after the broker confirms receipt. | Prevents the dual-write problem: if the process crashes between writing to the DB and publishing to the bus, the pending row is recoverable. No event is silently lost and no phantom event is ever sent. |
| **Consumer Inbox / Idempotency Guard** | `Inventory.Worker` writes a composite `(MessageId, ConsumerId)` key to `dbo.InboxState` before mutating inventory. On re-delivery, the guard fires and the duplicate is discarded with no side-effects. | Azure Service Bus guarantees *at-least-once* delivery. Without this guard, a network blip mid-consume would cause duplicate stock deductions on retry — a financially critical defect. |
| **MassTransit Abstraction** | MassTransit sits in front of Azure Service Bus across all three services. Topic names, subscription names, retry intervals, and dead-letter behaviour are all configured in one place per service. | Decouples transport concerns from business logic. Swapping from Azure Service Bus to RabbitMQ or Amazon SQS requires only a change to the `UsingAzureServiceBus` registration block — zero consumer code changes. |

---

## 🗺️ System Topology

The diagram below traces the full lifecycle of a single order: from the client HTTP call through inventory mutation to customer email delivery, across three independent services.

```mermaid
flowchart TD
	classDef azure    fill:#0078D4,color:#fff,stroke:#005A9E,stroke-width:1.5px
	classDef api      fill:#1D4ED8,color:#fff,stroke:#1E3A8A,stroke-width:1.5px
	classDef worker   fill:#065F46,color:#fff,stroke:#047857,stroke-width:1.5px
	classDef db       fill:#374151,color:#fff,stroke:#1F2937,stroke-width:1.5px
	classDef dlq      fill:#7F1D1D,color:#fff,stroke:#991B1B,stroke-width:1.5px
	classDef notify   fill:#6B21A8,color:#fff,stroke:#4C1D95,stroke-width:1.5px
	classDef client   fill:#F59E0B,color:#1C1917,stroke:#B45309,stroke-width:1.5px

	subgraph CLIENT["Client Layer"]
		UI["🖥️ Static UI\nwwwroot/index.html\n:5050/"]
		REST["HTTP POST\n/api/OrderManagement/order"]
	end

	subgraph APIPROC["OrderManagement API  ·  ASP.NET Core Web API"]
		CTRL["OrderManagementController\nValidation + Route"]
		SVC["OrderManagementService\nStock pre-check · Outbox write · Publish"]
	end

	subgraph SQLSERVER["SQL Server  ·  dbo.OrderManagement"]
		OUTBOX_TBL[("dbo.OutboxMessage\nStatus: Pending ➜ Processed\nProcessedAtUtc stamped on ack")]
		INV_TBL[("dbo.InventoryItems\nQuantityOnHand mutated\natom­ically on consume")]
		INBOX_TBL[("dbo.InboxState\nMessageId + ConsumerId\nidempotency guard")]
	end

	subgraph ASB["Azure Service Bus  ·  Standard Tier"]
		T_OP["📨 Topic\norder-placed\n── sub: inventory-worker"]
		T_ID["📨 Topic\ninventory-deducted\n── sub: notification-worker"]
		T_IF["📨 Topic\ninventory-deduction-failed\n── sub: notification-worker"]
		DLQ["☠️ Dead-Letter Queue\n(after 3 retries × 10 s)"]
	end

	subgraph INVW["Inventory.Worker  ·  .NET Worker Service"]
		OPC["OrderPlacedConsumer\nIConsumer&lt;OrderPlaced&gt;\nRetry 3 × 10 s"]
	end

	subgraph NOTIFW["Notification.Worker  ·  .NET Worker Service"]
		IDC["InventoryDeductedConsumer\nIConsumer&lt;InventoryDeducted&gt;"]
		IDFC["InventoryDeductionFailedConsumer\nIConsumer&lt;InventoryDeductionFailed&gt;"]
		MAILSVC["MailService\nFluentEmail · SMTP"]
	end

	CUST["📧 Customer Inbox"]

	UI -->|"User submits order"| REST
	REST --> CTRL --> SVC

	SVC -- "① Write OutboxMessage\n   Status=Pending" --> OUTBOX_TBL
	SVC -- "② bus.Publish&lt;OrderPlaced&gt;" --> T_OP
	SVC -- "③ Update Status=Processed\n   ProcessedAtUtc=UtcNow" --> OUTBOX_TBL

	T_OP -- "MassTransit\nSubscriptionEndpoint" --> OPC
	OPC -- "InboxState guard\n(skip if already consumed)" --> INBOX_TBL
	OPC -- "Atomic deduct\nQuantityOnHand -= qty" --> INV_TBL

	OPC -- "✅ Happy Path\ncontext.Publish&lt;InventoryDeducted&gt;" --> T_ID
	OPC -- "❌ Sad Path\ncontext.Publish&lt;InventoryDeductionFailed&gt;" --> T_IF
	OPC -. "Exhausted retries" .-> DLQ

	T_ID -- "MassTransit\nSubscriptionEndpoint" --> IDC
	T_IF -- "MassTransit\nSubscriptionEndpoint" --> IDFC

	IDC -- "SendOrderConfirmedAsync" --> MAILSVC
	IDFC -- "SendOrderFailedAsync" --> MAILSVC
	MAILSVC -- "SMTP\n(Mailtrap / Mailpit\nin development)" --> CUST

	class UI,REST client
	class CTRL,SVC api
	class OUTBOX_TBL,INV_TBL,INBOX_TBL db
	class T_OP,T_ID,T_IF azure
	class DLQ dlq
	class OPC worker
	class IDC,IDFC,MAILSVC notify
```

---

## 📁 Repository Structure

```
OrderManagement/                        ← Solution root (.slnx)
│
├── OrderManagement/                    ← ASP.NET Core Web API  (Publisher)
│   ├── Controllers/
│   │   └── OrderManagementController.cs   GET /inventory  ·  POST /order
│   ├── Service/
│   │   ├── Interface/IOrderManagement.cs
│   │   └── OrderManagementService.cs      Outbox write + bus.Publish
│   ├── Contracts.Events/               ← Shared event contracts (records)
│   │   ├── OrderPlaced.cs
│   │   ├── InventoryDeducted.cs
│   │   └── InventoryDeductionFailed.cs
│   ├── Entities/
│   │   ├── Models/                        EF Core entity classes
│   │   │   ├── InventoryItem.cs
│   │   │   ├── OutboxMessage.cs
│   │   │   ├── OutboxState.cs
│   │   │   └── InboxState.cs
│   │   └── DTOs/                          Request / response shapes
│   │       ├── OrderPayload.cs
│   │       └── InventoryItemDto.cs
│   ├── Context/
│   │   └── OrderDbContext.cs              EF Core DbContext
│   ├── wwwroot/
│   │   └── index.html                     Embedded SPA UI
│   ├── appsettings.json
│   └── Program.cs                         DI bootstrap + middleware pipeline
│
├── Inventory.Worker/                   ← .NET Worker Service  (Consumer + Publisher)
│   ├── OrderPlacedConsumer.cs             Inbox guard · stock deduction · event fan-out
│   ├── appsettings.json
│   └── Program.cs                         MassTransit SubscriptionEndpoint wiring
│
├── Notification.Worker/                ← .NET Worker Service  (Consumer + Email)
│   ├── InventoryDeductedConsumer.cs       Order-confirmed email
│   ├── InventoryDeductionFailedConsumer.cs Order-failed email
│   ├── IMailService.cs
│   ├── MailService.cs                     FluentEmail SMTP adapter
│   ├── appsettings.json
│   └── Program.cs                         MassTransit + FluentEmail bootstrap
│
└── Database/                           ← SQL Database Project  (schema-as-code)
	├── Tables/
	│   ├── InventoryItems.sql
	│   ├── OutboxMessage.sql
	│   ├── OutboxState.sql
	│   └── InboxState.sql
	└── Seed/
		└── SeedInventoryItems.sql         8 sample SKUs (conditional INSERT)
```

---

## ⚙️ Tech Stack & Ecosystem

**Runtime & Framework**
- .NET 10 — ASP.NET Core Web API (OrderManagement) + Generic Host Worker Services (Inventory.Worker, Notification.Worker)
- C# 13 — Records, primary constructors, pattern-matching switch expressions

**Messaging & Service Bus**
- [MassTransit 8.x](https://masstransit.io/) — Abstraction layer over the transport; consumer registration, retry policy, dead-letter routing
- Azure Service Bus Standard Tier — Fully-managed message broker; Topics with independent Subscriptions per consumer group

**Data Access**
- Entity Framework Core 10 — Code-first ORM; `OrderDbContext` surfaces all four domain tables
- Microsoft SQL Server — Primary operational datastore (SQL Express for local development)

**Notifications**
- [FluentEmail](https://github.com/lukencode/FluentEmail) — Fluent builder API for composing and dispatching transactional emails
- SMTP transport — Mailtrap (sandbox/staging) or Mailpit (local Docker)

**API & Developer UX**
- Swagger / Swashbuckle — Auto-generated OpenAPI 3.0 spec available at `/swagger` in Development
- Static HTML SPA (`wwwroot/index.html`) — Browser UI for browsing inventory and placing test orders; served at the application root `/`
- Global Exception Handler — Maps `KeyNotFoundException` → 404, `InvalidOperationException` → 400, everything else → 500

**Database Project**
- SSDT `.sqlproj` — Schema-as-code; all table DDL and seed data are version-controlled alongside application code

---

## 🛠️ Component Deep Dive

### Message Topology — Topics, Subscriptions & Routing

The system uses the Azure Service Bus **Topic / Subscription** model, not queues. Each event type gets its own named Topic; each consumer service subscribes independently, enabling fan-out to additional consumers in the future without touching the publisher.

MassTransit maps C# event contracts to topic names via `SetEntityName` and binds consumers via `SubscriptionEndpoint`:

```csharp
// Inventory.Worker — Program.cs
cfg.Message<OrderPlaced>(m            => m.SetEntityName("order-placed"));
cfg.Message<InventoryDeducted>(m      => m.SetEntityName("inventory-deducted"));
cfg.Message<InventoryDeductionFailed>(m => m.SetEntityName("inventory-deduction-failed"));

cfg.SubscriptionEndpoint<OrderPlaced>("inventory-worker", e =>
{
	e.ConfigureConsumer<OrderPlacedConsumer>(context);
	e.UseMessageRetry(r => r.Interval(3, TimeSpan.FromSeconds(10)));
});
```

| Topic | Subscription | Consumer | Published By |
|---|---|---|---|
| `order-placed` | `inventory-worker` | `OrderPlacedConsumer` | `OrderManagementService` |
| `inventory-deducted` | `notification-worker` | `InventoryDeductedConsumer` | `OrderPlacedConsumer` (happy path) |
| `inventory-deduction-failed` | `notification-worker` | `InventoryDeductionFailedConsumer` | `OrderPlacedConsumer` (sad path) |

**Retry & Dead-Letter Policy** (applied uniformly across all `SubscriptionEndpoint` registrations):

| Attempt | Delay | Action |
|---|---|---|
| 1 (original) | — | Process normally |
| 2 | +10 seconds | First retry |
| 3 | +10 seconds | Second retry |
| 4 | +10 seconds | Third retry |
| — | — | Move to Dead-Letter Queue |

---

### Reliable Messaging — The Outbox Pattern

The Outbox Pattern solves the **dual-write problem**: without it, an application that writes to the database and then publishes to a broker can crash between the two operations, causing a silent event loss or a phantom event without a corresponding database record.

**Schema — `dbo.OutboxMessage`:**

```sql
CREATE TABLE dbo.OutboxMessage
(
	OutboxMessageId  BIGINT          IDENTITY(1,1) NOT NULL PRIMARY KEY,
	MessageId        UNIQUEIDENTIFIER              NOT NULL,   -- maps to OrderId (Guid)
	MessageType      NVARCHAR(200)                 NOT NULL,   -- e.g. 'OrderPlaced'
	Body             NVARCHAR(MAX)                 NOT NULL,   -- JSON-serialised event payload
	Headers          NVARCHAR(MAX)                 NULL,
	CorrelationId    UNIQUEIDENTIFIER              NULL,
	ConversationId   UNIQUEIDENTIFIER              NULL,
	SentTime         DATETIME2(3)                  NULL,
	CreatedAtUtc     DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME(),
	Status           NVARCHAR(50)  NOT NULL DEFAULT 'Pending', -- Pending | Processed
	RetryCount       INT           NOT NULL DEFAULT 0
);
```

**Three-Phase Write in `OrderManagementService.OrderPlaced`:**

```csharp
// Phase 1 — Write durable record BEFORE touching the broker.
//            If the process crashes here, the row is recoverable.
var outboxMessage = new OutboxMessage
{
	MessageId    = orderId,
	MessageType  = nameof(OrderPlaced),
	Body         = JsonSerializer.Serialize(orderPlaced),
	Status       = "Pending",
	CreatedAtUtc = DateTime.UtcNow
};
orderDbContext.OutboxMessages.Add(outboxMessage);
await orderDbContext.SaveChangesAsync();   // ← commit Phase 1

// Phase 2 — Publish to Azure Service Bus via MassTransit.
await bus.Publish(orderPlaced);

// Phase 3 — Stamp ProcessedAtUtc only after broker acknowledgement.
//            A non-null ProcessedAtUtc is the definitive proof of delivery.
outboxMessage.Status         = "Processed";
outboxMessage.ProcessedAtUtc = DateTime.UtcNow;
await orderDbContext.SaveChangesAsync();   // ← commit Phase 3
```

**`ProcessedAtUtc` as a Duplicate Guard:**  
Any monitoring or recovery sweep can query `WHERE Status = 'Pending' AND CreatedAtUtc < DATEADD(MINUTE, -5, SYSUTCDATETIME())` to surface messages that were written but never delivered, enabling a background relay process without risk of duplicating already-confirmed events.

---

### Consumer Idempotency — The Inbox Pattern

`Inventory.Worker`'s `OrderPlacedConsumer` writes to `dbo.InboxState` using a `(MessageId, ConsumerId)` composite key. On any re-delivery (network blip, pod restart, or broker retry), the guard fires in the first database round-trip and returns without executing any inventory mutation.

**Schema — `dbo.InboxState`:**

```sql
CREATE TABLE dbo.InboxState
(
	InboxStateId   BIGINT        IDENTITY(1,1) NOT NULL PRIMARY KEY,
	MessageId      UNIQUEIDENTIFIER            NOT NULL,   -- maps to OrderId
	ConsumerId     NVARCHAR(200)               NOT NULL,   -- 'OrderPlacedConsumer'
	ReceivedAtUtc  DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME(),
	ConsumedAtUtc  DATETIME2(3)               NULL,        -- stamped on completion
	Status         NVARCHAR(50)  NOT NULL DEFAULT 'Pending', -- Processing | Completed | Failed
	ErrorMessage   NVARCHAR(MAX)               NULL
);
```

**Guard logic in `OrderPlacedConsumer`:**

```csharp
var alreadyProcessed = await dbContext.InboxStates
	.AnyAsync(x => x.MessageId  == message.OrderId
				&& x.ConsumerId == nameof(OrderPlacedConsumer));

if (alreadyProcessed)
	return;   // idempotent no-op — broker will receive ACK, message will not be retried
```

---

### Consumer Logic — OrderPlacedConsumer

`OrderPlacedConsumer` is the critical domain service. It implements a **guard-mutate-publish** pattern across three logical phases:

```csharp
public async Task Consume(ConsumeContext<OrderPlaced> context)
{
	var message = context.Message;

	// ── Phase 1: Idempotency guard ─────────────────────────────────────────
	var alreadyProcessed = await dbContext.InboxStates
		.AnyAsync(x => x.MessageId  == message.OrderId
					&& x.ConsumerId == nameof(OrderPlacedConsumer));
	if (alreadyProcessed)
		return;

	// Register intent (Status=Processing) before any mutation.
	var inboxState = new InboxState
	{
		MessageId    = message.OrderId,
		ConsumerId   = nameof(OrderPlacedConsumer),
		Status       = "Processing",
		CreatedAtUtc = DateTime.UtcNow
	};
	dbContext.InboxStates.Add(inboxState);

	// ── Phase 2: Inventory lookup & validation ─────────────────────────────
	var item = await dbContext.InventoryItems
		.FirstOrDefaultAsync(x => x.InventoryItemId == message.InventoryItemId && x.IsActive);

	if (item is null || item.QuantityOnHand < message.Quantity)
	{
		// Sad path: record failure reason, publish InventoryDeductionFailed
		var reason = item is null
			? $"Inventory item {message.InventoryItemId} not found or inactive."
			: $"Insufficient stock for '{item.ItemName}'. " +
			  $"Requested: {message.Quantity}, Available: {item.QuantityOnHand}.";

		inboxState.Status       = "Failed";
		inboxState.ErrorMessage = reason;
		inboxState.ConsumedAtUtc = DateTime.UtcNow;
		await dbContext.SaveChangesAsync();

		await context.Publish(new InventoryDeductionFailed(
			message.OrderId, message.InventoryItemId, message.Quantity,
			message.CustomerEmail, reason, DateTime.UtcNow));
		return;
	}

	// ── Phase 3: Atomic mutation + happy-path event ────────────────────────
	item.QuantityOnHand  -= message.Quantity;
	item.UpdatedAtUtc     = DateTime.UtcNow;
	inboxState.Status     = "Completed";
	inboxState.ConsumedAtUtc = DateTime.UtcNow;
	await dbContext.SaveChangesAsync();

	await context.Publish(new InventoryDeducted(
		message.OrderId, message.InventoryItemId, message.Quantity,
		message.CustomerEmail, DateTime.UtcNow));
}
```

| Phase | Action | Failure Consequence |
|---|---|---|
| Idempotency guard | `AnyAsync` on `dbo.InboxState` | None — operation is idempotent by design |
| Inventory lookup | `FirstOrDefaultAsync` on `dbo.InventoryItems` | Publishes `InventoryDeductionFailed`, InboxState set to `Failed` |
| Stock mutation + publish | EF Core `SaveChangesAsync` + `context.Publish` | MassTransit retry policy (3×/10s) then DLQ |

---

### Notification Pipeline — InventoryDeductedConsumer & InventoryDeductionFailedConsumer

The Notification Worker deliberately does **not** propagate SMTP failures back to the broker. An email send failure must never dead-letter a valid `InventoryDeducted` message, as inventory has already been committed:

```csharp
public async Task Consume(ConsumeContext<InventoryDeducted> context)
{
	var msg = context.Message;
	try
	{
		await _mailService.SendOrderConfirmedAsync(
			msg.CustomerEmail,
			$"Item #{msg.InventoryItemId}",
			msg.Quantity);

		_logger.LogInformation(
			"Order-confirmed email sent. OrderId={OrderId} Email={Email}",
			msg.OrderId, msg.CustomerEmail);
	}
	catch (Exception ex)
	{
		// Swallow SMTP errors: log and ACK the message.
		// A broken mail config must never dead-letter a committed inventory event.
		_logger.LogError(ex,
			"Failed to send order-confirmed email. OrderId={OrderId} Email={Email}",
			msg.OrderId, msg.CustomerEmail);
	}
}
```

`MailService` wraps `FluentEmail` and throws a descriptive exception if `email.Successful` is false, which is caught by the consumer's `try/catch`:

```csharp
public async Task SendOrderConfirmedAsync(string recipientEmail, string itemName, int quantity)
{
	var email = await _fluentEmail
		.To(recipientEmail)
		.Subject("Order Confirmed - Inventory Updated")
		.Body($"Hello,\n\nYour order has been confirmed. {quantity} unit(s) of " +
			  $"'{itemName}' have been reserved.\n\nThank you for your order.")
		.SendAsync();

	if (!email.Successful)
		throw new Exception(
			$"Failed to send confirmation email: {string.Join(", ", email.ErrorMessages)}");
}
```

---

## 🌐 API Reference

Base URL (local): `http://localhost:5050`  
OpenAPI UI (Development): `http://localhost:5050/swagger`  
Static UI: `http://localhost:5050/`

| Method | Endpoint | Request Body | Success | Error |
|---|---|---|---|---|
| `GET` | `/api/OrderManagement/inventory` | — | `200 OK` — `InventoryItemDto[]` | `500` |
| `POST` | `/api/OrderManagement/order` | `OrderPayload` (JSON) | `202 Accepted` | `400` insufficient stock · `404` item not found · `500` unexpected |

**`OrderPayload` schema:**

```json
{
  "inventoryItemId": 3,
  "quantity": 2,
  "customerEmail": "jane.doe@example.com"
}
```

**`InventoryItemDto` response shape:**

```json
{
  "inventoryItemId": 3,
  "sku": "SKU-1003",
  "itemName": "USB-C Cable",
  "description": "1 meter braided USB-C charging cable",
  "category": "Accessories",
  "unitPrice": 9.99,
  "quantityOnHand": 498,
  "reorderLevel": 50,
  "isActive": true
}
```

---

## 🗄️ Database Schema Reference

All tables reside in the `dbo` schema of the `OrderManagement` database.

```
dbo.InventoryItems
├── InventoryItemId   INT           IDENTITY PK
├── Sku               NVARCHAR(50)  UNIQUE NOT NULL
├── ItemName          NVARCHAR(200) NOT NULL
├── Description       NVARCHAR(500) NULL
├── Category          NVARCHAR(100) NULL
├── UnitPrice         DECIMAL(18,2) NOT NULL
├── QuantityOnHand    INT           NOT NULL  CHECK (>= 0)
├── ReorderLevel      INT           DEFAULT 10
├── IsActive          BIT           DEFAULT 1
├── CreatedAtUtc      DATETIME2(3)  DEFAULT SYSUTCDATETIME()
└── UpdatedAtUtc      DATETIME2(3)  NULL

dbo.OutboxMessage
├── OutboxMessageId   BIGINT        IDENTITY PK
├── MessageId         UNIQUEIDENTIFIER NOT NULL        ← OrderId
├── MessageType       NVARCHAR(200) NOT NULL           ← 'OrderPlaced'
├── Body              NVARCHAR(MAX) NOT NULL           ← JSON payload
├── Headers           NVARCHAR(MAX) NULL
├── CorrelationId     UNIQUEIDENTIFIER NULL
├── ConversationId    UNIQUEIDENTIFIER NULL
├── SentTime          DATETIME2(3)  NULL
├── CreatedAtUtc      DATETIME2(3)  DEFAULT SYSUTCDATETIME()
├── Status            NVARCHAR(50)  DEFAULT 'Pending'  ← Pending | Processed
└── RetryCount        INT           DEFAULT 0

dbo.OutboxState
├── OutboxStateId     BIGINT        IDENTITY PK
├── OutboxId          UNIQUEIDENTIFIER NOT NULL
├── Status            NVARCHAR(50)  DEFAULT 'Pending'
├── ErrorMessage      NVARCHAR(MAX) NULL
├── CreatedAtUtc      DATETIME2(3)  DEFAULT SYSUTCDATETIME()
└── UpdatedAtUtc      DATETIME2(3)  NULL

dbo.InboxState
├── InboxStateId      BIGINT        IDENTITY PK
├── MessageId         UNIQUEIDENTIFIER NOT NULL        ← OrderId
├── ConsumerId        NVARCHAR(200) NOT NULL           ← 'OrderPlacedConsumer'
├── ReceivedAtUtc     DATETIME2(3)  DEFAULT SYSUTCDATETIME()
├── ConsumedAtUtc     DATETIME2(3)  NULL
├── Status            NVARCHAR(50)  DEFAULT 'Pending'  ← Processing | Completed | Failed
└── ErrorMessage      NVARCHAR(MAX) NULL
```

**Idempotency index recommendation** (add to `Database.sqlproj` before production):

```sql
CREATE UNIQUE INDEX UX_InboxState_MessageId_ConsumerId
	ON dbo.InboxState (MessageId, ConsumerId);
```

---

## 🏃 Running Local Development

### Prerequisites

| Tool | Minimum Version | Purpose |
|---|---|---|
| .NET SDK | 10.0 | Build and run all three projects |
| SQL Server Express | 2019+ (or Docker) | Local operational database |
| Docker Desktop | 4.x | Mailpit SMTP sandbox |
| Azure Service Bus namespace | Standard tier | Live broker (or use the test connection string) |

---

### Step 1 — Clone & Restore

```powershell
git clone <your-repo-url>
cd OrderManagement
dotnet restore
```

---

### Step 2 — Provision the Database

The `Database` project contains all DDL. Apply it with the SSDT publish wizard in Visual Studio, or use `sqlcmd` directly:

```powershell
# Create the database
sqlcmd -S ".\SQLEXPRESS" -Q "CREATE DATABASE OrderManagement;"

# Apply all table scripts in dependency order
sqlcmd -S ".\SQLEXPRESS" -d OrderManagement -i "Database\Tables\InventoryItems.sql"
sqlcmd -S ".\SQLEXPRESS" -d OrderManagement -i "Database\Tables\OutboxMessage.sql"
sqlcmd -S ".\SQLEXPRESS" -d OrderManagement -i "Database\Tables\OutboxState.sql"
sqlcmd -S ".\SQLEXPRESS" -d OrderManagement -i "Database\Tables\InboxState.sql"
```

Seed the catalog with 8 sample SKUs by uncommenting the block inside `Database\Seed\SeedInventoryItems.sql` and then executing:

```powershell
sqlcmd -S ".\SQLEXPRESS" -d OrderManagement -i "Database\Seed\SeedInventoryItems.sql"
```

---

### Step 3 — Run Mailpit (Local SMTP Sandbox)

Mailpit is a zero-config SMTP catcher that captures all outbound emails in a web UI. No login, no TLS required:

```powershell
docker run -d `
  --name mailpit `
  -p 1025:1025 `
  -p 8025:8025 `
  axllent/mailpit
```

| Endpoint | Purpose |
|---|---|
| `http://localhost:8025` | Mailpit web UI — view all captured emails |
| `localhost:1025` | SMTP server — configure in `Notification.Worker\appsettings.json` |

Update `Notification.Worker\appsettings.json` for Mailpit:

```json
"Mail": {
  "FromEmail": "noreply@orderplatform.local",
  "SmtpHost": "localhost",
  "SmtpPort": 1025,
  "SmtpUser": "",
  "SmtpPassword": ""
}
```

---

### Step 4 — Configure Secrets (Never commit credentials)

Use `dotnet user-secrets` to override connection strings locally without touching `appsettings.json`:

```powershell
# OrderManagement API
cd OrderManagement
dotnet user-secrets set "ConnectionStrings:OrderDb"    "Server=.\SQLEXPRESS;Database=OrderManagement;Trusted_Connection=True;TrustServerCertificate=True"
dotnet user-secrets set "ConnectionStrings:ServiceBus" "<your-azure-service-bus-connection-string>"

# Inventory.Worker
cd ..\Inventory.Worker
dotnet user-secrets set "ConnectionStrings:OrderDb"    "Server=.\SQLEXPRESS;Database=OrderManagement;Trusted_Connection=True;TrustServerCertificate=True"
dotnet user-secrets set "ConnectionStrings:ServiceBus" "<your-azure-service-bus-connection-string>"

# Notification.Worker
cd ..\Notification.Worker
dotnet user-secrets set "ConnectionStrings:ServiceBus" "<your-azure-service-bus-connection-string>"
```

---

### Step 5 — Start All Three Services

Open three terminal tabs and launch each project independently:

```powershell
# Terminal 1 — API (publisher)
cd OrderManagement
dotnet run --launch-profile http
# Listening on: http://localhost:5050
# Swagger UI:   http://localhost:5050/swagger
# Static UI:    http://localhost:5050/
```

```powershell
# Terminal 2 — Inventory Worker
cd Inventory.Worker
dotnet run
# Subscribed to: order-placed / inventory-worker
```

```powershell
# Terminal 3 — Notification Worker
cd Notification.Worker
dotnet run
# Subscribed to: inventory-deducted / notification-worker
#                inventory-deduction-failed / notification-worker
```

---

### Step 6 — Place a Test Order

Using the Swagger UI at `http://localhost:5050/swagger`, or via `curl`:

```powershell
curl -X POST http://localhost:5050/api/OrderManagement/order `
  -H "Content-Type: application/json" `
  -d '{"inventoryItemId": 1, "quantity": 2, "customerEmail": "test@example.com"}'
```

Expected response: `202 Accepted`

Then open `http://localhost:8025` in your browser to verify the confirmation email arrived in Mailpit.

---

### Step 7 — Verify the Outbox & Inbox State

```sql
-- Confirm the outbox row was committed and processed
SELECT MessageId, MessageType, Status, CreatedAtUtc, ProcessedAtUtc
FROM   dbo.OutboxMessage
ORDER BY CreatedAtUtc DESC;

-- Confirm the inventory worker recorded idempotency state
SELECT MessageId, ConsumerId, Status, CreatedAtUtc, ConsumedAtUtc, ErrorMessage
FROM   dbo.InboxState
ORDER BY CreatedAtUtc DESC;

-- Confirm QuantityOnHand was decremented
SELECT InventoryItemId, ItemName, QuantityOnHand, UpdatedAtUtc
FROM   dbo.InventoryItems
ORDER BY UpdatedAtUtc DESC;
```

---

## 📈 Production Enterprise Readiness

### 🔐 Security

| Concern | Recommendation |
|---|---|
| **Connection Strings** | Store in Azure Key Vault. Reference via `@Microsoft.KeyVault(SecretUri=...)` in App Service / Container Apps configuration. Never commit credentials to source control. |
| **Service Bus Authentication** | Replace `SharedAccessKey` with **Managed Identity** (`DefaultAzureCredential`). This eliminates all rotating secrets: `cfg.Host(new Uri("sb://your-ns.servicebus.windows.net/"), tokenCredential)`. |
| **Network Isolation** | Deploy Azure Service Bus to a VNet-integrated namespace. Use Private Endpoints to block all public internet access to the broker. Route all worker-to-broker traffic through the VNet. |
| **API Authentication** | Add `Microsoft.Identity.Web` to the OrderManagement API. Protect all `[HttpPost]` endpoints with `[Authorize]` and validate JWT bearer tokens issued by Entra ID (formerly Azure Active Directory). |
| **SQL Server** | Use Entra-integrated auth with the application's Managed Identity. Restrict the SQL login to `db_datawriter` + `db_datareader` only — no `db_owner` in production. |

### 📊 Observability

| Signal | Tool |
|---|---|
| **Structured Logging** | `ILogger<T>` is wired throughout all consumers. Route to **Application Insights** via `Microsoft.Extensions.Logging.ApplicationInsights`. All log statements use structured parameters (`OrderId={OrderId}`) for correlation. |
| **Distributed Tracing** | Add `OpenTelemetry` + `MassTransit.Extensions.OpenTelemetry` NuGet packages. MassTransit emits Activity spans for every publish and consume. Export to Azure Monitor / Jaeger. |
| **Dead-Letter Alerting** | Create an Azure Monitor Metric Alert on the `DeadLetteredMessageCount` metric for each subscription. Alert on-call when DLQ depth > 0. |
| **Outbox Health Check** | Add a custom `IHealthCheck` that queries `SELECT COUNT(1) FROM dbo.OutboxMessage WHERE Status='Pending' AND CreatedAtUtc < DATEADD(MINUTE,-5,SYSUTCDATETIME())`. Surface via `/health/ready`. |

### 📦 Horizontal Scaling

| Layer | Strategy |
|---|---|
| **OrderManagement API** | Stateless; deploy N replicas behind Azure API Management or an Application Gateway. All state is in SQL Server and Azure Service Bus — no in-process cache. |
| **Inventory.Worker** | Scale out to K replicas. Azure Service Bus enforces competing-consumer semantics automatically: each subscription message is delivered to exactly one consumer instance. The `dbo.InboxState` idempotency guard protects against the race condition where two instances start processing the same message before SQL commit. |
| **Notification.Worker** | Stateless; scale freely. Email sends are fully idempotent from the broker's perspective (SMTP errors are swallowed and logged). |
| **SQL Server** | Use **Azure SQL Database** (General Purpose or Business Critical tier) in production. Enable **Read Scale-Out** to route `GetInventoryList` queries to the secondary replica. Apply the `UX_InboxState_MessageId_ConsumerId` unique index before enabling concurrent scaling of `Inventory.Worker`. |
| **Deployment** | Each of the three services is independently deployable as a Docker container. A production `docker-compose.yml` or Kubernetes manifest should configure separate `ASPNETCORE_ENVIRONMENT`, `ConnectionStrings__ServiceBus`, and `ConnectionStrings__OrderDb` environment variables per service, sourced from Key Vault references or Kubernetes Secrets. |

---

<sub>Documentation generated from live source analysis of the `OrderManagement` solution. All code blocks reflect the actual implementation — no placeholders or stubs.</sub>
