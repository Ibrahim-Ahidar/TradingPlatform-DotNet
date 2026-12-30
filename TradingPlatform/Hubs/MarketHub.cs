using Microsoft.AspNetCore.SignalR;

namespace TradingPlatform.Hubs;

/// <summary>Public: the server pushes "PriceUpdated". No client method.</summary>
public class MarketHub : Hub;
