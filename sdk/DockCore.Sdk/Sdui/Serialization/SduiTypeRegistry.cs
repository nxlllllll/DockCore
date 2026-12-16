using System.Reflection;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using DockCore.Sdk.Sdui.Attributes;

namespace DockCore.Sdk.Sdui.Serialization;

/// <summary>Находит типы SDUI и проверяет уникальность их дискриминаторов.</summary>
public static class SduiTypeRegistry
{
    /// <summary>Имя JSON-свойства дискриминатора полиморфных типов SDUI.</summary>
    public const string DiscriminatorPropertyName = "type";

    /// <summary>
    /// Находит и валидирует все конкретные подтипы <typeparamref name="TBase"/>
    /// в его сборке по атрибуту <typeparamref name="TAttribute"/>.
    /// </summary>
    public static IReadOnlyList<JsonDerivedType> ResolveDerivedTypes<TBase, TAttribute>()
        where TAttribute : SduiTypeAttribute
        => ResolveDerivedTypes<TBase, TAttribute>(candidateTypes: typeof(TBase).Assembly.GetTypes());

    /// <summary>
    /// Находит и валидирует конкретные подтипы <typeparamref name="TBase"/>
    /// из переданного набора типов с fail-fast проверкой атрибутов и дубликатов.
    /// </summary>
    public static IReadOnlyList<JsonDerivedType> ResolveDerivedTypes<TBase, TAttribute>(
        IEnumerable<Type> candidateTypes
    ) where TAttribute : SduiTypeAttribute
    {
        ArgumentNullException.ThrowIfNull(argument: candidateTypes);
        EnsureNoJsonDerivedTypeAttribute<TBase, TAttribute>();

        List<SduiDerivedTypeDescriptor> descriptors = candidateTypes
            .Where(predicate: IsConcreteSubtype<TBase>)
            .Select(selector: ValidateSubtype<TAttribute>)
            .ToList();

        EnsureUniqueDiscriminators(descriptors: descriptors);

        return descriptors
            .OrderBy(keySelector: d => d.Discriminator, comparer: StringComparer.Ordinal)
            .Select(selector: d => new JsonDerivedType(derivedType: d.Subtype, typeDiscriminator: d.Discriminator))
            .ToArray();
    }

    private static void EnsureNoJsonDerivedTypeAttribute<TBase, TAttribute>()
        where TAttribute : SduiTypeAttribute
    {
        Type baseType = typeof(TBase);
        if (!Attribute.IsDefined(element: baseType, attributeType: typeof(JsonDerivedTypeAttribute), inherit: false))
            return;

        throw new InvalidOperationException(message:
            $"Base type '{baseType.FullName}' must not declare [{nameof(JsonDerivedTypeAttribute)}]. " +
            $"Register concrete subtypes with [{typeof(TAttribute).Name}] instead."
        );
    }

    private static bool IsConcreteSubtype<TBase>(Type candidate)
        => candidate is { IsClass: true, IsAbstract: false, } && typeof(TBase).IsAssignableFrom(c: candidate);

    private static SduiDerivedTypeDescriptor ValidateSubtype<TAttribute>(Type candidate)
        where TAttribute : SduiTypeAttribute
    {
        if (!candidate.IsSealed)
        {
            throw new InvalidOperationException(
                message: $"Concrete SDUI subtype '{candidate.FullName}' must be sealed."
            );
        }

        TAttribute attribute = candidate.GetCustomAttribute<TAttribute>(inherit: false) ??
            throw new InvalidOperationException(
                message: $"Concrete SDUI subtype '{candidate.FullName}' must have [{typeof(TAttribute).Name}]."
            );

        return new SduiDerivedTypeDescriptor(Discriminator: attribute.TypeName, Subtype: candidate);
    }

    private static void EnsureUniqueDiscriminators(IEnumerable<SduiDerivedTypeDescriptor> descriptors)
    {
        Dictionary<string, Type> registry = new Dictionary<string, Type>(comparer: StringComparer.OrdinalIgnoreCase);

        foreach (SduiDerivedTypeDescriptor descriptor in descriptors)
        {
            if (registry.TryGetValue(key: descriptor.Discriminator, value: out Type? existingType))
            {
                throw new InvalidOperationException(message:
                    $"Duplicate SDUI discriminator '{descriptor.Discriminator}' declared by " +
                    $"'{existingType.FullName}' and '{descriptor.Subtype.FullName}'."
                );
            }

            registry.Add(key: descriptor.Discriminator, value: descriptor.Subtype);
        }
    }
}
