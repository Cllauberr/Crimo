using Crimo.Application.Jobs;
using Crimo.Domain.Contacts;

namespace Crimo.Application.Contacts;

/// <summary>Retomar a conversa com o cliente na data marcada (RF-011).</summary>
public record FollowUpJob(Guid ActionId)
{
    public const string Type = "FollowUp";

    /// <summary>Chame de novo quando a data mudar. O trabalho da data antiga não encontra o que fazer.</summary>
    public static void Schedule(IJobQueue jobs, NextAction action)
    {
        if (action is { Type: NextActionType.FollowUp, Status: NextActionStatus.Pending })
        {
            jobs.Add(Type, new FollowUpJob(action.Id), action.DueAt);
        }
    }
}
