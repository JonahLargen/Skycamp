namespace Skycamp.ApiService.Common.Cqrs;

// The pipeline tells reads from writes by these types. All of them travel over the FastEndpoints command bus.
public interface IQuery<out TResult> : FastEndpoints.ICommand<TResult>;

public interface IWriteMessage;

public interface ICommand : FastEndpoints.ICommand, IWriteMessage;

public interface ICommand<out TResult> : FastEndpoints.ICommand<TResult>, IWriteMessage;

public interface IQueryHandler<in TQuery, TResult> : FastEndpoints.ICommandHandler<TQuery, TResult>
    where TQuery : IQuery<TResult>;

public interface ICommandHandler<in TCommand> : FastEndpoints.ICommandHandler<TCommand>
    where TCommand : ICommand;

public interface ICommandHandler<in TCommand, TResult> : FastEndpoints.ICommandHandler<TCommand, TResult>
    where TCommand : ICommand<TResult>;
