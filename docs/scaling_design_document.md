# EcomBot SaaS: Multi-Tenant Scaling Design Document (Azure-Focused)

This document outlines the architectural changes required to scale the **EcomBot** platform from a single-tenant MVP into a multi-tenant Software-as-a-Service (SaaS) platform using your **$30–$40/month Azure Credit**.

---

## 1. High-Level Architecture

The platform must dynamically route traffic from multiple Telegram bots and Stripe webhooks to the correct shop data records.

```mermaid
graph TD
    Telegram[Telegram Users] -->|Send Message| BotGateway[Azure Functions / API Gateway]
    Stripe[Stripe Webhook] -->|Payment Callback| BotGateway
    ManagerApp[Flutter Manager App / Tablet] -->|SignalR / WebSockets| BotGateway
    
    subgraph Azure Cloud Compute
        BotGateway -->|Route by ShopId/Token| BotEngine[Core Bot Engine]
        BotEngine -->|LLM Agent Call| OpenAI[OpenAI API / Azure OpenAI]
    end
    
    subgraph Azure Data Storage
        BotEngine -->|Read/Write| DB[(Azure Database for PostgreSQL)]
    end
    
    subgraph Shop Kitchen
        ManagerApp -->|ESC/POS Commands| Printer[Thermal Receipt Printer]
    end
```

### Multi-Tenant Webhook Routing Flow
1. **Dynamic Webhook Registration:** During shop onboarding, we register the bot token and call Telegram's `setWebhook` endpoint. We configure the webhook URL with a path parameter: `https://<your-functions-app>.azurewebsites.net/api/webhook/telegram/{ShopId}`.
2. **Context Resolution:** When a webhook triggers, the HTTP function extracts the `ShopId` from the route parameter, queries the database for the shop's specific bot token, system prompt, database schema, and instantiates the `ITelegramBotClient` dynamically.
3. **Stripe Session Metadata:** When initializing a Stripe Checkout session, the `ShopId` is added to the metadata dictionary. The Stripe webhook (`StripeWebhookFunction`) uses this metadata to credit the correct merchant.

---

## 2. Azure Database Options & Recommendation

To maintain relational integrity while allowing "one-shot" schema-less metadata, we evaluated options fitting the **$30–$40/month Azure Credit** limit:

| Database Option | Estimated Monthly Cost | Pros | Cons |
| :--- | :--- | :--- | :--- |
| **Azure Database for PostgreSQL**<br>*(Flexible Server - Burstable B1ms)* | **~$16.00 – $18.00 / mo**<br>(Compute + 32GB Storage) | Native `JSONB` for schema-less data; standard Postgres; fits budget comfortably. | No auto-pause; billing is constant. |
| **Azure SQL Database**<br>*(Serverless - General Purpose)* | **~$5.00 – $10.00 / mo**<br>(If auto-paused most of the day) | Auto-pauses when idle; native SQL Server JSON query functions (`JSON_VALUE`). | 10-15 second cold start to wake up the database when a request arrives. |
| **Azure Cosmos DB**<br>*(Serverless NoSQL API)* | **~$0.00 – $5.00 / mo**<br>(Includes 25GB free tier) | Native JSON document model; extremely cheap. | Relational queries (like joins for reports) are complex to write and execute. |
| **Azure Table Storage**<br>*(Current MVP)* | **<$1.00 / mo** | Virtually free. | Poor querying (limited to RowKey/PartitionKey index). |

### Final Recommendation: Azure Database for PostgreSQL (Flexible Server B1ms)
This option provides the best balance of relational database power and flexible document storage using `JSONB`. It is fully hosted, highly reliable, and costs **~$17/month**, leaving ample credit budget for Azure Functions execution and OpenAI API calls.

---

## 3. Dynamic "One-Shot" Custom Attributes
To support adding custom variables to menus and shops independently (e.g., Shop A wants to track `cooking_time` for their items, while Shop B wants to track `calories` and `allergens`), we leverage Postgres's `jsonb` field.

### Conceptual Schema Definition
```sql
CREATE TABLE shops (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    name VARCHAR(255) NOT NULL,
    bot_token VARCHAR(255) NOT NULL,
    stripe_secret_key VARCHAR(255) NOT NULL,
    custom_settings JSONB DEFAULT '{}'::jsonb, -- Store dynamic parameters (tax rates, working hours)
    created_at TIMESTAMP WITH TIME ZONE DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE menu_items (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    shop_id UUID REFERENCES shops(id) ON DELETE CASCADE,
    name VARCHAR(255) NOT NULL,
    price DECIMAL(10,2) NOT NULL,
    category VARCHAR(100) NOT NULL,
    metadata JSONB DEFAULT '{}'::jsonb -- Dynamic shop-specific metadata (is_veg, allergens, spice)
);
```

### Fetching dynamic custom fields in C# / Entity Framework
```csharp
// Retrieve gluten-free menu items for a specific tenant
var gfItems = await dbContext.MenuItems
    .Where(m => m.ShopId == shopId && 
                EF.Functions.JsonContains(m.Metadata, "{\"is_gluten_free\": true}"))
    .ToListAsync();
```

---

## 4. Compute Layer: Azure Functions (Dotnet Isolated)

Azure Functions remains the most cost-effective hosting choice ($0/month for millions of requests). To optimize responsiveness and address cold starts:
- **Dependency Injection:** Initialize database clients, HTTP clients, and LLM orchestration logic as **Singletons** to reuse connections across executions.
- **Warm-Up Poller:** Configure an Azure logic app or a simple timed serverless function to request the bot's health check endpoints once every 5 minutes to prevent the Function instance from scaling down to zero.

---

## 5. Mobile Framework (Flutter) Strategy

A single **Flutter** codebase can target two critical interfaces:

1. **Kitchen Manager App (Internal):** Used by restaurant staff to view pending orders, change item availabilities, and print receipts.
2. **Dynamic Client App (Optional):** A white-labeled app template compiled with custom brand configurations (colors, logo, shop ID) for each merchant.

---

## 6. Kitchen Receipt Printer Integration

A core requirement for food merchants is automatic order printing on thermal POS receipt printers (ESC/POS). Since Azure Functions cannot communicate with local hardware behind local network NATs/firewalls, we use a bridge:

```mermaid
sequenceDiagram
    participant Stripe as Stripe / Webhook
    participant DB as Azure PostgreSQL
    participant Manager as Flutter Manager App (Kitchen Tablet)
    participant Printer as ESC/POS Printer (Bluetooth/LAN)

    Stripe->>DB: Webhook confirms payment; writes Paid Order
    DB-->>Manager: Realtime Event (SignalR / Supabase stream) triggers new order
    Note over Manager: Flutter app formats order<br/>into ESC/POS raw bytes
    Manager->>Printer: Send ESC/POS commands over Wi-Fi (socket) or Bluetooth
    Printer-->>Printer: Print receipt automatically!
```

### Bridging Methods
* **The Flutter Tablet App (Recommended):** The kitchen mounts an Android tablet running the Flutter manager app. The app connects to the backend using WebSockets or **Azure SignalR Service**. When a new order arrives, the tablet builds the ESC/POS byte array and prints to the local network/Bluetooth printer.
* **Epson ePOS-Print / Star CloudPRNT:** High-end printers poll a cloud API endpoint directly (`https://<app>.azurewebsites.net/api/printers/poll`) to retrieve pending print queues.

---

## 7. Azure Credit-Budget Breakdown (Up to 50 active shops)

| Component | Service Used | Estimated Monthly Cost |
| :--- | :--- | :--- |
| **Database** | Azure Database for PostgreSQL (Flexible Server B1ms + 32GB Storage) | ~$17.00 |
| **Compute** | Azure Functions (Consumption tier, 1M free requests/mo) | $0.00 |
| **Realtime Gateway**| Azure SignalR Service (Free tier - 20k connections/day) | $0.00 |
| **AI LLM API** | OpenAI API (GPT-4o mini inference) | ~$10.00 (based on traffic) |
| **Static Web Hosting**| Azure Static Web Apps (Free tier for management web dashboards) | $0.00 |
| **Total Estimated Cost** | | **~$27.00 / month** |

*This configuration easily fits inside your **$30–$40/month Azure Credit**, with a safe overhead buffer.*
