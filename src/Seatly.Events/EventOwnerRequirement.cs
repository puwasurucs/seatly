using System.Security.Claims;

using Microsoft.AspNetCore.Authorization;

using Seatly.Events.Data;

namespace Seatly.Events;

/// <summary>An organizer manages only their own events, and an admin manages all of them.</summary>
internal sealed class EventOwnerRequirement : IAuthorizationRequirement
{
    public static readonly EventOwnerRequirement Instance = new();
}

internal sealed class EventOwnerHandler : AuthorizationHandler<EventOwnerRequirement, EventRecord>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, EventOwnerRequirement requirement, EventRecord resource)
    {
        bool isOwner = context.User.IsInRole(nameof(UserRole.Organizer))
            && context.User.FindFirstValue(ClaimTypes.NameIdentifier) == resource.OrganizerId.ToString();

        if (isOwner || context.User.IsInRole(nameof(UserRole.Admin)))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}