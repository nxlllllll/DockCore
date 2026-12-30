using DockCore.Shared.Transport.Methods;
using Microsoft.AspNetCore.SignalR.Client;

namespace DockCore.Agent.SignalR;

/// <summary>Типизированные расширения SignalR-соединения агента.</summary>
internal static class HubConnectionExtensions
{
    extension(HubConnection connection)
    {
        /// <summary>Вызывает метод хаба Control Plane по его типизированному описанию.</summary>
        public async Task<TResponse> InvokeAsync<TRequest, TResponse>(
            HubMethod<TRequest, TResponse> method,
            TRequest request,
            CancellationToken cancellationToken)
        {
            object? result = await connection.InvokeCoreAsync(
                methodName: method.Name,
                returnType: typeof(TResponse),
                args: [request],
                cancellationToken: cancellationToken
            );
            if (result is not TResponse response)
                throw new InvalidDataException(message: $"Missing {method.Name} response.");

            return response;
        }

        /// <summary>Подписывает обработчик на метод агента по его типизированному описанию.</summary>
        public IDisposable On<TRequest, TResponse>(
            ClientMethod<TRequest, TResponse> method,
            Func<TRequest, Task<TResponse>> handler
        ) => connection.On(methodName: method.Name, handler: handler);
    }
}
