using System.Security.Cryptography;
using System.Text.Json;

using Microsoft.AspNetCore.DataProtection;

using Seatly.Events;

namespace Seatly.Web;

/// <summary>
/// Carries checked details through the check page. They are sealed, so the organizer publishes exactly what the page
/// showed, and nothing has to be stored before that.
/// </summary>
internal sealed class EventSeal(IDataProtectionProvider provider)
{
    private readonly IDataProtector _protector = provider.CreateProtector("Seatly.Web.EventSeal.v1");

    public string Seal(Guid organizerId, NewEvent newEvent)
    {
        return ForOrganizer(organizerId).Protect(JsonSerializer.Serialize(newEvent));
    }

    /// <returns>Null when the details were changed, or were sealed for another organizer.</returns>
    public NewEvent? Open(Guid organizerId, string sealedEvent)
    {
        try
        {
            string json = ForOrganizer(organizerId).Unprotect(sealedEvent);
            return JsonSerializer.Deserialize<NewEvent>(json);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private IDataProtector ForOrganizer(Guid organizerId)
    {
        return _protector.CreateProtector(organizerId.ToString());
    }
}