namespace StockFlow.ArchitectureTests;

internal static class Violations
{
    /// <summary>
    /// Fails with every violation on its own line. <c>Assert.Empty</c> would cut each one off
    /// after 50 characters, before the part that says what was used.
    /// </summary>
    public static void AssertNone(List<string> violations)
    {
        if (violations.Count > 0)
        {
            Assert.Fail(Environment.NewLine + string.Join(Environment.NewLine, violations));
        }
    }

    /// <summary>
    /// Compares two lists of names and fails with what one has and the other doesn't.
    /// <c>Assert.Equal</c> would cut the names off the same way.
    /// </summary>
    public static void AssertSame(
        List<string> expected,
        List<string> actual,
        string onlyInActual,
        string onlyInExpected)
    {
        var violations = new List<string>();
        foreach (var name in actual)
        {
            if (!expected.Contains(name))
            {
                violations.Add($"{onlyInActual}: {name}");
            }
        }

        foreach (var name in expected)
        {
            if (!actual.Contains(name))
            {
                violations.Add($"{onlyInExpected}: {name}");
            }
        }

        AssertNone(violations);
    }
}
