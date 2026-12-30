namespace DockCore.Sdk.Results;

/// <summary>Сохраняет значение первого подходящего обработчика, включая default(T).</summary>
public readonly struct ResultMatch<T>
{
    private readonly T? _result;
    private readonly bool _matched;

    internal ResultMatch(IResultCase value)
        => Pending = value;

    private ResultMatch(T result)
    {
        _result = result;
        _matched = true;
    }

    private IResultCase Pending => field ?? throw new InvalidOperationException(message: "Uninitialized match.");

    /// <summary>Обрабатывает успешный исход указанного типа.</summary>
    public ResultMatch<T> Success<TSuccess>(Func<TSuccess, T> handler)
        where TSuccess : ISuccessResult
        => Apply(handler: handler);

    /// <summary>Обрабатывает отказ указанного типа.</summary>
    public ResultMatch<T> Failure<TError>(Func<TError, T> handler)
        where TError : IFaultedResult
        => Apply(handler: handler);

    /// <summary>Использует запасное значение только при отсутствии совпадения.</summary>
    public T Otherwise(T value)
    {
        if (_matched)
            return _result!;

        _ = Pending;
        return value;
    }

    /// <summary>Вызывает запасной обработчик только при отсутствии совпадения.</summary>
    public T Otherwise(Func<IResultCase, T> handler)
    {
        ArgumentNullException.ThrowIfNull(argument: handler);
        if (_matched)
            return _result!;

        return handler(arg: Pending);
    }

    /// <summary>Требует совпадения и сообщает тип необработанного исхода.</summary>
    public T Resolve()
    {
        if (!_matched)
            throw new UnmatchedResultException(type: Pending.GetType());

        return _result!;
    }

    private ResultMatch<T> Apply<TCase>(Func<TCase, T> handler)
        where TCase : IResultCase
    {
        ArgumentNullException.ThrowIfNull(argument: handler);
        if (_matched || Pending is not TCase value)
            return this;

        return new ResultMatch<T>(result: handler(arg: value));
    }
}
