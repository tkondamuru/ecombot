using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Azure.Functions.Worker;
using Azure.Data.Tables;
using Telegram.Bot;
using EcomBot.Api.Services;
using EcomBot.Api.Models;
using Microsoft.Extensions.Logging;
using System;
using System.IO;

var host = new HostBuilder()
    .ConfigureFunctionsWebApplication()
    .ConfigureServices((context, services) => {
        services.AddApplicationInsightsTelemetryWorkerService();
        services.ConfigureFunctionsApplicationInsights();

        // Root directory and Data directory
        string rootPath = AppContext.BaseDirectory;
        string dataPath = Path.Combine(rootPath, "Data");
        
        // Register DataSettings for DI
        services.AddSingleton(new DataSettings { RootPath = rootPath, DataPath = dataPath });

        // Azure Table Storage
        string tableConn = Environment.GetEnvironmentVariable("AzureWebJobsStorage") ?? "UseDevelopmentStorage=true";
        services.AddSingleton(new TableServiceClient(tableConn));

        // Telegram Bot Client
        var botToken = Environment.GetEnvironmentVariable("TelegramBotToken");
        if (string.IsNullOrEmpty(botToken))
        {
            // Register a dummy client so the host can start for Ping tests
            services.AddSingleton<ITelegramBotClient>(new TelegramBotClient("123456:DUMMY_TOKEN_FOR_STARTUP"));
        }
        else
        {
            services.AddSingleton<ITelegramBotClient>(new TelegramBotClient(botToken));
        }

        // Agent Service (OpenAI Function Calling)
        services.AddSingleton<IAgentService, AgentService>();

        // Services
        services.AddSingleton<IMenuService, MenuService>();
        services.AddSingleton<IChatService, ChatService>();
        services.AddSingleton<ICartService, CartService>();
        services.AddSingleton<IOrderService, OrderService>();

        // Enable CORS
        services.AddCors(options =>
        {
            options.AddDefaultPolicy(builder =>
            {
                builder.AllowAnyOrigin()
                       .AllowAnyMethod()
                       .AllowAnyHeader();
            });
        });
    })
    .Build();

host.Run();
