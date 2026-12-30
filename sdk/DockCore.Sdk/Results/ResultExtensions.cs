using System.Diagnostics.CodeAnalysis;

namespace DockCore.Sdk.Results;

/// <summary>Проверка исхода и начало цепочки обработки.</summary>
public static class ResultExtensions
{
    extension<TResult>(TResult result) where TResult : struct, IResult
    {
        /// <summary>Проверенный вариант объединения.</summary>
        public IResultCase Case => RequireCase(value: result.Value);

        /// <summary>Операция завершилась успешно.</summary>
        public bool IsSuccess => result.Case is ISuccessResult;

        /// <summary>Операция отклонена.</summary>
        public bool IsFailure => result.Case is IFaultedResult;

        /// <summary>Извлекает запрошенный тип успеха.</summary>
        public bool TryGetSuccess<TSuccess>([NotNullWhen(returnValue: true)] out TSuccess? success)
            where TSuccess : ISuccessResult
        {
            if (result.Case is TSuccess value)
            {
                success = value;
                return true;
            }

            success = default;
            return false;
        }

        /// <summary>Извлекает ошибку указанного типа.</summary>
        public bool TryGetError<TError>([NotNullWhen(returnValue: true)] out TError? error)
            where TError : IFaultedResult
        {
            if (result.Case is TError value)
            {
                error = value;
                return true;
            }

            error = default;
            return false;
        }

        /// <summary>Извлекает любую ошибку.</summary>
        public bool TryGetError([NotNullWhen(returnValue: true)] out IFaultedResult? error)
        {
            error = result.Case as IFaultedResult;
            return error is not null;
        }

        /// <summary>Начинает цепочку действий с сохранением типа объединения.</summary>
        public ResultFlow<TResult> When => new ResultFlow<TResult>(result: result);
    }

    private static IResultCase RequireCase(object? value) => value switch
    {
        ISuccessResult and IFaultedResult => throw new InvalidOperationException(message: "Ambiguous case."),
        ISuccessResult success => success,
        IFaultedResult failure => failure,
        null => throw new InvalidOperationException(message: "Uninitialized result."),
        _ => throw new InvalidOperationException(message: "Unclassified case."),
    };
}
