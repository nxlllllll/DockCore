namespace DockCore.Shared.Transport.Methods;

/// <summary>Описание метода агента, вызываемого со стороны Control Plane.</summary>
public abstract class ClientMethod<TRequest, TResponse> : SignalRMethod
{
    /// <inheritdoc />
    public sealed override Type RequestType => typeof(TRequest);

    /// <inheritdoc />
    public sealed override Type ResponseType => typeof(TResponse);
}
