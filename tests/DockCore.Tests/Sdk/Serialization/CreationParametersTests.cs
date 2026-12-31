using DockCore.Tests.Fixtures.Json;
using DockCore.Tests.Infrastructure;
using Microsoft.CodeAnalysis;

namespace DockCore.Tests.Sdk.Serialization;

/// <summary>Проверяет типы параметров и границы доступа к значениям.</summary>
public sealed class CreationParametersTests
{
    private readonly SampleCreationParameters _parameters = new SampleCreationParameters();

    /// <summary>Значение может быть пустым или иметь более конкретный фактический тип.</summary>
    [Test]
    public async Task Get_ShouldRespectDeclaredTypes()
    {
        await Assert.That(value: _parameters.Get<int>(name: "Count")).IsEqualTo(expected: 7);
        await Assert.That(value: _parameters.Get<int?>(name: "Size")).IsNull();
        await Assert.That(value: _parameters.Get<string?>(name: "Title")).IsNull();
        await Assert.That(value: _parameters.Get<object>(name: "Item")).IsEqualTo(expected: "text");
    }

    /// <summary>Несовпадение типов отклоняется до преобразования значения.</summary>
    [Test]
    public void Get_ShouldRejectMismatches()
    {
        Assert.Throws<InvalidOperationException>(action: () => _parameters.Get<long>(name: "Count"));
        Assert.Throws<InvalidOperationException>(action: () => _parameters.Get<int>(name: "Size"));
        Assert.Throws<InvalidOperationException>(action: () => _parameters.Get<object>(name: "Title"));
        Assert.Throws<InvalidOperationException>(action: () => _parameters.Get<string>(name: "Item"));
        Assert.Throws<KeyNotFoundException>(action: () => _parameters.Get<int>(name: "count"));
    }

    /// <summary>Параметры базовой модели нельзя передать в фабрику наследника.</summary>
    [Test]
    public async Task Create_ShouldRejectAnotherModel()
    {
        var diagnostics = ExternalCompilation.GetDiagnostics(source: """
            using DockCore.Sdk.Creation;
            class Parent;
            sealed class Child : Parent, ISelfCreator<Child>
            {
                public static Child Create(ICreationParameters<Child> parameters) => new Child();
                public static Child Invalid(ICreationParameters<Parent> values) => Create(parameters: values);
            }
            """);
        await Assert.That(value: diagnostics.Where(predicate: static d => d.Severity == DiagnosticSeverity.Error)
            .Select(selector: static d => d.Id)).IsEquivalentTo(expected: ["CS1503"]);
    }
}
