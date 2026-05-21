# EcomBot Deployment Guide

This document provides the Azure CLI commands required to provision the infrastructure for the EcomBot Backend API.

## Prerequisites
- An active Azure Subscription.
- Azure CLI or Azure Cloud Shell access.

## Infrastructure Provisioning (Azure CLI)

Run these commands in your Azure Cloud Shell (Bash):

```bash
# 1. Define Variables (Update these if needed)
RESOURCE_GROUP="rg-ecombot-prod"
LOCATION="eastus"
STORAGE_ACCOUNT="stecombotdata" # Must be unique across Azure
FUNCTION_APP="func-ecombot-api"   # Must be unique across Azure

# 2. Create the Resource Group
az group create --name $RESOURCE_GROUP --location $LOCATION

# 3. Create the Storage Account (LRS is sufficient for MVP)
az storage account create \
    --name $STORAGE_ACCOUNT \
    --location $LOCATION \
    --resource-group $RESOURCE_GROUP \
    --sku Standard_LRS

# 4. Create the Function App (Isolated Worker, .NET 8)
az functionapp create \
    --name $FUNCTION_APP \
    --storage-account $STORAGE_ACCOUNT \
    --resource-group $RESOURCE_GROUP \
    --consumption-plan-location $LOCATION \
    --runtime dotnet-isolated \
    --functions-version 4 \
    --os-type Windows \
    --runtime-version 10
```

## Configuration (Environment Variables)

After creation, you must configure the following application settings in the Azure Portal or via CLI:

```bash
# Set your Telegram and AI credentials
az functionapp config appsettings set --name $FUNCTION_APP --resource-group $RESOURCE_GROUP --settings \
    TelegramBotToken="YOUR_TELEGRAM_TOKEN" \
    AzureOpenAIKey="YOUR_AI_KEY" \
    AzureOpenAIEndpoint="YOUR_AI_ENDPOINT" \
    AzureOpenAIDeployment="YOUR_AI_DEPLOYMENT_NAME"
```

## Local Development
To test locally, ensure your `local.settings.json` matches these keys and that you are running **Azurite** for local table storage.

az functionapp deployment source config-zip --resource-group rg-ecombot-prod --name func-ecombot-api --src "/home/tejasvi/ecombot-api-Release.zip"

https://func-ecombot-api.azurewebsites.net/api/setup/webhook?url=https://func-ecombot-api.azurewebsites.net/api/TelegramWebhook
