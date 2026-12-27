using Microsoft.AspNetCore.Identity;

namespace Crimo.Infrastructure.Identity;

public class Broker : IdentityUser<Guid>
{
    public Broker() => Id = Guid.CreateVersion7();

    public required string Name { get; set; }
}
