namespace Crimo.Domain.Contacts;

/// <summary>Etapas do funil (RN-015).</summary>
public enum Stage
{
    New,
    InService,
    Qualified,
    Visit,
    Negotiation,
    Won,
    Lost,
}
