using Mediator;
using SddWiki.Domain;
using SddWiki.Persistence;

namespace SddWiki.Api.Common.Messaging;

/// <summary>
/// Every command runs in one database transaction: success = SaveChanges + COMMIT, a returned <see cref="Failure"/>
/// or an exception = ROLLBACK, so a refused command leaves nothing half-written. Queries do not go through it.
/// </summary>
public sealed class TransactionBehavior<TMessage, TResponse>(WikiDbContext db) : IPipelineBehavior<TMessage, TResponse>
    where TMessage : ICommand<TResponse>
    where TResponse : IOutcome
{
    public async ValueTask<TResponse> Handle(
        TMessage message,
        MessageHandlerDelegate<TMessage, TResponse> next,
        CancellationToken cancellationToken
    )
    {
        if (db.Database.CurrentTransaction is not null)
            return await next(message, cancellationToken);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var response = await next(message, cancellationToken);
        if (response.IsFailure)
        {
            await transaction.RollbackAsync(cancellationToken);
            db.ChangeTracker.Clear();
            return response;
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return response;
    }
}
