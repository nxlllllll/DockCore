using System.Collections.Immutable;
using DockCore.Json.Generator.Models;
using Microsoft.CodeAnalysis;

namespace DockCore.Json.Generator.Analysis;

internal sealed class JsonContractAnalysis
{
    internal JsonContractAnalysis(
        JsonContractModel model,
        ImmutableArray<Diagnostic> diagnostics)
    {
        Model = model;
        Diagnostics = diagnostics;
    }

    internal JsonContractAnalysis(Diagnostic error)
        => Diagnostics = [error];

    internal JsonContractModel? Model { get; }
    internal ImmutableArray<Diagnostic> Diagnostics { get; }
}
