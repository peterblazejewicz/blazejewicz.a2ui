namespace Blazejewicz.A2Ui.Core.Functions;

/// <summary>
/// Extension methods for opting into non-Basic helper functions on <see cref="FunctionRegistryBuilder"/>.
/// </summary>
public static class FunctionRegistryExtensions
{
    /// <summary>
    /// Registers the 12 non-Basic helper functions (<c>capitalize</c>, arithmetic, comparison,
    /// and string predicates) on <paramref name="builder"/>.
    /// </summary>
    /// <param name="builder">The function registry builder to populate.</param>
    /// <returns>The same <paramref name="builder"/> instance for chaining.</returns>
    public static FunctionRegistryBuilder RegisterExtendedHelpers(this FunctionRegistryBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        return builder
            // Formatting
            .Register("capitalize", BuiltInFunctions.Capitalize)
            // Arithmetic
            .Register("add", BuiltInFunctions.Add)
            .Register("subtract", BuiltInFunctions.Subtract)
            .Register("multiply", BuiltInFunctions.Multiply)
            .Register("divide", BuiltInFunctions.Divide)
            // Comparison
            .Register("equals", BuiltInFunctions.Equals)
            .Register("not_equals", BuiltInFunctions.NotEquals)
            .Register("greater_than", BuiltInFunctions.GreaterThan)
            .Register("less_than", BuiltInFunctions.LessThan)
            // String predicates
            .Register("contains", BuiltInFunctions.Contains)
            .Register("starts_with", BuiltInFunctions.StartsWith)
            .Register("ends_with", BuiltInFunctions.EndsWith);
    }
}
