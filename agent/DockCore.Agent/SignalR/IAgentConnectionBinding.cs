namespace DockCore.Agent.SignalR;

/// <summary>Привязывает обработчик клиентского метода к подключению агента.</summary>
internal interface IAgentConnectionBinding
{
    /// <summary>Регистрирует подписку на клиентский метод в указанном подключении.</summary>
    void Bind(AgentHubConnection connection);
}
