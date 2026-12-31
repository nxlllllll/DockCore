using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Results;
using DockCore.Shared.Errors;
using DockCore.Shared.Results;
using DockCore.Tests.Fixtures.Common;
using DockCore.Tests.Fixtures.Modules;
using DockCore.Tests.Fixtures.Results;

namespace DockCore.Tests.Results;

/// <summary>Проверяет типы исходов, действия и выбор единственного значения.</summary>
public sealed class ResultFlowTests
{
    private static readonly FlowResult Loaded = ModuleActionResult.Success(screen: DispatchTestModule.Screen);
    private static readonly FlowResult Offline = new NodeOfflineError { NodeId = TestNode.Home };

    /// <summary>Типизированная проверка различает несколько успехов и отказов.</summary>
    [Test]
    public async Task Case_ShouldPreserveTheConcreteOutcome()
    {
        await Assert.That(value: Loaded.IsSuccess).IsTrue();
        await Assert.That(value: Loaded.IsFailure).IsFalse();
        await Assert.That(value: Loaded.TryGetSuccess(success: out ModuleActionSuccessResult? screen)).IsTrue();
        await Assert.That(value: screen!.Screen).IsSameReferenceAs(expected: DispatchTestModule.Screen);
        await Assert.That(value: Loaded.TryGetSuccess(success: out NodeRegistered? _)).IsFalse();
        await Assert.That(value: Loaded.TryGetError(error: out var _)).IsFalse();
        await Assert.That(value: Offline.IsFailure).IsTrue();
        await Assert.That(value: Offline.IsSuccess).IsFalse();
        await Assert.That(value: Offline.TryGetError(error: out NodeOfflineError? error)).IsTrue();
        await Assert.That(value: error!.NodeId).IsEqualTo(expected: TestNode.Home);
        await Assert.That(value: Offline.TryGetError(error: out AlreadyRegisteredError? _)).IsFalse();
        await Assert.That(value: Offline.TryGetError(error: out var failure)).IsTrue();
        await Assert.That(value: failure).IsSameReferenceAs(expected: error);
    }

    /// <summary>Выполняются все подходящие действия и только первое совпавшее преобразование.</summary>
    [Test]
    public async Task When_ShouldRunAllActionsAndMatchOnce()
    {
        List<string> calls = [];
        FlowResult original = Offline.When
            .Success(action: static () => throw new InvalidOperationException())
            .Failure<NodeOfflineError>(action: item => calls.Add(item: item.Code))
            .Failure(action: _ => calls.Add(item: "all"))
            .Complete();

        string[] expected = ["node_offline", "all"];
        await Assert.That(value: calls.SequenceEqual(second: expected, comparer: StringComparer.Ordinal)).IsTrue();
        await Assert.That(value: original.Case).IsSameReferenceAs(expected: Offline.Case);

        int count = 0;
        int code = Offline.When.Match<int>()
            .Failure<NodeOfflineError>(handler: _ => ++count)
            .Failure<IFaultedResult>(handler: _ => ++count)
            .Otherwise(handler: _ => ++count);
        await Assert.That(value: code).IsEqualTo(expected: 1);
        await Assert.That(value: count).IsEqualTo(expected: 1);
    }

    /// <summary>После ожидания задачи все подходящие действия получают исходный результат.</summary>
    [Test]
    public async Task When_ShouldPreserveSuccessAfterAwait()
    {
        FlowResult result = await Task.FromResult(result: Loaded);
        List<IResultCase> calls = [];
        int untypedSuccessCalls = 0;
        FlowResult original = result.When
            .Success(action: () => untypedSuccessCalls++)
            .Success<ModuleActionSuccessResult>(action: item => calls.Add(item: item))
            .Success<ISuccessResult>(action: item => calls.Add(item: item))
            .Failure(action: static _ => throw new InvalidOperationException())
            .Complete();

        await Assert.That(value: untypedSuccessCalls).IsEqualTo(expected: 1);
        await Assert.That(value: calls.Count).IsEqualTo(expected: 2);
        await Assert.That(value: calls[0]).IsSameReferenceAs(expected: Loaded.Case);
        await Assert.That(value: calls[1]).IsSameReferenceAs(expected: Loaded.Case);
        await Assert.That(value: original.Case).IsSameReferenceAs(expected: Loaded.Case);
    }

    /// <summary>Исключение обработчика прерывает цепочку без подмены ошибки.</summary>
    [Test]
    public async Task Match_ShouldPropagateHandlerException()
    {
        var failure = new InvalidOperationException();
        var error = Assert.Throws<InvalidOperationException>(action: () => Loaded.When.Match<int>()
            .Success<ISuccessResult>(handler: _ => throw failure)
            .Otherwise(value: 0));
        await Assert.That(value: error).IsSameReferenceAs(expected: failure);
    }

    /// <summary>Нулевые значения обработчика не активируют запасную ветку.</summary>
    [Test]
    public async Task Match_ShouldKeepDefaultValues()
    {
        int number = Offline.When.Match<int>().Failure<OperationError>(handler: static _ => 0).Otherwise(value: 2);
        bool flag = Loaded.When.Match<bool>()
            .Success<ISuccessResult>(handler: static _ => false)
            .Otherwise(value: true);
        string? text = Loaded.When.Match<string?>()
            .Success<ModuleActionSuccessResult>(handler: static _ => null)
            .Otherwise(value: "wrong");
        await Assert.That(value: number).IsZero();
        await Assert.That(value: flag).IsFalse();
        await Assert.That(value: text).IsNull();
    }

    /// <summary>Пропущенный исход требует явного запасного значения или обработчика.</summary>
    [Test]
    public async Task Resolve_ShouldReportTheUnhandledCase()
    {
        var match = Offline.When.Match<int>().Success<NodeRegistered>(handler: static _ => 1);
        var exception = Assert.Throws<UnmatchedResultException>(action: () => match.Resolve());
        await Assert.That(value: exception!.CaseType).IsEqualTo(expected: typeof(NodeOfflineError));
        await Assert.That(value: match.Otherwise(value: 11)).IsEqualTo(expected: 11);
        var error = Offline.When.Match<IResultCase>().Otherwise(handler: static item => item);
        await Assert.That(value: error).IsSameReferenceAs(expected: Offline.Case);
    }

    /// <summary>Недопустимый вариант не считается успешным исходом или отказом.</summary>
    [Test]
    public void InvalidCases_ShouldFailBeforeHandlers()
    {
        InvalidResult invalid = "not a case";
        InvalidResult ambiguous = new AmbiguousCase();
        Assert.Throws<InvalidOperationException>(action: () => _ = invalid.IsFailure);
        Assert.Throws<InvalidOperationException>(action: () => _ = ambiguous.Case);
        Assert.Throws<InvalidOperationException>(action: static () => _ = default(FlowResult).IsSuccess);
        Assert.Throws<InvalidOperationException>(action: static () => default(ResultMatch<int>).Otherwise(value: 0));
        Assert.Throws<InvalidOperationException>(action: static () => default(ResultFlow<FlowResult>).Complete());
    }
}
