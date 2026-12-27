using System.Data.Common;
using System.Reflection;
using Marina.Application.Abstractions;
using Marina.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Marina.Infrastructure.Messaging;

internal sealed class Dispatcher(IServiceProvider serviceProvider) : IDispatcher
{
    public Task<Result<TResponse>> SendAsync<TResponse>(ICommand<TResponse> command, CancellationToken ct = default)
        => ExecuteAsync<TResponse>(command, typeof(ICommandHandler<,>), transactional: true, ct);

    public Task<Result<TResponse>> QueryAsync<TResponse>(IQuery<TResponse> query, CancellationToken ct = default)
        => ExecuteAsync<TResponse>(query, typeof(IQueryHandler<,>), transactional: false, ct);

    private async Task<Result<TResponse>> ExecuteAsync<TResponse>(
        object message,
        Type handlerOpenGenericType,
        bool transactional,
        CancellationToken ct)
    {
        var messageType = message.GetType();
        var handlerType = handlerOpenGenericType.MakeGenericType(messageType, typeof(TResponse));
        var handler = serviceProvider.GetService(handlerType)
            ?? throw new InvalidOperationException(
                $"No handler registered for message '{messageType.Name}' returning '{typeof(TResponse).Name}'.");

        var handleMethod = handlerType.GetMethod("Handle")
            ?? throw new InvalidOperationException($"Handler '{handlerType.Name}' has no Handle method.");

        if (!transactional)
        {
            var readTask = (Task<Result<TResponse>>)handleMethod.Invoke(handler, [message, ct])!;
            return await readTask.ConfigureAwait(false);
        }

        var unitOfWork = serviceProvider.GetRequiredService<IUnitOfWork>();
        await unitOfWork.BeginAsync(ct).ConfigureAwait(false);

        try
        {
            var writeTask = (Task<Result<TResponse>>)handleMethod.Invoke(handler, [message, ct])!;
            var result = await writeTask.ConfigureAwait(false);

            if (result.IsSuccess)
            {
                await unitOfWork.CommitAsync(ct).ConfigureAwait(false);
            }
            else
            {
                await unitOfWork.RollbackAsync(ct).ConfigureAwait(false);
            }

            return result;
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            await SafeRollbackAsync(unitOfWork).ConfigureAwait(false);
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
        catch
        {
            await SafeRollbackAsync(unitOfWork).ConfigureAwait(false);
            throw;
        }
    }

    private static async Task SafeRollbackAsync(IUnitOfWork unitOfWork)
    {
        try
        {
            await unitOfWork.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch
        {
            // Preserve the original exception; the connection is disposed with the request scope.
        }
    }
}

internal sealed class DapperUnitOfWork(IDbConnectionFactory connectionFactory) : IUnitOfWork
{
    private DbConnection? _connection;
    private DbTransaction? _transaction;

    public DbConnection Connection => _connection
        ?? throw new InvalidOperationException("Unit of work has not been started.");

    public DbTransaction? Transaction => _transaction;

    public async Task BeginAsync(CancellationToken ct = default)
    {
        if (_transaction is not null)
        {
            throw new InvalidOperationException("Unit of work is already started.");
        }

        _connection ??= await connectionFactory.OpenAsync(ct).ConfigureAwait(false);
        _transaction = await _connection.BeginTransactionAsync(ct).ConfigureAwait(false);
    }

    public async Task CommitAsync(CancellationToken ct = default)
    {
        if (_transaction is null)
        {
            return;
        }

        await _transaction.CommitAsync(ct).ConfigureAwait(false);
        await _transaction.DisposeAsync().ConfigureAwait(false);
        _transaction = null;
    }

    public async Task RollbackAsync(CancellationToken ct = default)
    {
        if (_transaction is null)
        {
            return;
        }

        await _transaction.RollbackAsync(ct).ConfigureAwait(false);
        await _transaction.DisposeAsync().ConfigureAwait(false);
        _transaction = null;
    }

    public async ValueTask DisposeAsync()
    {
        if (_transaction is not null)
        {
            try
            {
                await _transaction.DisposeAsync().ConfigureAwait(false);
            }
            finally
            {
                _transaction = null;
            }
        }

        if (_connection is not null)
        {
            await _connection.DisposeAsync().ConfigureAwait(false);
            _connection = null;
        }
    }
}
