using System.Reflection;
using SettingsSensei.Core.Tests;

// Minimal test runner: every public static void method in a class whose name ends with "Tests" is a test.
var tests = Assembly.GetExecutingAssembly().GetTypes()
    .Where(t => t.Name.EndsWith("Tests"))
    .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static)
        .Where(m => m.ReturnType == typeof(void) && m.GetParameters().Length == 0))
    .OrderBy(m => m.DeclaringType!.Name).ThenBy(m => m.Name)
    .ToList();

var failed = 0;
foreach (var test in tests)
{
    var name = $"{test.DeclaringType!.Name}.{test.Name}";
    try
    {
        test.Invoke(null, null);
        Console.WriteLine($"  pass  {name}");
    }
    catch (TargetInvocationException ex)
    {
        failed++;
        Console.WriteLine($"  FAIL  {name}: {ex.InnerException?.Message}");
    }
}

Console.WriteLine($"{tests.Count - failed}/{tests.Count} passed");
return failed == 0 ? 0 : 1;

namespace SettingsSensei.Core.Tests
{
    internal static class Assert
    {
        public static void Equal<T>(T expected, T actual, string? what = null)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new Exception($"{what ?? "value"}: expected <{expected}>, got <{actual}>");
        }

        public static void True(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        public static T NotNull<T>(T? value, string what) where T : class =>
            value ?? throw new Exception($"{what} was null");

        public static string DataPath(params string[] parts) =>
            Path.Combine(new[] { AppContext.BaseDirectory, "data" }.Concat(parts).ToArray());
    }
}
