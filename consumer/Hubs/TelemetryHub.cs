using CanTelemetry.Consumer.Models;
using Microsoft.AspNetCore.SignalR;

namespace CanTelemetry.Consumer.Hubs;

public class TelemetryHub : Hub
{
    public async Task BroadcastStats(VehicleStatsDto dto)
    {
        await Clients.All.SendAsync("TelemetryUpdated", dto);
    }
}

