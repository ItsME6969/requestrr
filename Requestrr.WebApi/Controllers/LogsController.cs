using System;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Requestrr.WebApi.Logging;

namespace Requestrr.WebApi.Controllers
{
    [ApiController]
    [Authorize]
    [Route("/api/logs")]
    public class LogsController : ControllerBase
    {
        private readonly LogStore _logStore;
        private readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };

        public LogsController(LogStore logStore)
        {
            _logStore = logStore;
        }

        [HttpGet]
        public IActionResult Get([FromQuery] int skip = 0, [FromQuery] int take = 100, [FromQuery] string level = null, [FromQuery] string category = null, [FromQuery] string search = null, [FromQuery] DateTime? from = null, [FromQuery] DateTime? to = null, [FromQuery] bool includeDiagnostics = false)
        {
            skip = Math.Max(0, skip);
            take = Math.Clamp(take, 1, 500);
            var page = _logStore.GetPage(skip, take, level, category, search, from, to, includeDiagnostics);
            return Ok(new { entries = page.Entries, total = page.Total, hasMore = page.HasMore });
        }

        [HttpDelete]
        public IActionResult Delete()
        {
            _logStore.Clear();
            return NoContent();
        }

        [HttpGet("ws")]
        public async Task Stream(CancellationToken cancellationToken)
        {
            if (!HttpContext.WebSockets.IsWebSocketRequest)
            {
                Response.StatusCode = 400;
                return;
            }

            using var socket = await HttpContext.WebSockets.AcceptWebSocketAsync();
            using var subscription = _logStore.Subscribe();
            try
            {
                await foreach (var message in subscription.Reader.ReadAllAsync(cancellationToken))
                {
                    var payload = JsonSerializer.SerializeToUtf8Bytes(message, _jsonOptions);
                    await socket.SendAsync(payload, WebSocketMessageType.Text, true, cancellationToken);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (WebSocketException)
            {
            }
        }
    }
}
