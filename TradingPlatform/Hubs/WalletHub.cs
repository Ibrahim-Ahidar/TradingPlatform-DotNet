using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace TradingPlatform.Hubs;

/// <summary>Signed-in users only: "WalletUpdated" is sent to the owner of the wallet.</summary>
[Authorize]
public class WalletHub : Hub;
