using DockCore.Shared.Validation;
using DockCore.Tests.Fixtures.Validation;

namespace DockCore.Tests.Shared.Validation;

/// <summary>Проверяет общий порядок выполнения правил и неизменяемость результата.</summary>
public sealed class ValidatorTests
{
    private static readonly ValidationError First = new ValidationError(Code: "first", Message: "First error.");
    private static readonly ValidationError Second = new ValidationError(Code: "second", Message: "Second error.");

    /// <summary>Вызовы одного экземпляра не смешивают ошибки, даже если правила пересекаются.</summary>
    [Test]
    public async Task ValidateAsync_ShouldIsolateOverlappingCalls()
    {
        TaskCompletionSource resume = new TaskCompletionSource(
            creationOptions: TaskCreationOptions.RunContinuationsAsynchronously);
        DeferredValidator validator = new DeferredValidator(resume: resume.Task);
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: TimeSpan.FromSeconds(seconds: 10));

        CancellationToken token = timeout.Token;
        Task<ValidationResult> first = validator.ValidateAsync(request: First, cancellationToken: token).AsTask();
        Task<ValidationResult> second = validator.ValidateAsync(request: Second, cancellationToken: token).AsTask();
        await Assert.That(value: first.IsCompleted).IsFalse();
        await Assert.That(value: second.IsCompleted).IsFalse();
        resume.SetResult();

        await Assert.That(value: (await first).Errors.Single()).IsEqualTo(expected: First);
        await Assert.That(value: (await second).Errors.Single()).IsEqualTo(expected: Second);
    }

    /// <summary>Отменённый запрос не доходит до правил.</summary>
    [Test]
    public async Task ValidateAsync_ShouldCancelBeforeRunningRules()
    {
        DeferredValidator validator = new DeferredValidator(resume: Task.CompletedTask);
        CancellationToken token = new CancellationToken(canceled: true);
        await Assert.ThrowsAsync<OperationCanceledException>(action: async () =>
            await validator.ValidateAsync(request: First, cancellationToken: token));
        await Assert.That(value: validator.Token).IsNull();
    }

    /// <summary>Пустая ссылка на запрос отклоняется до первого правила.</summary>
    [Test]
    public async Task ValidateAsync_ShouldRejectNullBeforeRunningRules()
    {
        DeferredValidator validator = new DeferredValidator(resume: Task.CompletedTask);
        await Assert.ThrowsAsync<ArgumentNullException>(action: async () =>
            await validator.ValidateAsync(request: null!, cancellationToken: CancellationToken.None));
        await Assert.That(value: validator.Token).IsNull();
    }

    /// <summary>Отмена во время асинхронного правила прерывает проверку.</summary>
    [Test]
    public async Task ValidateAsync_ShouldPassCancellationToRunningRules()
    {
        TaskCompletionSource resume = new TaskCompletionSource(
            creationOptions: TaskCreationOptions.RunContinuationsAsynchronously);
        DeferredValidator validator = new DeferredValidator(resume: resume.Task);
        using CancellationTokenSource source = new CancellationTokenSource();
        CancellationToken token = source.Token;
        Task<ValidationResult> pending = validator.ValidateAsync(request: First, cancellationToken: token).AsTask();
        await Assert.That(value: validator.Token).IsEqualTo(expected: source.Token);
        await source.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(action: async () => await pending);
    }

    /// <summary>Результат не меняется вместе с исходным массивом.</summary>
    [Test]
    public async Task Failure_ShouldSnapshotErrors()
    {
        ValidationError[] errors = [First];
        ValidationResult result = ValidationResult.Failure(errors: errors);
        errors[0] = Second;
        await Assert.That(value: result.Errors.Single()).IsEqualTo(expected: First);
        await Assert.That(value: ValidationResult.Success.IsValid).IsTrue();
        await Assert.That(value: ValidationResult.Success.Errors).IsEmpty();
    }

    /// <summary>Отказ требует хотя бы одну ошибку, все элементы должны быть заданы.</summary>
    [Test]
    public void Failure_ShouldRejectMissingErrors()
    {
        Assert.Throws<ArgumentException>(action: () => ValidationResult.Failure());
        Assert.Throws<ArgumentNullException>(action: () => ValidationResult.Failure(errors: [First, null!]));
    }
}
