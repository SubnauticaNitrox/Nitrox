using System.Collections;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Nitrox.Model.DataStructures.GameLogic;

namespace Nitrox.Server.Subnautica.Models.Commands.Core;

internal sealed record CommandHandlerEntry
{
    private readonly object[] defaultValues = [];
    private readonly MethodInvoker execute;

    public CommandHandlerEntry(ICommandHandlerBase owner, Type? handlerType)
    {
        Owner = owner;

        MethodInfo[] methods = handlerType == null
            ? OwnerType.GetMethods()
            : OwnerType.GetInterfaceMap(handlerType).TargetMethods;
        MethodInfo executeMethod = methods.First(m => m.Name == nameof(ICommandHandler.Execute));

        Name = GetName(owner);
        ExecuteMethod = executeMethod;
        Description = GetCommandAttribute<DescriptionAttribute>()?.Description ?? "";
        Parameters = executeMethod.GetParameters().Skip(1).Select(p => new HandlerParameter(p)).ToArray();
        Type unsupportedType = Parameters.Select(p => p.Type)
                                         .FirstOrDefault(t => t.IsArray || typeof(IList).IsAssignableFrom(t));
        if (unsupportedType != null)
        {
            throw new NotSupportedException($"Arrays like {unsupportedType} are unsupported");
        }
        Aliases = OwnerType.GetCustomAttribute<AliasAttribute>()?.Aliases ?? [];
        AcceptedOrigin = GetCommandAttribute<RequiresOrigin>()?.AcceptedOrigin ?? CommandOrigin.DEFAULT;
        MinimumPermissions = GetCommandAttribute<RequiresPermissionAttribute>()?.MinimumPermission ?? Perms.DEFAULT;

        execute = MethodInvoker.Create(executeMethod);

        // This asks the JIT to compile this method which reduces initial command execution time.
        RuntimeHelpers.PrepareMethod(executeMethod.MethodHandle);
    }

    public CommandHandlerEntry(CommandHandlerEntry derivedHandler, ParameterInfo[] parameters,
        ReadOnlySpan<object> defaultValues)
    {
        Owner = derivedHandler.Owner;
        Name = derivedHandler.Name;
        Description = derivedHandler.Description;
        ExecuteMethod = derivedHandler.ExecuteMethod;
        Parameters = parameters.Select(p => new HandlerParameter(p)).ToArray();
        Aliases = derivedHandler.Aliases;
        AcceptedOrigin = derivedHandler.AcceptedOrigin;
        MinimumPermissions = derivedHandler.MinimumPermissions;
        this.defaultValues = [.. defaultValues];

        execute = derivedHandler.execute;
    }

    public object Owner { get; }

    [field: AllowNull]
    [field: MaybeNull]
    private Type OwnerType => field ??= Owner.GetType();

    public string Name { get; } = "";
    private MethodInfo ExecuteMethod { get; }
    public HandlerParameter[] Parameters { get; } = [];
    public string[] Aliases { get; init; } = [];
    public string Description { get; init; } = "";

    /// <inheritdoc cref="RequiresOrigin.AcceptedOrigin" />
    public CommandOrigin AcceptedOrigin { get; init; }

    /// <inheritdoc cref="RequiresPermissionAttribute.MinimumPermission" />
    public Perms MinimumPermissions { get; init; }

    public Task InvokeAsync(params Span<object> args)
    {
        ValidateArguments(args);
        if (defaultValues.Length > 0)
        {
            return (Task)execute.Invoke(Owner, new Span<object?>([.. args, .. defaultValues]))!;
        }
        return (Task)execute.Invoke(Owner, args)!;
    }

    public override string ToString() => ToDisplayString(true);

    public string ToDisplayString(bool includeNames)
    {
        string nameText = "";
        if (includeNames)
        {
            nameText = string.Join('|', Aliases.OrderBy(n => n.Length).ThenBy(n => n, StringComparer.InvariantCulture));
            if (nameText != "")
            {
                nameText = $"|{nameText}";
            }
            nameText = $"{Name}{nameText} ";
        }

        return
            $"{nameText}{GetParametersInfo(Parameters.Select(p => p.Info).ToArray())}{(Description != "" ? $"- {Description}" : "")}";

        static string GetParametersInfo(params ParameterInfo[] parms)
        {
            if (parms.Length < 1)
            {
                return "";
            }

            return $"{string.Join(" ", parms.Select(GetParameterInfo))} ";

            static string GetParameterInfo(ParameterInfo parameter)
            {
                string surrounding = parameter.IsOptional ? "[]" : "<>";
                string description =
                    parameter.GetCustomAttribute<DescriptionAttribute>()?.Description ?? parameter.Name;
                return $"{surrounding[0]}{GetNiceTypeName(parameter.ParameterType)}:{description}{surrounding[1]}";
            }

            static string GetNiceTypeName(Type type)
            {
                if (type.IsEnum)
                {
                    return $"'{string.Join("'|'", Enum.GetNames(type))}'";
                }
                if (type == typeof(int))
                {
                    return "int";
                }
                if (type == typeof(string))
                {
                    return "string";
                }
                if (type == typeof(bool))
                {
                    return "bool";
                }
                if (type == typeof(float))
                {
                    return "float";
                }
                if (type == typeof(object))
                {
                    return "object";
                }
                if (type == typeof(Player))
                {
                    return "sessionIdOrName";
                }
                return type.Name;
            }
        }
    }

    private static string GetName(object owner)
    {
        string name = owner.GetType().Name;
        int lastIndexOf = name.LastIndexOf("Command", StringComparison.Ordinal);
        if (lastIndexOf == -1)
        {
            throw new ArgumentOutOfRangeException(nameof(owner), @"Expected command type name to end with ""Command""");
        }
        return name[.. lastIndexOf].ToLowerInvariant();
    }

    /// <summary>
    ///     Gets an attribute from the command handler. Uses parent attribute from type definition if attribute
    ///     doesn't exist on the handler.
    /// </summary>
    private TAttr? GetCommandAttribute<TAttr>() where TAttr : Attribute =>
        ExecuteMethod.GetCustomAttribute<TAttr>() ?? OwnerType.GetCustomAttribute<TAttr>();

    /// <summary>
    ///     Validates the arguments against the parameters of this handler.
    /// </summary>
    /// <param name="args"></param>
    public void ValidateArguments(params Span<object> args)
    {
        int paramIndex = -1;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] is ICommandContext)
            {
                continue;
            }
            paramIndex++;

            foreach (Attribute attribute in Parameters[paramIndex].Attributes)
            {
                if (attribute is ValidationAttribute validator)
                {
                    validator.Validate(args[i], Parameters[paramIndex].Info.Name ?? $"Parameter{i}");
                }
            }
        }
    }

    public record HandlerParameter
    {
        public HandlerParameter(ParameterInfo info)
        {
            Info = info;
            Type = info.ParameterType;
            Attributes = info.GetCustomAttributes().ToArray();
        }

        public ParameterInfo Info { get; init; }
        public Type Type { get; init; }
        public Attribute[] Attributes { get; init; }
    }
}
