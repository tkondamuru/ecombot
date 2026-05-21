using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using EcomBot.Api.Models;

namespace EcomBot.Api.Functions
{
    public class PingFunction
    {
        private readonly ILogger _logger;
        private readonly DataSettings _dataSettings;

        public PingFunction(ILoggerFactory loggerFactory, DataSettings dataSettings)
        {
            _logger = loggerFactory.CreateLogger<PingFunction>();
            _dataSettings = dataSettings;
        }

        [Function("Ping")]
        public async Task<IActionResult> Run(
            [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "ping")] HttpRequest req)
        {
            _logger.LogInformation("Ping request received. Starting Health Check.");

            var sb = new StringBuilder();
            sb.AppendLine("Pong! EcomBot API Health Check");
            sb.AppendLine("-----------------------------------");

            try
            {
                if (_dataSettings == null)
                {
                    _logger.LogError("DataSettings is null!");
                    sb.AppendLine("[ERROR] DataSettings was not injected correctly.");
                }
                else
                {
                    _logger.LogInformation("Using Data Path: {Path}", _dataSettings.DataPath);
                    sb.AppendLine($"Target Path: {_dataSettings.DataPath}");
                    
                    string[] essentialFiles = { "Customer.txt", "Delivery.txt", "AutoPart.txt", "Sundry.txt", "MMY.txt" };

                    foreach (var file in essentialFiles)
                    {
                        try
                        {
                            var fullPath = Path.Combine(_dataSettings.DataPath ?? "", file);
                            
                            if (File.Exists(fullPath))
                            {
                                long size = new FileInfo(fullPath).Length;
                                sb.AppendLine($"{file.PadRight(15)}: [OK] ({size / 1024} KB)");
                            }
                            else
                            {
                                sb.AppendLine($"{file.PadRight(15)}: [MISSING]");
                            }
                        }
                        catch (Exception ex)
                        {
                            sb.AppendLine($"{file.PadRight(15)}: [ERROR] {ex.Message}");
                        }
                    }
                }
            }
            catch (Exception globalEx)
            {
                sb.AppendLine($"[CRITICAL ERROR] {globalEx.Message}");
            }

            return new ContentResult
            {
                Content = sb.ToString(),
                ContentType = "text/plain",
                StatusCode = 200
            };
        }
    }
}
