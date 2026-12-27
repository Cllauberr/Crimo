using System.ComponentModel.DataAnnotations;
using Crimo.Domain.Knowledge;

namespace Crimo.Api.Knowledge;

[AttributeUsage(AttributeTargets.Property)]
public sealed class PriceAttribute()
    : ValidationAttribute("Informe um valor de R$ 0,01 a R$ 9.999.999.999,99, com até duas casas decimais.")
{
    public override bool IsValid(object? value) => value is null || (value is decimal price && Property.IsValidPrice(price));
}
