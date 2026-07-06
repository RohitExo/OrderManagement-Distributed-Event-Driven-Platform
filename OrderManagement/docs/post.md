# LinkedIn Post Draft — OrderManagement Platform

🚀 **Built a distributed Order Management platform on .NET with reliability at the core**

Over the past few weeks, I worked on an enterprise-style **Order Management** system designed to handle inventory processing, asynchronous messaging, and customer notifications in a resilient way.

What made this project especially valuable was the focus on **real-world reliability**, not just feature delivery.

## What I built
- A **.NET Web API** to accept and validate order requests
- A distributed, event-driven workflow using **MassTransit + Azure Service Bus**
- An **Inventory Worker** that consumes order events and deducts stock asynchronously
- A **Notification Worker** that sends success/failure emails using **FluentEmail + SMTP**
- A **SQL Server-backed Transactional Outbox / Inbox pattern** to protect against message loss and duplicate processing

## What I learned and strengthened
This project helped me deepen both my understanding and execution in:
- event-driven architecture
- message reliability
- idempotent consumer design
- distributed system thinking
- SQL Server-backed consistency patterns
- production-minded .NET service design

## Why it matters
The most important lesson was that a system is only as strong as its failure handling.

So I focused on:
- preventing duplicate message processing
- ensuring safe event publishing
- separating responsibilities across services
- making the architecture scalable and observable

## Testing and validation
I also tested the workflow end-to-end and captured:
- order submission
- inventory deduction
- outbox processing
- notification delivery
- failure-path handling

Attached with this post:
- video demonstration
- testing screenshots

This project reflects the kind of engineering I enjoy most: building systems that are **clean, scalable, reliable, and ready for enterprise realities**.

🔗 **GitHub Repository:** `https://github.com/RohitExo/OrderManagement-Distributed-Event-Driven-Platform`

#DotNet #CSharp #MassTransit #AzureServiceBus #SQLServer #DistributedSystems #EventDrivenArchitecture #OutboxPattern #SoftwareEngineering #BackendDevelopment #EnterpriseArchitecture #CleanArchitecture
