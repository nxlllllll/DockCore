using System.Text.Json;
using DockCore.Sdk.Results;

namespace DockCore.Sdk.Serialization;

/// <summary>Читает и записывает плоский результат с одним успехом и одним отказом.</summary>
public sealed class ResultJsonConverter<TResult, TSuccess, TError>(
    Func<TSuccess, TResult> success,
    Func<TError, TResult> failure,
    bool confirmation
) : JsonContractConverter<TResult>
    where TResult : struct, IResult
    where TSuccess : ISuccessResult
    where TError : IFaultedResult
{
    private const string Status = "status";
    private const string Success = "success";
    private const string Failure = "error";

    protected override void DescribeObjectFields(JsonContractNames names)
    {
        names.Add<TResult>(property: Status, name: Status);
        names.IncludeVariants(variants: [DescribeNested<TSuccess>, DescribeNested<TError>]);
    }

    protected override TResult ReadObject(
        ref Utf8JsonReader reader,
        JsonSerializerOptions options)
    {
        // Имя статуса может встретиться последним.
        // Копия сохраняет начало объекта для выбранного контракта.
        Utf8JsonReader fields = reader;
        string? status = null;
        string codeName = GetPropertyName(options: options, property: nameof(IFaultedResult.Code));
        bool hasCode = false;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            if (MatchesPropertyName(reader: ref reader, name: codeName, options: options))
            {
                if (hasCode)
                    throw new JsonException(message: $"Duplicate '{codeName}' in operation result.");

                hasCode = true;
            }

            if (!MatchesPropertyName(reader: ref reader, name: Status, options: options))
            {
                reader.Skip();
                continue;
            }

            if (status is not null || !reader.Read() || reader.TokenType != JsonTokenType.String)
                throw new JsonException(message: "Expected a single string operation status.");

            status = reader.GetString();
        }

        return status switch
        {
            Success when hasCode && confirmation => throw new JsonException(
                message: "An operation confirmation cannot include an error code."
            ),
            Success => success(arg: ReadNested<TSuccess>(reader: ref fields, options: options)),
            Failure => failure(arg: ReadNested<TError>(reader: ref fields, options: options)),
            null => throw CreateMissingValueException(name: Status),
            _ => throw new JsonException(message: $"Unknown operation status '{status}'."),
        };
    }

    protected override void WriteFields(
        Utf8JsonWriter writer,
        TResult value,
        JsonSerializerOptions options)
    {
        if (value.Case is TSuccess data)
        {
            writer.WriteString(propertyName: Status, value: Success);
            WriteNested(writer: writer, value: data, options: options);
            return;
        }

        if (value.Case is not TError error)
            throw new JsonException(message: "Unexpected result case.");

        writer.WriteString(propertyName: Status, value: Failure);
        WriteNested(writer: writer, value: error, options: options);
    }
}
