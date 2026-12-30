using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using TradingPlatform.Controllers;

namespace TradingPlatform.Components.Shared;

/// <summary>Base of the protected pages: the user id comes from the authentication state only.</summary>
public abstract class UserPage : ComponentBase
{
    [CascadingParameter] private Task<AuthenticationState> AuthenticationState { get; set; } = null!;

    protected int UserId { get; private set; }

    protected override async Task OnInitializedAsync()
    {
        UserId = (await AuthenticationState).User.UserId();
        await LoadAsync();
    }

    protected abstract Task LoadAsync();
}
