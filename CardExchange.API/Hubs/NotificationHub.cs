using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;

namespace CardExchange.API.Hubs
{
    [Authorize]
    public class NotificationHub : Hub
    {
        private readonly ILogger<NotificationHub> _logger;

        public NotificationHub(ILogger<NotificationHub> logger)
        {
            _logger = logger;
        }

        public override async Task OnConnectedAsync()
        {
            var userId = GetUserId();
            if (userId > 0)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, $"user_{userId}");
                _logger.LogInformation("Utente {UserId} connesso a NotificationHub (connId: {ConnId})", userId, Context.ConnectionId);
            }
            await base.OnConnectedAsync();
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            var userId = GetUserId();
            if (userId > 0)
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"user_{userId}");
                _logger.LogInformation("Utente {UserId} disconnesso da NotificationHub", userId);
            }
            await base.OnDisconnectedAsync(exception);
        }

        /// <summary>Tavoli da gioco di un negozio: chi guarda la pagina riceve "StoreTablesChanged" a ogni modifica.</summary>
        public Task WatchStoreTables(int storeId) =>
            storeId > 0 ? Groups.AddToGroupAsync(Context.ConnectionId, CardExchange.API.Services.Stores.PlayTableService.GroupName(storeId)) : Task.CompletedTask;

        public Task UnwatchStoreTables(int storeId) =>
            storeId > 0 ? Groups.RemoveFromGroupAsync(Context.ConnectionId, CardExchange.API.Services.Stores.PlayTableService.GroupName(storeId)) : Task.CompletedTask;

        private int GetUserId()
        {
            var claim = Context.User?.FindFirst(ClaimTypes.NameIdentifier);
            return claim != null && int.TryParse(claim.Value, out var id) ? id : 0;
        }
    }
}
