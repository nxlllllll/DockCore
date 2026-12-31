using System.Reflection;
using System.Text.Json;
using DockCore.Shared;

namespace DockCore.Tests.Fixtures.Json;

/// <summary>Собирает расширения вместе с их вариантами в отдельной сборке потребителя.</summary>
internal static class JsonExtensionFixture
{
    private const string Source = """
        #nullable enable
        using DockCore.Sdk.Errors;
        using DockCore.Sdk.Modules.Errors;
        using DockCore.Sdk.Serialization;

        namespace Consumer;

        public static class Configuration
        {
            public static void Register(System.Text.Json.JsonSerializerOptions options)
                => DockCore.Generated.JsonContractRegistry.Register(options: options);
        }

        [ErrorCode(code: "custom")]
        public sealed record CustomError(int Number) : ModuleError
        {
            public override string Message => "computed";
            public string PrivateDetails => "secret";
        }

        sealed partial class CustomContract : JsonContract<CustomError>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Required(property: static x => x.Number)
                    .Create(factory: static f => new CustomError(
                        Number: f.Get<int>(name: nameof(CustomError.Number))));
        }

        sealed partial class ExtraErrors : JsonContractExtension<ModuleError>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.FromAttribute<ErrorCodeAttribute>();
        }

        [ErrorCode(code: "group")]
        public record GroupError(string Category) : ModuleError
        {
            public override string Message => "grouped";
        }

        public sealed record EntryError(int Number) : GroupError(Category: "entry");

        sealed partial class GroupContract : JsonContract<GroupError>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Discriminator(property: static x => x.Category)
                    .AllowExtensions()
                    .On<EntryError>(value: "entry");
        }

        sealed partial class EntryContract : JsonContract<EntryError>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Required(property: static x => x.Number)
                    .Create(factory: static f => new EntryError(
                        Number: f.Get<int>(name: nameof(EntryError.Number))));
        }

        public abstract record Item(string Kind);
        public sealed record Leaf(int Number) : Item(Kind: "leaf");

        sealed partial class ItemContract : JsonContract<Item>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Discriminator(property: static x => x.Kind).AllowExtensions();
        }

        sealed partial class ExtraItems : JsonContractExtension<Item>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.On<Leaf>(value: "leaf");
        }

        sealed partial class LeafContract : JsonContract<Leaf>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Required(property: static x => x.Number)
                    .Create(factory: static f => new Leaf(
                        Number: f.Get<int>(name: nameof(Leaf.Number))));
        }
        """;

    private static readonly Lazy<Assembly> Consumer = new Lazy<Assembly>(
        valueFactory: () => JsonConverterFixture.Compile(source: Source)
    );

    internal static Type GetModel(string name)
        => Consumer.Value.GetType(name: $"Consumer.{name}", throwOnError: true)!;

    internal static JsonSerializerOptions Options()
    {
        JsonSerializerOptions options = new JsonSerializerOptions().AddDockCoreJsonContracts();
        Register(options: options);
        return options;
    }

    internal static void Register(JsonSerializerOptions options)
        => GetRegistration(assembly: Consumer.Value)(obj: options);

    internal static Action<JsonSerializerOptions> CompilePlugin(string name, string code, bool shared = false)
    {
        string model = name;
        string declaration = $$"""
            [ErrorCode(code: "{{code}}")]
            public sealed record {{name}}(int Value) : ModuleError;
            """;
        if (shared)
        {
            model = "DockCore.Tests.Fixtures.Modules.SharedPluginError";
            declaration = String.Empty;
        }

        string source = $$"""
            #nullable enable
            using DockCore.Sdk.Errors;
            using DockCore.Sdk.Modules.Errors;
            using DockCore.Sdk.Serialization;

            namespace Consumer;

            public static class Configuration
            {
                public static void Register(System.Text.Json.JsonSerializerOptions options)
                    => DockCore.Generated.JsonContractRegistry.Register(options: options);
            }

            {{declaration}}

            sealed partial class PluginContract : JsonContract<{{model}}>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Required(property: static x => x.Value)
                        .Create(factory: static f => new {{model}}(
                            Value: f.Get<int>(name: nameof({{model}}.Value))));
            }

            sealed partial class ExtraErrors : JsonContractExtension<ModuleError>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.On<{{model}}>(value: "{{code}}");
            }
            """;

        return GetRegistration(assembly: JsonConverterFixture.Compile(source: source, assemblyName: name));
    }

    internal static void RegisterUpdatedParent(JsonSerializerOptions options)
    {
        const string Parent = """
            using DockCore.Sdk.Errors;
            using DockCore.Sdk.Modules.Errors;
            using DockCore.Sdk.Serialization;
            using DockCore.Tests.Fixtures.Modules;

            namespace Consumer;

            public static class Configuration
            {
                public static void Register(System.Text.Json.JsonSerializerOptions options)
                    => DockCore.Generated.JsonContractRegistry.Register(options: options);
            }

            [ErrorCode(code: "CUSTOM")]
            sealed record BuiltInError : ModuleError;

            sealed partial class BuiltInContract : JsonContract<BuiltInError>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Create(factory: static () => new BuiltInError());
            }

            sealed partial class SharedContract : JsonContract<SharedPluginError>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Required(property: static x => x.Value)
                        .Create<Fields>(factory: static fields => new SharedPluginError(Value: fields.Value));
            }

            sealed partial class UpdatedParent : JsonContract<ModuleError>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Discriminator(property: static x => x.Code)
                        .AllowExtensions()
                        .IgnoreCase()
                        .On<BuiltInError>(value: "CUSTOM")
                        .On<SharedPluginError>(value: "shared");
            }
            """;

        Assembly assembly = JsonConverterFixture.Compile(source: Parent, assemblyName: "UpdatedParent");
        GetRegistration(assembly: assembly)(obj: options);
    }

    private static Action<JsonSerializerOptions> GetRegistration(Assembly assembly)
        => assembly.GetType(name: "Consumer.Configuration", throwOnError: true)!
            .GetMethod(name: "Register")!.CreateDelegate<Action<JsonSerializerOptions>>();
}
