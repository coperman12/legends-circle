using LegendsCircle.Core.Members;
using Microsoft.AspNetCore.Mvc;

namespace LegendsCircle.Web.Infrastructure;

/// <summary>The number of unread notifications in the header. Part of every page, so it never fails one.</summary>
[ViewComponent(Name = "UnreadBadge")]
public sealed class UnreadBadge(INotifications notifications, ILogger<UnreadBadge> logger) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        try
        {
            return View(await notifications.UnreadCountAsync(HttpContext.User.MemberId(), HttpContext.RequestAborted));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Could not count unread notifications");
            return View(0);
        }
    }
}
