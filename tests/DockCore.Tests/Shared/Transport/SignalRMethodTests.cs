using System.Reflection;
using DockCore.ControlPlane.Api.Hubs.Agents;
using DockCore.Sdk.Sdui.Models;
using DockCore.Shared.Results;
using DockCore.Shared.Transport;
using DockCore.Shared.Transport.Methods;
using Microsoft.AspNetCore.SignalR;

namespace DockCore.Tests.Shared.Transport;

/// <summary>Проверяет типизированные описания методов SignalR и их привязку к хабу.</summary>
public sealed class SignalRMethodTests
{
    /// <summary>Описание метода регистрации хранит имя, направление и типы контракта.</summary>
    [Test]
    public async Task RegisterNodeMethod_ShouldExposeExpectedContract()
    {
        RegisterNodeMethod method = RegisterNodeMethod.Instance;

        await Assert.That(value: method.Name).IsEqualTo(expected: "RegisterNode");
        await Assert.That(value: method.Name).IsEqualTo(expected: RegisterNodeMethod.MethodName);
        await Assert.That(value: method.ToString()).IsEqualTo(expected: "RegisterNode");
        await Assert.That(value: method.RequestType).IsEqualTo(expected: typeof(RegisterNodeRequest));
        await Assert.That(value: method.ResponseType).IsEqualTo(expected: typeof(RegisterNodeResult));
        await Assert.That(value: method.Timeout).IsNull();
    }

    /// <summary>Описания клиентских методов хранят имена и типы запросов и ответов.</summary>
    [Test]
    public async Task ClientMethods_ShouldExposeExpectedContracts()
    {
        GetModuleScreenMethod screen = GetModuleScreenMethod.Instance;
        ExecuteActionMethod action = ExecuteActionMethod.Instance;

        await Assert.That(value: screen.Name).IsEqualTo(expected: "GetModuleScreen");
        await Assert.That(value: screen.ToString()).IsEqualTo(expected: "GetModuleScreen");
        await Assert.That(value: screen.RequestType).IsEqualTo(expected: typeof(SduiScreenRequest));
        await Assert.That(value: screen.ResponseType).IsEqualTo(expected: typeof(AgentResponse));
        await Assert.That(value: screen.Timeout).IsNull();

        await Assert.That(value: action.Name).IsEqualTo(expected: "ExecuteAction");
        await Assert.That(value: action.ToString()).IsEqualTo(expected: "ExecuteAction");
        await Assert.That(value: action.RequestType).IsEqualTo(expected: typeof(SduiActionRequest));
        await Assert.That(value: action.ResponseType).IsEqualTo(expected: typeof(AgentResponse));
        await Assert.That(value: action.Timeout).IsNull();
    }

    /// <summary>Атрибут HubMethodName и сигнатура AgentHub.RegisterNode совпадают с описанием метода.</summary>
    [Test]
    public async Task AgentHub_RegisterNode_ShouldMatchHubMethodDescriptor()
    {
        RegisterNodeMethod descriptor = RegisterNodeMethod.Instance;
        MethodInfo? hubMethod = typeof(AgentHub).GetMethod(name: nameof(AgentHub.RegisterNode));

        await Assert.That(value: hubMethod).IsNotNull();

        HubMethodNameAttribute? attribute = hubMethod!.GetCustomAttribute<HubMethodNameAttribute>();
        ParameterInfo[] parameters = hubMethod.GetParameters();

        await Assert.That(value: attribute).IsNotNull();
        await Assert.That(value: attribute!.Name).IsEqualTo(expected: descriptor.Name);
        await Assert.That(value: parameters.Length).IsEqualTo(expected: 1);
        await Assert.That(value: parameters[0].ParameterType).IsEqualTo(expected: descriptor.RequestType);
        await Assert.That(value: hubMethod.ReturnType).IsEqualTo(expected: descriptor.ResponseType);
    }
}
