using System.ComponentModel.DataAnnotations;

namespace Crimo.Api;

/// <summary>Recusa caracteres que o banco não grava ou que quebram a comparação de textos.</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class PlainTextAttribute() : RegularExpressionAttribute(@"[^\p{Cc}\p{Cn}]*")
{
    public override string FormatErrorMessage(string name) => "Há um caractere que não pode ser usado.";
}
