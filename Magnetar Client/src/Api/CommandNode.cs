using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Magnetar_Client.Api;

/// <summary>
/// Custom argument parser used by argument <see cref="CommandNode"/> instances.
/// Returns true and sets <paramref name="value"/> on success, or returns false with a human-readable <paramref name="error"/>.
/// </summary>
public delegate bool CommandArgParser(string input, out object value, out string error);

/// <summary>
/// Declarative node in a console command tree (literal keywords and typed arguments).
/// Supports fluent chaining via <see cref="Then"/>, aliases, descriptions, dynamic suggestions, and typed handlers.
/// </summary>
public sealed class CommandNode
{
    public string Name { get; }
    public bool IsArg { get; }
    public Type ArgType { get; }
    public string Description { get; private set; }
    public string[] Aliases { get; private set; } = Array.Empty<string>();
    public Func<ConsoleCommandContext, string> Handler { get; private set; }
    public Func<ConsoleCommandContext, IEnumerable<ConsoleSuggestion>> SuggestionsProvider { get; private set; }
    public Func<ConsoleCommandContext, string[], string> TailHandler { get; private set; }
    public Func<ConsoleCommandContext, string[], IEnumerable<ConsoleSuggestion>> TailSuggestionsProvider { get; private set; }
    internal Type OwnerCommandType { get; private set; }

    private readonly CommandArgParser _customParser;
    private readonly Func<object, string> _validator;
    private Func<string> _dynamicDescription;

    private readonly Dictionary<string, CommandNode> _literalLookup = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<CommandNode> _literalNodes = new();
    private readonly List<CommandNode> _argNodes = new();

    /// <summary>
    /// Canonical literal children (excludes duplicate alias entries).
    /// </summary>
    public IReadOnlyList<CommandNode> LiteralNodes => _literalNodes;

    /// <summary>
    /// Ordered argument children evaluated when no literal child matches.
    /// </summary>
    public IReadOnlyList<CommandNode> ArgNodes => _argNodes;

    /// <summary>
    /// Whether this node has any literal or argument children.
    /// </summary>
    public bool HasChildren => _literalNodes.Count > 0 || _argNodes.Count > 0;

    /// <summary>
    /// Whether this node defines a greedy tail handler or suggestion provider for variable-depth arguments.
    /// </summary>
    public bool HasTail => TailHandler != null || TailSuggestionsProvider != null;

    private CommandNode(
        string name,
        bool isArg,
        Type argType,
        CommandArgParser customParser = null,
        Func<object, string> validator = null)
    {
        Name = name ?? "";
        IsArg = isArg;
        ArgType = argType ?? typeof(string);
        _customParser = customParser;
        _validator = validator;
    }

    /// <summary>
    /// Creates a literal keyword node (case-insensitive match).
    /// </summary>
    public static CommandNode Literal(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Literal node name cannot be null or empty.", nameof(name));

        return new CommandNode(name.Trim(), isArg: false, typeof(string));
    }

    /// <summary>
    /// Creates a typed argument node with culture-invariant default parsing for common primitives and enums.
    /// </summary>
    public static CommandNode Arg<T>(
        string name,
        Func<T, string> validator = null,
        CommandArgParser parser = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Argument node name cannot be null or empty.", nameof(name));

        Func<object, string> boxedValidator = validator == null
            ? null
            : value => validator((T)value);

        return new CommandNode(name.Trim(), isArg: true, typeof(T), parser, boxedValidator);
    }

    /// <summary>
    /// Creates a typed argument node from a runtime <see cref="Type"/>.
    /// </summary>
    public static CommandNode Arg(string name, Type argType, CommandArgParser parser = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Argument node name cannot be null or empty.", nameof(name));

        return new CommandNode(name.Trim(), isArg: true, argType ?? typeof(string), parser);
    }

    /// <summary>
    /// Registers one or more alternate names for a literal node.
    /// </summary>
    public CommandNode Alias(params string[] aliases)
    {
        if (IsArg)
            throw new InvalidOperationException($"Cannot assign aliases to argument node '{Name}'.");

        if (aliases == null || aliases.Length == 0)
            return this;

        Aliases = aliases
            .Where(a => !string.IsNullOrWhiteSpace(a))
            .Select(a => a.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return this;
    }

    /// <summary>
    /// Sets a static description displayed on the right side of autocomplete suggestions.
    /// </summary>
    public CommandNode Describe(string description)
    {
        Description = description ?? "";
        _dynamicDescription = null;
        return this;
    }

    /// <summary>
    /// Sets a dynamic description callback evaluated when building autocomplete suggestions.
    /// </summary>
    public CommandNode Describe(Func<string> descriptionProvider)
    {
        _dynamicDescription = descriptionProvider;
        return this;
    }

    /// <summary>
    /// Supplies dynamic autocomplete suggestions for this argument node (or extra suggestions at this literal).
    /// </summary>
    public CommandNode Suggest(Func<ConsoleCommandContext, IEnumerable<ConsoleSuggestion>> provider)
    {
        SuggestionsProvider = provider;
        return this;
    }

    /// <summary>
    /// Assigns the execution handler invoked when input terminates at this node.
    /// Returning a non-empty string logs it as console output; returning null keeps execution silent.
    /// </summary>
    public CommandNode Executes(Func<ConsoleCommandContext, string> handler)
    {
        Handler = handler;
        return this;
    }

    /// <summary>
    /// Assigns a greedy handler invoked with all remaining unmatched tokens when no child literal or arg matches.
    /// Enables variable-depth, runtime-typed sub-grammars (such as module settings and nested sections).
    /// </summary>
    public CommandNode ExecutesTail(Func<ConsoleCommandContext, string[], string> handler)
    {
        TailHandler = handler;
        return this;
    }

    /// <summary>
    /// Supplies dynamic autocomplete suggestions for a greedy tail branch.
    /// The string array contains completed tokens after this node (excluding the token currently being typed).
    /// </summary>
    public CommandNode SuggestTail(Func<ConsoleCommandContext, string[], IEnumerable<ConsoleSuggestion>> provider)
    {
        TailSuggestionsProvider = provider;
        return this;
    }

    /// <summary>
    /// Registers this command node (and its descendants by inheritance) as allowed in the specified filter rule IDs
    /// (e.g. <see cref="FilterRuleState.ParallelUniverseRuleId"/>).
    /// </summary>
    public CommandNode AllowInMode(params string[] ruleIds)
    {
        if (ruleIds == null) return this;
        for (int i = 0; i < ruleIds.Length; i++)
        {
            if (!string.IsNullOrWhiteSpace(ruleIds[i]))
                CommandFilterRegistry.Allow(ruleIds[i], this);
        }
        return this;
    }

    /// <summary>
    /// Registers this command node as blocked in the specified filter rule IDs.
    /// Overrides ancestor allowlist inheritance when applied to a child node.
    /// </summary>
    public CommandNode BlockInMode(params string[] ruleIds)
    {
        if (ruleIds == null) return this;
        for (int i = 0; i < ruleIds.Length; i++)
        {
            if (!string.IsNullOrWhiteSpace(ruleIds[i]))
                CommandFilterRegistry.Block(ruleIds[i], this);
        }
        return this;
    }

    internal void SetOwnerCommandType(Type commandType)
    {
        OwnerCommandType = commandType;
    }

    /// <summary>
    /// Attaches a child literal or argument node and returns this node for fluent chaining.
    /// </summary>
    public CommandNode Then(CommandNode child)
    {
        if (child == null)
            throw new ArgumentNullException(nameof(child));

        if (child.IsArg)
        {
            _argNodes.RemoveAll(n => string.Equals(n.Name, child.Name, StringComparison.OrdinalIgnoreCase));
            _argNodes.Add(child);
            return this;
        }

        // Remove any previous node with the same canonical name (and its stale aliases).
        if (_literalLookup.TryGetValue(child.Name, out var existing) &&
            string.Equals(existing.Name, child.Name, StringComparison.OrdinalIgnoreCase))
        {
            RemoveLiteral(existing);
        }

        _literalNodes.Add(child);
        _literalLookup[child.Name] = child;

        for (int i = 0; i < child.Aliases.Length; i++)
        {
            _literalLookup[child.Aliases[i]] = child;
        }

        return this;
    }

    /// <summary>
    /// Removes a top-level literal child and any aliases pointing to it.
    /// </summary>
    public bool RemoveLiteral(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        if (!_literalLookup.TryGetValue(name, out var node)) return false;
        return RemoveLiteral(node);
    }

    /// <summary>
    /// Attempts to resolve a literal child (including aliases) using case-insensitive comparison.
    /// </summary>
    public bool TryGetLiteral(string token, out CommandNode node)
    {
        if (string.IsNullOrEmpty(token))
        {
            node = null;
            return false;
        }

        return _literalLookup.TryGetValue(token, out node);
    }

    /// <summary>
    /// Returns the resolved description text (dynamic provider first, falling back to static description).
    /// </summary>
    public string GetDescription()
    {
        if (_dynamicDescription != null)
        {
            try
            {
                return _dynamicDescription() ?? Description ?? "";
            }
            catch
            {
                return Description ?? "";
            }
        }

        return Description ?? "";
    }

    /// <summary>
    /// Formats a placeholder hint for argument nodes without custom suggestions (e.g. "&lt;value: int&gt;").
    /// </summary>
    public string FormatTypeHint()
    {
        return $"<{Name}: {GetFriendlyTypeName(ArgType)}>";
    }

    /// <summary>
    /// Builds a concise usage hint from the node's immediate children.
    /// </summary>
    public string FormatChildrenHint()
    {
        var parts = new List<string>(_literalNodes.Count + _argNodes.Count);
        for (int i = 0; i < _literalNodes.Count; i++)
        {
            parts.Add(_literalNodes[i].Name);
        }
        for (int i = 0; i < _argNodes.Count; i++)
        {
            parts.Add(_argNodes[i].FormatTypeHint());
        }
        return string.Join("|", parts);
    }

    /// <summary>
    /// Parses a raw token using this argument node's custom or default invariant parser and optional validator.
    /// </summary>
    internal bool TryParseArg(string token, out object value, out string error)
    {
        value = null;
        error = null;

        bool parsed;
        if (_customParser != null)
        {
            parsed = _customParser(token, out value, out error);
        }
        else
        {
            parsed = TryParseDefault(token, ArgType, Name, out value, out error);
        }

        if (!parsed)
        {
            error ??= $"expected {GetFriendlyTypeName(ArgType)} for '{Name}'";
            return false;
        }

        if (_validator != null)
        {
            string validationError = _validator(value);
            if (!string.IsNullOrEmpty(validationError))
            {
                value = null;
                error = validationError;
                return false;
            }
        }

        return true;
    }

    private bool RemoveLiteral(CommandNode node)
    {
        if (!_literalNodes.Remove(node)) return false;

        if (_literalLookup.TryGetValue(node.Name, out var canonical) && ReferenceEquals(canonical, node))
        {
            _literalLookup.Remove(node.Name);
        }

        for (int i = 0; i < node.Aliases.Length; i++)
        {
            string alias = node.Aliases[i];
            if (_literalLookup.TryGetValue(alias, out var mapped) && ReferenceEquals(mapped, node))
            {
                _literalLookup.Remove(alias);
            }
        }

        return true;
    }

    private static bool TryParseDefault(string input, Type type, string argName, out object value, out string error)
    {
        value = null;
        error = null;

        if (type == typeof(string))
        {
            value = input;
            return true;
        }

        if (type == typeof(int))
        {
            if (int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out int result))
            {
                value = result;
                return true;
            }
            error = $"expected int for '{argName}'";
            return false;
        }

        if (type == typeof(long))
        {
            if (long.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out long result))
            {
                value = result;
                return true;
            }
            error = $"expected long for '{argName}'";
            return false;
        }

        if (type == typeof(float))
        {
            if (float.TryParse(input, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out float result))
            {
                value = result;
                return true;
            }
            error = $"expected float for '{argName}'";
            return false;
        }

        if (type == typeof(double))
        {
            if (double.TryParse(input, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out double result))
            {
                value = result;
                return true;
            }
            error = $"expected double for '{argName}'";
            return false;
        }

        if (type == typeof(bool))
        {
            if (bool.TryParse(input, out bool result))
            {
                value = result;
                return true;
            }
            error = $"expected bool (true/false) for '{argName}'";
            return false;
        }

        if (type.IsEnum)
        {
            if (Enum.TryParse(type, input, ignoreCase: true, out object result) && Enum.IsDefined(type, result))
            {
                value = result;
                return true;
            }
            error = $"expected {type.Name} for '{argName}'";
            return false;
        }

        try
        {
            value = Convert.ChangeType(input, type, CultureInfo.InvariantCulture);
            return true;
        }
        catch
        {
            error = $"expected {GetFriendlyTypeName(type)} for '{argName}'";
            return false;
        }
    }

    private static string GetFriendlyTypeName(Type type)
    {
        if (type == typeof(int)) return "int";
        if (type == typeof(long)) return "long";
        if (type == typeof(float)) return "float";
        if (type == typeof(double)) return "double";
        if (type == typeof(bool)) return "bool";
        if (type == typeof(string)) return "string";
        return type.Name.ToLowerInvariant();
    }
}
