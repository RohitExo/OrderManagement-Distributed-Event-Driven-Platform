***
🚀** Building a High-Throughput, Resilient Order Processing Engine in .NET 10**
---
I recently completed an enterprise-grade, cloud-native order fulfillment platform: OrderManagement. Moving away from synchronous HTTP coupling, I designed this system using an asynchronous, event-driven topology to eliminate distributed transaction risks and guarantee at-least-once, duplicate-safe delivery.
Here is a deep dive into the architecture, design choices, and key engineering takeaways:
🗺️ Architecture & System Topology
The system decouples high-throughput HTTP intake from inventory mutation and notification processes across three independent services:
1.	OrderManagement API (ASP.NET Core / .NET 10)
2.	Inventory.Worker (.NET Background Service)
3.	Notification.Worker (.NET Background Service)
---
flowchart TD
    
    Client["Client App"] -->
    |1. HTTP POST 202 Accepted| API["OrderManagement API"]
    
    API -->
    |2. Transactional Commit| DB[("SQL Server\n(Outbox Table)")]
    
    DB -->
    |3. Publish| ASB["Azure Service Bus (MassTransit)"]
    
    ASB -->
    |4. Consume & Deduplicate| Inv["Inventory.Worker\n(Inbox State Check)"]
    
    Inv -->
    |5. Success / Failure Event| Notif["Notification.Worker"]
---

🛠️ Core Engineering Pillars & Skills Showcased
1.	The Transactional Outbox Pattern
•	The Problem: Preventing the "dual-write" problem (where a database write succeeds but the broker publish fails, or vice versa).
•	The Solution: I configured the API to write an OutboxMessage record (Status = Pending) to SQL Server in the same logical database transaction as the business operation. A background publisher marks the row as Processed only after receiving an ingestion acknowledgement from Azure Service Bus.
2.	Consumer Idempotency (The Inbox Pattern)
•	The Problem: Messaging networks are unreliable. Azure Service Bus guarantees at-least-once delivery, leading to duplicate processing risks (e.g., deducting inventory twice).
•	The Solution: Implemented an Inbox Guard within Inventory.Worker. Before mutating stock, it attempts to insert a composite unique key (MessageId, ConsumerId) into dbo.InboxState. If a duplicate is received, the guard catches it and safely discards the message.
3.	MassTransit Abstractions
•	Decoupled system transport logic from transport-specific SDKs. By designing with MassTransit in front of Azure Service Bus, shifting the messaging layer to RabbitMQ or Amazon SQS requires only a construction config change—zero modifications to consumer logic.
4.	Reliable Handling & Recipient Design
•	Failed transactions trigger custom retry strategies ($3 \times 10\text{s}$) before gracefully degrading to dead-letter queues (DLQ), ensuring zero-loss operations.
•	Leveraged FluentEmail and SMTP targets to handle customer notification workflows upon receipt of InventoryDeducted or InventoryDeductionFailed events.
---
🧠 Key Learnings
•	Decoupled Workloads: Returning 202 Accepted immediately from the API dramatically lowers web server load, ensuring the system remains responsive even during heavy traffic spikes.

•	State Safety over Networking: Relying on SQL transactions and unique state constraints inside consumer logical locks is vastly superior to relying on network-level single-delivery protocols.

---
GitHub Repository: RohitExo/OrderManagement-Distributed-Event-Driven-Platform
---
#DotNet10 #SystemDesign #SoftwareArchitecture #Microservices #AzureServiceBus #DistributedSystems #SoftwareEngineering #MassTransit #OutboxPattern
