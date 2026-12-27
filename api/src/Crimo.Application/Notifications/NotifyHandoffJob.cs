using Crimo.Application.Jobs;
using Crimo.Domain.Conversations;

namespace Crimo.Application.Notifications;

/// <summary>Avisar o corretor de que uma conversa espera por ele.</summary>
public record NotifyHandoffJob(Guid HandoffId)
{
    public const string Type = "NotifyHandoff";

    /// <summary>Um aviso na hora e outros se ele não responder (RN-017). Os intervalos são Hipótese (Q-24).</summary>
    private static readonly TimeSpan[] Delays = [TimeSpan.Zero, TimeSpan.FromHours(1), TimeSpan.FromHours(3)];

    /// <summary>Todos já ficam marcados com a transferência; os que sobrarem não fazem nada depois que ela se encerra.</summary>
    public static void Schedule(IJobQueue jobs, Handoff handoff)
    {
        foreach (var delay in Delays)
        {
            jobs.Add(Type, new NotifyHandoffJob(handoff.Id), handoff.OpenedAt + delay);
        }
    }
}
