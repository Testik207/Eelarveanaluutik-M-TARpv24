using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Eelarveanaluutik.Api.Live;

[Authorize(Roles = "User,Admin")]
public class ImportHub : Hub
{
    public static string UserGroup(Guid userId) => "user-" + userId.ToString("D");

    public override async Task OnConnectedAsync()
    {
        if (!Guid.TryParse(Context.User?.FindFirstValue("sub"), out var userId))
        {
            Context.Abort();
            return;
        }
        await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(userId));
        await base.OnConnectedAsync();
    }
}
