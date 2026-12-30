using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradingPlatform.Models;
using TradingPlatform.Services;

namespace TradingPlatform.Controllers;

[ApiController]
[Authorize]
[Route("api/trading")]
public class TradingController(TradingService trading) : ControllerBase
{
    public record OrderRequest(int AssetId, [property: JsonConverter(typeof(JsonStringEnumConverter))] OrderSide Type,
        decimal Quantity, decimal? LimitPrice);

    private int UserId => User.UserId();

    [HttpGet("orders")]
    public async Task<IActionResult> Orders() => Ok(await trading.GetOrderHistoryAsync(UserId));

    [HttpGet("portfolio")]
    public async Task<IActionResult> Portfolio() => Ok(new
    {
        value = await trading.GetPortfolioValueAsync(UserId),
        positions = await trading.GetPortfolioAsync(UserId)
    });

    [HttpPost("orders")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Place(OrderRequest request) =>
        Respond(await trading.PlaceOrderAsync(UserId, request.AssetId, request.Type, request.Quantity, request.LimitPrice));

    [HttpPost("orders/{id:int}/cancel")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id) => Respond(await trading.CancelAsync(UserId, id));

    private IActionResult Respond(OperationResult result) => result.Success ? Ok(result) : BadRequest(result);
}
