# EcomBot

A serverless Telegram e-commerce bot powered by OpenAI Function Calling (Tools) and Stripe Checkout payments.

---

## 🚀 Key Features

* **LLM-Powered Chat Agent:** Integrates OpenAI's Chat Completion API with custom tools (`search_menu`, `add_to_cart`, `remove_from_cart`) to interact with customers in natural language, recommend items, and manage shopping carts dynamically.
* **Stateless Chat Memory:** Stores conversational history in Azure Table Storage to maintain context (15-message sliding window) across stateless webhook invocations.
* **Secure Stripe Payments:** Generates Stripe Checkout links dynamically during user checkout and processes payment confirmations using Stripe webhook events (`checkout.session.completed`).
* **Admin Dashboard:** Includes a management web interface (`admin.html`) to manage menu items, create dietary tags, and trigger an **AI Auto-Categorizer** to automatically update menu items with search tags.
* **Serverless Compute:** Designed to run fully serverless on Azure Functions (Dotnet Isolated Worker) to ensure high scalability and near-zero idle hosting costs.

---

## 🛠️ Technology Stack

* **Language/Framework:** .NET 10 C# (Isolated Worker)
* **Compute:** Azure Functions (V4)
* **Database/Persistence:** Azure Table Storage (for Conversations, Carts, Orders, and Menu data)
* **LLM Engine:** OpenAI / Azure OpenAI (using the `Azure.AI.OpenAI` SDK with function calling)
* **Telegram Client:** `Telegram.Bot` (v22.x)
* **Payment Client:** `Stripe.net` (v51.1.x)

---

## 📂 Project Structure

```
├── EcomBot.Api/
│   ├── Functions/
│   │   ├── TelegramWebhook.cs          # Main entrypoint for Telegram messages
│   │   ├── StripeWebhookFunction.cs    # Handles Stripe payment confirmations
│   │   ├── MenuFunctions.cs            # API endpoints for admin dashboard
│   │   └── PingFunction.cs             # Testing and diagnostic endpoint
│   ├── Services/
│   │   ├── AgentService.cs             # LLM orchestration and OpenAI tool definitions
│   │   ├── MenuService.cs              # Menu CRUD operations in Table Storage
│   │   └── RestaurantRepositories.cs   # Cart, Order, and Chat History Table clients
│   ├── Models/                         # Table Entities, DTOs, and schemas
│   ├── Web/
│   │   └── admin.html                  # Admin management dashboard
│   └── local.settings.json             # Local configuration file (ignored by Git)
├── docs/
│   ├── deployment.md                   # Azure CLI commands to provision infrastructure
│   ├── scaling_design_document.md      # SaaS multi-tenant architectural design
│   └── llm_qa.md                       # Q&A regarding OpenAI tools and context
└── README.md                           # Main project documentation
```

---

## 💻 Local Development Setup

### 1. Prerequisites
* Install [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
* Install [Azurite](https://learn.microsoft.com/en-us/azure/storage/common/storage-use-azurite) (or use an active Azure Storage connection string).
* Create a Telegram Bot via BotFather and obtain a `TelegramBotToken`.
* Obtain a Stripe test API `SecretKey` and set up a Stripe CLI forwarder to get a `StripeWebhookSecret`.
* Obtain an OpenAI API / Azure OpenAI key.

### 2. Configuration
Create a `local.settings.json` file inside the `EcomBot.Api/` directory:

```json
{
  "IsEncrypted": false,
  "Values": {
    "AzureWebJobsStorage": "UseDevelopmentStorage=true",
    "FUNCTIONS_WORKER_RUNTIME": "dotnet-isolated",
    "TelegramBotToken": "YOUR_TELEGRAM_BOT_TOKEN",
    "StripeSecretKey": "YOUR_STRIPE_SECRET_KEY",
    "StripeWebhookSecret": "YOUR_STRIPE_WEBHOOK_SECRET",
    "AzureOpenAIKey": "YOUR_OPENAI_KEY",
    "AzureOpenAIEndpoint": "YOUR_OPENAI_ENDPOINT",
    "AzureOpenAIDeployment": "YOUR_OPENAI_DEPLOYMENT"
  }
}
```

### 3. Run the Application
1. Start your local Azurite storage emulator.
2. Build and run the Function app:
   ```bash
   cd EcomBot.Api
   dotnet build
   dotnet run
   ```

---

## 🌐 Production Deployment

Refer to the [deployment guide](docs/deployment.md) for full instructions on provisioning Azure resources (Resource Group, Storage Account, and Function App) and deploying your compiled zip binaries.
