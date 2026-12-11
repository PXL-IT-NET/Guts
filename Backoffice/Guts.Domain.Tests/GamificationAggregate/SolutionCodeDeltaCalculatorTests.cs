using System.Collections.Generic;
using Guts.Domain.GamificationAggregate;
using NUnit.Framework;

namespace Guts.Domain.Tests.GamificationAggregate;

[TestFixture]
public class SolutionCodeDeltaCalculatorTests
{
    [Test]
    public void ExtractMeaningfulLines_IgnoresBlanksAndSoloBracesWhilePreservingCommentsLanguageAgnostically()
    {
        const string code = """
            // C# comment
            # Python comment
            -- SQL comment
            /* Block comment */

            public class Calculator
            {
                public int Add(int a, int b)
                {
                    return a + b;
                }
            }
            """;

        IReadOnlyList<string> lines = SolutionCodeDeltaCalculator.ExtractMeaningfulLines(code);

        Assert.That(lines, Is.EqualTo(new[]
        {
            "// C# comment",
            "# Python comment",
            "-- SQL comment",
            "/* Block comment */",
            "public class Calculator",
            "public int Add(int a, int b)",
            "return a + b;"
        }));
    }

    [Test]
    public void ExtractMeaningfulLines_AllmanAndKAndRBraceStyles_ProduceSameLineCount()
    {
        const string csharpAllman = """
            public int Clamp(int value)
            {
                if (value < 0)
                {
                    return 0;
                }
                return value;
            }
            """;

        const string javaKAndR = """
            public int Clamp(int value) {
                if (value < 0) {
                    return 0;
                }
                return value;
            }
            """;

        // Both styles have 4 meaningful header/statement lines when solo brace lines are excluded.
        Assert.That(SolutionCodeDeltaCalculator.ExtractMeaningfulLines(csharpAllman), Has.Count.EqualTo(4));
        Assert.That(SolutionCodeDeltaCalculator.ExtractMeaningfulLines(javaKAndR), Has.Count.EqualTo(4));
    }

    [Test]
    public void CalculateMeaningfulLocDelta_UnchangedStarterComments_DoNotInflateDelta()
    {
        var baseline = new[]
        {
            new SolutionFileContent("solution.py", """
                # TODO: implement add
                def add(a, b):
                    pass
                """)
        };

        var completion = new[]
        {
            new SolutionFileContent("solution.py", """
                # TODO: implement add
                def add(a, b):
                    return a + b
                """)
        };

        int delta = SolutionCodeDeltaCalculator.CalculateMeaningfulLocDelta(baseline, completion);

        Assert.That(delta, Is.EqualTo(1));
    }

    [Test]
    public void CalculateMeaningfulLocDelta_NullOrEmptyInputs_ReturnsZero()
    {
        Assert.That(SolutionCodeDeltaCalculator.CalculateMeaningfulLocDelta(null, null), Is.Zero);
        Assert.That(SolutionCodeDeltaCalculator.CalculateMeaningfulLocDelta([], []), Is.Zero);
        Assert.That(
            SolutionCodeDeltaCalculator.CalculateMeaningfulLocDelta(
                [new SolutionFileContent("Calc.cs", "int a = 1;")],
                []),
            Is.Zero);
    }

    [Test]
    public void CalculateMeaningfulLocDelta_CountsAddedAndModifiedLinesAcrossNormalizedPaths()
    {
        var baseline = new[]
        {
            new SolutionFileContent(@"src\Calc.cs", """
                public class Calc
                {
                    public int Add(int a, int b)
                    {
                        throw new NotImplementedException();
                    }
                }
                """)
        };

        var completion = new[]
        {
            new SolutionFileContent("SRC/calc.cs", """
                public class Calc
                {
                    public int Add(int a, int b)
                    {
                        int sum = a + b;
                        return sum;
                    }
                }
                """),
            new SolutionFileContent("src/Helper.cs", """
                public static class Helper
                {
                    public static int Double(int x) => x * 2;
                }
                """)
        };

        // Calc.cs: "int sum = a + b;" (+1), "return sum;" (+1) => 2
        // Helper.cs: new file => "public static class Helper" (+1), method (+1) => 2
        int delta = SolutionCodeDeltaCalculator.CalculateMeaningfulLocDelta(baseline, completion);

        Assert.That(delta, Is.EqualTo(4));
    }

    [Test]
    public void CalculateMeaningfulLocDelta_ReorderingOrDeletingLines_DoesNotInflateDelta()
    {
        var baseline = new[]
        {
            new SolutionFileContent("Program.cs", """
                int a = 1;
                int b = 2;
                int c = 3;
                """)
        };

        var completion = new[]
        {
            new SolutionFileContent("Program.cs", """
                int c = 3;
                int a = 1;
                """)
        };

        int delta = SolutionCodeDeltaCalculator.CalculateMeaningfulLocDelta(baseline, completion);

        Assert.That(delta, Is.Zero);
    }

    [Test]
    public void CalculateMeaningfulLocDelta_DuplicateLineAdded_CountsExtraOccurrences()
    {
        var baseline = new[]
        {
            new SolutionFileContent("Steps.cs", "total++;")
        };

        var completion = new[]
        {
            new SolutionFileContent("Steps.cs", """
                total++;
                total++;
                total++;
                """)
        };

        int delta = SolutionCodeDeltaCalculator.CalculateMeaningfulLocDelta(baseline, completion);

        Assert.That(delta, Is.EqualTo(2));
    }

    [Test]
    public void CalculateMeaningfulLocDelta_NullElementsOrBlankPaths_AreSafelyIgnored()
    {
        var baseline = new SolutionFileContent[]
        {
            null,
            new SolutionFileContent("   ", "int ignored = 1;")
        };

        var completion = new SolutionFileContent[]
        {
            null,
            new SolutionFileContent("", "int ignored = 2;"),
            new SolutionFileContent("Valid.cs", "int a = 1;")
        };

        int delta = SolutionCodeDeltaCalculator.CalculateMeaningfulLocDelta(baseline, completion);

        Assert.That(delta, Is.EqualTo(1));
    }
}
