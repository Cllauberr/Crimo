namespace Crimo.Domain.Contacts;

/// <summary>Dados de qualificação do cliente (RN-018).</summary>
public enum FactKind
{
    Interest,
    Region,
    PropertyType,
    PurchaseTimeframe,

    /// <summary>Renda que o cliente citou sem dizer se é só dele ou da família (MC-02).</summary>
    DeclaredIncome,
    FamilyIncome,
    Occupation,
    IncomeType,
    PaysRent,
    FirstProperty,
    Fgts,
    DownPayment,
}
