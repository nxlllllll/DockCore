using DockCore.Json.Generator.Analysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DockCore.Json.Generator.Models;

/// <summary>Два варианта результата, однозначно различимые по статусу.</summary>
internal sealed class JsonResultModel(string target, string success, string failure)
{
    internal string Target { get; } = target;
    internal string Success { get; } = success;
    internal string Failure { get; } = failure;

    internal static JsonResultModel? Create(GeneratorSyntaxContext syntax, CancellationToken token)
    {
        SemanticModel model = syntax.SemanticModel;
        if (model.GetDeclaredSymbol(declaration: (TypeDeclarationSyntax)syntax.Node, cancellationToken: token)
            is not INamedTypeSymbol { IsUnion: true, IsGenericType: false, IsFileLocal: false } type ||
            type.UnionCaseTypes.Length != 2 ||
            !model.Compilation.IsSymbolAccessibleWithin(symbol: type, within: model.Compilation.Assembly))
            return null;

        var result = model.Compilation.GetTypeByMetadataName(
            fullyQualifiedMetadataName: "DockCore.Sdk.Results.IResult");
        if (!type.AllInterfaces.Contains(value: result, comparer: SymbolEqualityComparer.Default))
            return null;

        var success = model.Compilation.GetTypeByMetadataName(
            fullyQualifiedMetadataName: "DockCore.Sdk.Results.ISuccessResult");
        var failure = model.Compilation.GetTypeByMetadataName(
            fullyQualifiedMetadataName: "DockCore.Sdk.Results.IFaultedResult");

        string? successType = null;
        string? failureType = null;
        foreach (ITypeSymbol item in type.UnionCaseTypes)
        {
            if (item.NullableAnnotation == NullableAnnotation.Annotated)
                return null;

            bool isSuccess = item.AllInterfaces.Contains(value: success, comparer: SymbolEqualityComparer.Default);
            bool isFailure = item.AllInterfaces.Contains(value: failure, comparer: SymbolEqualityComparer.Default);
            if (isSuccess == isFailure)
                return null;

            if (isSuccess)
                successType = item.GetContractKey();
            else
                failureType = item.GetContractKey();
        }

        if (successType is null || failureType is null)
            return null;

        return new JsonResultModel(target: type.GetContractKey(), success: successType, failure: failureType);
    }
}
