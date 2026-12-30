namespace DockCore.Shared.Transport.Methods;

/// <summary>Описание метода хаба Control Plane, вызываемого агентом.</summary>
public abstract class HubMethod<TRequest, TResponse> : SignalRMethod
{
    /// <inheritdoc />
    public sealed override Type RequestType => typeof(TRequest);

    /// <inheritdoc />
    public sealed override Type ResponseType => typeof(TResponse);
}
