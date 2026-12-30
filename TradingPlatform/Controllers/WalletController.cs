using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TradingPlatform.Services;

namespace TradingPlatform.Controllers;

[ApiController]
[Authorize]
[Route("api/wallet")]
public class WalletController(WalletService wallets) : ControllerBase
{
    public record AmountRequest(decimal Amount);

    private int UserId => User.UserId();

    [HttpGet]
    public async Task<IActionResult> Get() => Ok(await wallets.GetAsync(UserId));

    [HttpGet("transactions")]
    public async Task<IActionResult> Transactions() => Ok(await wallets.GetTransactionsAsync(UserId));

    [HttpPost("deposit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Deposit(AmountRequest request) =>
        Respond(await wallets.DepositAsync(UserId, request.Amount));

    [HttpPost("withdraw")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Withdraw(AmountRequest request) =>
        Respond(await wallets.WithdrawAsync(UserId, request.Amount));

    private IActionResult Respond(OperationResult result) => result.Success ? Ok(result) : BadRequest(result);
}
