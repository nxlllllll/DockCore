namespace DockCore.Sdk.Results;

/// <summary>Выполняет все подходящие действия в порядке объявления.</summary>
public readonly struct ResultFlow<TResult> where TResult : struct, IResult
{
    private readonly TResult _result;

    internal ResultFlow(TResult result)
        => _result = result;

    /// <summary>Выполняет действие для любого успеха.</summary>
    public ResultFlow<TResult> Success(Action action)
    {
        ArgumentNullException.ThrowIfNull(argument: action);
        if (_result.IsSuccess)
            action();

        return this;
    }

    /// <summary>Выполняет действие для выбранного успеха.</summary>
    public ResultFlow<TResult> Success<TSuccess>(Action<TSuccess> action)
        where TSuccess : ISuccessResult
        => Apply(action: action);

    /// <summary>Выполняет действие для любой ошибки.</summary>
    public ResultFlow<TResult> Failure(Action<IFaultedResult> action)
        => Apply(action: action);

    /// <summary>Выполняет действие для выбранной ошибки.</summary>
    public ResultFlow<TResult> Failure<TError>(Action<TError> action)
        where TError : IFaultedResult
        => Apply(action: action);

    /// <summary>Переходит от действий к выбору одного значения.</summary>
    public ResultMatch<T> Match<T>()
        => new ResultMatch<T>(value: _result.Case);

    /// <summary>Возвращает исходный результат.</summary>
    public TResult Complete()
    {
        _ = _result.Case;
        return _result;
    }

    private ResultFlow<TResult> Apply<TCase>(Action<TCase> action)
        where TCase : IResultCase
    {
        ArgumentNullException.ThrowIfNull(argument: action);
        if (_result.Case is TCase value)
            action(obj: value);

        return this;
    }
}
