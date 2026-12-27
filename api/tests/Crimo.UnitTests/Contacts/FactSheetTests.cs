using Crimo.Domain.Contacts;
using Xunit;

namespace Crimo.UnitTests.Contacts;

public class FactSheetTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;

    private readonly List<ContactFact> _all = [];
    private FactSheet Sheet => new(Guid.Empty, _all.Where(fact => fact.Status != FactStatus.Superseded));

    [Fact]
    public void Newer_answer_of_the_contact_replaces_the_older_one()
    {
        Declare("Crateús");
        Declare("crateus"); // o mesmo valor não gera outro registro
        Declare("Fortaleza");

        Assert.Equal([("Crateús", FactStatus.Superseded), ("Fortaleza", FactStatus.Declared)], Summary());
    }

    [Fact]
    public void What_the_broker_confirmed_is_never_replaced_by_the_contact()
    {
        Confirm(Declare("Crateús")!, "Crateús");
        Declare("Fortaleza");
        Declare("Sobral");
        Declare("Sobral");

        Assert.Equal(
            [("Crateús", FactStatus.Confirmed), ("Fortaleza", FactStatus.Superseded), ("Sobral", FactStatus.Conflict)],
            Summary());

        Declare("Crateús"); // voltou atrás
        Assert.Equal(FactStatus.Superseded, _all[^1].Status);
        Assert.Equal(3, _all.Count);
    }

    [Fact]
    public void Correction_keeps_what_the_contact_said()
    {
        var declared = Declare("Crateús")!;
        var corrected = Confirm(declared, " Novo Oriente ")!;

        Assert.Equal([("Crateús", FactStatus.Superseded), ("Novo Oriente", FactStatus.Confirmed)], Summary());
        Assert.Null(corrected.SourceMessageId);
        Assert.Null(Confirm(declared, "Crateús"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Broker_decides_the_conflict_for_either_side(int chosen)
    {
        Confirm(Declare("Crateús")!, "Crateús");
        Declare("Fortaleza");

        Confirm(_all[chosen], _all[chosen].Value);

        Assert.Equal(FactStatus.Confirmed, _all[chosen].Status);
        Assert.Equal(FactStatus.Superseded, _all[1 - chosen].Status);
    }

    [Fact]
    public void One_kind_does_not_touch_the_other()
    {
        Declare("Crateús");
        var other = Sheet.Declare(FactKind.PropertyType, "Casa", Guid.NewGuid(), Now);

        Assert.NotNull(other);
        Assert.Equal(FactStatus.Declared, _all[0].Status);
    }

    private ContactFact? Declare(string value) => Keep(Sheet.Declare(FactKind.Region, value, Guid.NewGuid(), Now));

    private ContactFact? Confirm(ContactFact fact, string value) => Keep(Sheet.Confirm(fact.Id, value, Now));

    private ContactFact? Keep(ContactFact? fact)
    {
        if (fact is not null && !_all.Contains(fact))
        {
            _all.Add(fact);
        }

        return fact;
    }

    private IEnumerable<(string, FactStatus)> Summary() => _all.Select(fact => (fact.Value, fact.Status));
}
