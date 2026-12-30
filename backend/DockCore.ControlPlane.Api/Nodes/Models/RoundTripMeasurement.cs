namespace DockCore.ControlPlane.Api.Nodes.Models;

/// <summary>Длительность успешного вызова агента на конкретном подключении.</summary>
internal readonly record struct RoundTripMeasurement(
    ConnectionId ConnectionId,
    TimeSpan Elapsed
);
