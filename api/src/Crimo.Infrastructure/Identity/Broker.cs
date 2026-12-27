using Microsoft.AspNetCore.Identity;

namespace Crimo.Infrastructure.Identity;

public class Broker : IdentityUser<Guid>
{
    public Broker() => Id = Guid.CreateVersion7();

    public required string Name { get; set; }

    /// <summary>Número do corretor na API do WhatsApp (<c>phone_number_id</c>). Diz de quem é a mensagem que chega.</summary>
    public string? WhatsAppPhoneNumberId { get; set; }
}
