# EcomBot Experience: Resume Bullet Points & Technical Skills

This document contains professional resume bullet points and key skills describing the engineering patterns, architectures, and development practices used to build the EcomBot system.

---

## 🛠️ Core Technical Skills to Add

* **AI & LLMs:** OpenAI API, Function Calling (Tools), Prompt Engineering, Semantic & Stateful Memory Management, Agentic Systems
* **Cloud & Serverless:** Azure Functions (.NET Isolated Worker), Azure Table Storage, Azure SignalR, Serverless Architectures, Multi-Tenant SaaS Design
* **APIs & Protocols:** Webhooks, RESTful APIs, WebSockets, JSON Schema validation, Event-Driven Architectures
* **Languages & Frameworks:** C# (.NET 10), ASP.NET Core, Flutter (Dart), HTML / Vanilla JavaScript
* **Integrations:** Stripe Checkout API, Stripe Webhooks, Telegram Bot API, ESC/POS Printer protocols

---

## 📝 Experience Bullet Points

### **AI Agent & LLM Orchestration**
* Engineered a stateless conversational AI agent by integrating **OpenAI / Azure OpenAI APIs**, utilizing **Function Calling (Tools)** to bridge natural language user inputs with backend business logic.
* Formulated structured **JSON Schemas** for API tool definitions, implementing dynamic argument extraction and robust C# validation/deserialization guardrails.
* Designed a stateless **Chat History Context Rehydration** system utilizing a sliding memory window, persisting conversation states in **Azure Table Storage** across webhook calls.

### **Serverless Backend Engineering**
* Built a highly scalable, event-driven API gateway using **Azure Functions (.NET 10 Isolated Worker)**, minimizing compute overhead and keeping infrastructure costs near zero.
* Optimized serverless lifecycle performance through **Dependency Injection (DI)** singleton resource caching, mitigating cold starts and reducing API latency.
* Managed secure, real-time communication by implementing and deploying bot webhook integrations.

### **Secure Payment & Webhook Integrations**
* Architected a secure checkout pipeline integrating the **Stripe Checkout API** to generate dynamic, PCI-compliant payment links on the fly.
* Handled asynchronous order fulfillment securely by writing signature-validated **Stripe Webhook Handlers** (`checkout.session.completed`) to finalize transactions and clear cart states.

### **Multi-Tenant System Design**
* Created a comprehensive system architecture plan for scaling a single-tenant application into a multi-tenant **Software-as-a-Service (SaaS)** platform.
* Designed hybrid relational-document database schemas using **PostgreSQL JSONB** to enable tenant-specific metadata customization without database schema migrations.
* Designed local hardware integration architectures, establishing real-time WebSockets/SignalR bridges to trigger local network actions (e.g., printing commands) from serverless cloud backends.
