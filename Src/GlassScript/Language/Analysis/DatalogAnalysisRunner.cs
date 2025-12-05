using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GlassScript.Language.Syntax;

namespace GlassScript.Language.Analysis
{
    /// <summary>
    /// Combines facts and rules to produce a complete Soufflé program for analysis.
    /// Can also format analysis results for display.
    /// Supports multiple Datalog dialects (Soufflé, Sharpalog).
    /// </summary>
    public sealed class DatalogAnalysisRunner
    {
        private readonly DataLogFactGenerator _factGen = new DataLogFactGenerator();
        private readonly DatalogDialect _dialect;
        
        public DatalogAnalysisRunner() : this(DatalogDialect.Souffle)
        {
        }
        
        public DatalogAnalysisRunner(DatalogDialect dialect)
        {
            _dialect = dialect;
        }
        
        /// <summary>
        /// Generates a complete Datalog program (rules + facts) for the given AST.
        /// </summary>
        public string GenerateCompleteProgram(SourceDocument ast)
        {
            var sb = new StringBuilder();
            
            var rulesGen = new DatalogRulesGenerator(_dialect);
            
            // Add rules
            sb.AppendLine(rulesGen.GenerateRules());
            sb.AppendLine();
            sb.AppendLine("// ========================================");
            sb.AppendLine("// Facts (from source code)");
            sb.AppendLine("// ========================================");
            sb.AppendLine();
            
            // Add facts
            sb.Append(_factGen.Generate(ast));
            
            return sb.ToString();
        }

        /// <summary>
        /// Generates a human-readable analysis summary.
        /// This would typically be run after Soufflé processes the program.
        /// For now, provides guidance on how to use the output.
        /// </summary>
        public string GenerateUsageInstructions()
        {
            var sb = new StringBuilder();
            
            sb.AppendLine("// ========================================");
            sb.AppendLine("// How to Run This Analysis");
            sb.AppendLine("// ========================================");
            sb.AppendLine("//");
            sb.AppendLine("// 1. Save the generated Soufflé program to a file (e.g., 'analysis.dl')");
            sb.AppendLine("// 2. Run Soufflé: souffle -D- analysis.dl");
            sb.AppendLine("//    (The -D- flag outputs results to stdout)");
            sb.AppendLine("//");
            sb.AppendLine("// The analysis will output:");
            sb.AppendLine("//");
            sb.AppendLine("// - unneededAssignment(var, node, line, col)");
            sb.AppendLine("//   Assignments where the value is never used");
            sb.AppendLine("//   Example: x = 1; if (c) { x = 2; } else { x = 3; }");
            sb.AppendLine("//            The first x = 1 is unneeded.");
            sb.AppendLine("//");
            sb.AppendLine("// - redundantAssignment(var, node, line, col)");
            sb.AppendLine("//   Assignments that are always overwritten before use");
            sb.AppendLine("//   Same as unneeded but detected differently.");
            sb.AppendLine("//");
            sb.AppendLine("// - unconsumedAssignment(var, node, line, col)");
            sb.AppendLine("//   Assignments where the variable is NEVER used anywhere");
            sb.AppendLine("//   Example: x = 3; print(1);  // x is assigned but never consumed");
            sb.AppendLine("//");
            sb.AppendLine("// - writeOnlyVariable(var)");
            sb.AppendLine("//   Variables that are only written to, never read");
            sb.AppendLine("//");
            sb.AppendLine("// - unreachableNode(node, kind, line, col)");
            sb.AppendLine("//   Code that can never be executed");
            sb.AppendLine("//   Example: return x; y = 5;  // y = 5 is unreachable");
            sb.AppendLine("//");

            sb.AppendLine("// - codeAfterReturn(node, kind, line, col, returnLine)");
            sb.AppendLine("//   Statements that appear after a return in the same block");
            sb.AppendLine("//");
            sb.AppendLine("// - constantCondition(ifNode, conditionValue, line, col)");
            sb.AppendLine("//   If-statement with a constant condition (always true or false)");
            sb.AppendLine("//   Example: if (1 + 2 > 3) { ... }  // condition is always false");
            sb.AppendLine("//");
            sb.AppendLine("// - deadBranch(ifNode, branchBlock, conditionValue, line, col)");
            sb.AppendLine("//   Branch that can never execute due to constant condition");
            sb.AppendLine("//   Example: if (1 > 2) { dead code }  // then-branch is dead");
            sb.AppendLine("//");
            sb.AppendLine("// - computedValue(exprNode, value)");
            sb.AppendLine("//   Constant-folded value for expressions");
            sb.AppendLine("//   Example: 1 + 2 evaluates to 3");
            sb.AppendLine("//");
            sb.AppendLine("// - deadLoop(loopNode, conditionValue, line, col)");
            sb.AppendLine("//   Loop with constant false condition - body never executes");
            sb.AppendLine("//   Example: while (1 > 2) { ... }  // condition is always false");
            sb.AppendLine("//");
            sb.AppendLine("// - infiniteLoop(loopNode, conditionValue, line, col)");
            sb.AppendLine("//   Loop with constant true condition - warning about potential infinite loop");
            sb.AppendLine("//   Example: while (1 < 2) { ... }  // condition is always true");
            sb.AppendLine("//");
            sb.AppendLine("// - divideByZeroUnsafe(divExpr, divisor, line, col)");
            sb.AppendLine("//   Division where the divisor is PROVABLY zero (error)");
            sb.AppendLine("//   Example: int i = 0; print 2 / i;  // i is definitely 0");
            sb.AppendLine("//");
            sb.AppendLine("// - divideByZeroPossiblyUnsafe(divExpr, divisor, line, col)");
            sb.AppendLine("//   Division where the divisor MAY BE zero (warning)");
            sb.AppendLine("//   Example: if (a > 0) {...} else { print 2/a; }  // a might be <= 0");
            sb.AppendLine("//");
            sb.AppendLine("// - nullDereferenceUnsafe(derefNode, var, line, col)");
            sb.AppendLine("//   Dereference where the pointer is PROVABLY null (error)");
            sb.AppendLine("//   Example: var ptr = null; ptr.foo();  // ptr is definitely null");
            sb.AppendLine("//");
            sb.AppendLine("// - nullDereferencePossiblyUnsafe(derefNode, var, line, col)");
            sb.AppendLine("//   Dereference where the pointer MAY BE null (warning)");
            sb.AppendLine("//   Example: if (ptr != null || x > 2) { ptr.foo(); }  // x might be > 2");
            sb.AppendLine("//");
            sb.AppendLine("// - reachable(node)");
            sb.AppendLine("//   All nodes reachable from entry points (for debugging)");
            sb.AppendLine("//");
            sb.AppendLine("// - reaches(var, defNode, atNode)");
            sb.AppendLine("//   Which definitions reach which program points (for debugging)");
            sb.AppendLine("//");
            sb.AppendLine("// - liveAfter(var, node) / liveBefore(var, node)");
            sb.AppendLine("//   Live variable analysis results (for debugging)");
            sb.AppendLine("//");
            sb.AppendLine("// ========================================");
            sb.AppendLine("// Function Summary Analysis (Interprocedural)");
            sb.AppendLine("// ========================================");
            sb.AppendLine("//");
            sb.AppendLine("// - alwaysReturns(funcId)");
            sb.AppendLine("//   Functions that have return statements on all paths");
            sb.AppendLine("//   Example: func square(x) { return x * x; }  // always returns");
            sb.AppendLine("//");
            sb.AppendLine("// - mayNotReturn(funcId)");
            sb.AppendLine("//   Functions that may exit without returning a value");
            sb.AppendLine("//   Example: func print(x) { }  // no return statement");
            sb.AppendLine("//");
            sb.AppendLine("// - hasSideEffects(funcId)");
            sb.AppendLine("//   Functions that modify state or call other functions");
            sb.AppendLine("//   Example: func increment(x) { int y = x + 1; return y; }  // has assignment");
            sb.AppendLine("//");
            sb.AppendLine("// - constantReturn(funcId, value)");
            sb.AppendLine("//   Functions that always return the same constant value");
            sb.AppendLine("//   Example: func getTrue() { return 1; }  // constantReturn(..., 1)");
            sb.AppendLine("//");
            sb.AppendLine("// - codeAfterNonReturningCall(callSite, afterNode, line, col)");
            sb.AppendLine("//   Code after calling a function that may not return");
            sb.AppendLine("//   (Note: In this simple analysis, most functions do return)");
            sb.AppendLine("//");
            sb.AppendLine("// Benefits of Function Summaries:");
            sb.AppendLine("//   - Constant propagation across function boundaries");
            sb.AppendLine("//   - More precise dead code detection");
            sb.AppendLine("//   - Side effect tracking for optimization");
            sb.AppendLine("//   - Handles recursion through fixed-point computation");
            sb.AppendLine("//");
            sb.AppendLine();
            
            return sb.ToString();
        }

        /// <summary>
        /// Formats warnings from the analysis in a human-readable format.
        /// </summary>
        public static string FormatWarnings(Dictionary<string, List<string[]>> results, SourceCode sourceCode)
        {
            var sb = new StringBuilder();
            
            sb.AppendLine("========================================");
            sb.AppendLine("Code Quality Analysis Results");
            sb.AppendLine("========================================");
            sb.AppendLine();
            
            // Unneeded assignments
            if (results.TryGetValue("unneededAssignment", out var unneeded) && unneeded.Count > 0)
            {
                sb.AppendLine("? UNNEEDED ASSIGNMENTS");
                sb.AppendLine(new string('-', 40));
                foreach (var tuple in unneeded)
                {
                    // Format: var, defNode, line, col
                    var varName = tuple[0];
                    var line = tuple[2];
                    var col = tuple[3];
                    sb.AppendLine($"  Variable '{varName}' assigned at line {line}, col {col} but value never used");
                    if (sourceCode != null)
                    {
                        try
                        {
                            var sourceLine = sourceCode.GetLine(int.Parse(line));
                            sb.AppendLine($"    > {sourceLine.Trim()}");
                        }
                        catch { }
                    }
                }
                sb.AppendLine();
            }
            
            // Redundant assignments
            if (results.TryGetValue("redundantAssignment", out var redundant) && redundant.Count > 0)
            {
                sb.AppendLine("? REDUNDANT ASSIGNMENTS");
                sb.AppendLine(new string('-', 40));
                foreach (var tuple in redundant)
                {
                    var varName = tuple[0];
                    var line = tuple[2];
                    var col = tuple[3];
                    sb.AppendLine($"  Variable '{varName}' assigned at line {line}, col {col} but overwritten before use");
                    if (sourceCode != null)
                    {
                        try
                        {
                            var sourceLine = sourceCode.GetLine(int.Parse(line));
                            sb.AppendLine($"    > {sourceLine.Trim()}");
                        }
                        catch { }
                    }
                }
                sb.AppendLine();
            }
            
            // Unconsumed assignments (never used anywhere)
            if (results.TryGetValue("unconsumedAssignment", out var unconsumed) && unconsumed.Count > 0)
            {
                sb.AppendLine("? UNCONSUMED ASSIGNMENTS");
                sb.AppendLine(new string('-', 40));
                sb.AppendLine("  (Variable assigned but NEVER used anywhere in the program)");
                foreach (var tuple in unconsumed)
                {
                    var varName = tuple[0];
                    var line = tuple[2];
                    var col = tuple[3];
                    sb.AppendLine($"  Variable '{varName}' assigned at line {line}, col {col} but never consumed");
                    if (sourceCode != null)
                    {
                        try
                        {
                            var sourceLine = sourceCode.GetLine(int.Parse(line));
                            sb.AppendLine($"    > {sourceLine.Trim()}");
                        }
                        catch { }
                    }
                }
                sb.AppendLine();
            }
            
            
            // Unreachable code
            if (results.TryGetValue("unreachableNode", out var unreachable) && unreachable.Count > 0)
            {
                sb.AppendLine("? UNREACHABLE CODE");
                sb.AppendLine(new string('-', 40));
                foreach (var tuple in unreachable)
                {
                    // Format: node, kind, line, col
                    var kind = tuple[1];
                    var line = tuple[2];
                    var col = tuple[3];
                    sb.AppendLine($"  {kind} at line {line}, col {col} is unreachable");
                    if (sourceCode != null)
                    {
                        try
                        {
                            var sourceLine = sourceCode.GetLine(int.Parse(line));
                            sb.AppendLine($"    > {sourceLine.Trim()}");
                        }
                        catch { }
                    }
                }
                sb.AppendLine();
            }
            
            // Code after return
            if (results.TryGetValue("codeAfterReturn", out var afterReturn) && afterReturn.Count > 0)
            {
                sb.AppendLine("? CODE AFTER RETURN");
                sb.AppendLine(new string('-', 40));
                foreach (var tuple in afterReturn)
                {
                    // Format: node, kind, line, col, returnLine
                    var kind = tuple[1];
                    var line = tuple[2];
                    var col = tuple[3];
                    var retLine = tuple[4];
                    sb.AppendLine($"  {kind} at line {line}, col {col} appears after return at line {retLine}");
                    if (sourceCode != null)
                    {
                        try
                        {
                            var sourceLine = sourceCode.GetLine(int.Parse(line));
                            sb.AppendLine($"    > {sourceLine.Trim()}");
                        }
                        catch { }
                    }
                }
                sb.AppendLine();
            }
            
            // Constant conditions
            if (results.TryGetValue("constantCondition", out var constCond) && constCond.Count > 0)
            {
                sb.AppendLine("? CONSTANT CONDITION");
                sb.AppendLine(new string('-', 40));
                foreach (var tuple in constCond)
                {
                    // Format: ifNode, conditionValue, line, col
                    var condVal = tuple[1];
                    var line = tuple[2];
                    var col = tuple[3];
                    var result = condVal == "0" ? "always FALSE" : "always TRUE";
                    sb.AppendLine($"  If-statement at line {line}, col {col} - condition is {result}");
                    if (sourceCode != null)
                    {
                        try
                        {
                            var sourceLine = sourceCode.GetLine(int.Parse(line));
                            sb.AppendLine($"    > {sourceLine.Trim()}");
                        }
                        catch { }
                    }
                }
                sb.AppendLine();
            }
            
            // Dead branches
            if (results.TryGetValue("deadBranch", out var deadBranch) && deadBranch.Count > 0)
            {
                sb.AppendLine("? DEAD BRANCH (UNREACHABLE DUE TO CONSTANT CONDITION)");
                sb.AppendLine(new string('-', 40));
                foreach (var tuple in deadBranch)
                {
                    // Format: ifNode, branchBlock, conditionValue, line, col
                    var condVal = tuple[2];
                    var line = tuple[3];
                    var col = tuple[4];
                    var branchType = condVal == "0" ? "then" : "else";
                    sb.AppendLine($"  {branchType}-branch at line {line}, col {col} is unreachable (condition = {condVal})");
                    if (sourceCode != null)
                    {
                        try
                        {
                            var sourceLine = sourceCode.GetLine(int.Parse(line));
                            sb.AppendLine($"    > {sourceLine.Trim()}");
                        }
                        catch { }
                    }
                }
                sb.AppendLine();
            }
            
            // Dead loops
            if (results.TryGetValue("deadLoop", out var deadLoop) && deadLoop.Count > 0)
            {
                sb.AppendLine("? DEAD LOOP (CONDITION ALWAYS FALSE)");
                sb.AppendLine(new string('-', 40));
                foreach (var tuple in deadLoop)
                {
                    // Format: loopNode, conditionValue, line, col
                    var condVal = tuple[1];
                    var line = tuple[2];
                    var col = tuple[3];
                    sb.AppendLine($"  Loop at line {line}, col {col} - condition is always false, body never executes");
                    if (sourceCode != null)
                    {
                        try
                        {
                            var sourceLine = sourceCode.GetLine(int.Parse(line));
                            sb.AppendLine($"    > {sourceLine.Trim()}");
                        }
                        catch { }
                    }
                }
                sb.AppendLine();
            }
            
            // Infinite loops
            if (results.TryGetValue("infiniteLoop", out var infiniteLoop) && infiniteLoop.Count > 0)
            {
                sb.AppendLine("? INFINITE LOOP (CONDITION ALWAYS TRUE)");
                sb.AppendLine(new string('-', 40));
                foreach (var tuple in infiniteLoop)
                {
                    // Format: loopNode, conditionValue, line, col
                    var condVal = tuple[1];
                    var line = tuple[2];
                    var col = tuple[3];
                    sb.AppendLine($"  Loop at line {line}, col {col} - condition is always true (no break detected)");
                    if (sourceCode != null)
                    {
                        try
                        {
                            var sourceLine = sourceCode.GetLine(int.Parse(line));
                            sb.AppendLine($"    > {sourceLine.Trim()}");
                        }
                        catch { }
                    }
                }
                sb.AppendLine();
            }
            
            // Divide-by-zero errors (provably unsafe)
            if (results.TryGetValue("divideByZeroUnsafe", out var divZeroUnsafe) && divZeroUnsafe.Count > 0)
            {
                sb.AppendLine("? DIVIDE BY ZERO (PROVABLY UNSAFE)");
                sb.AppendLine(new string('-', 40));
                foreach (var tuple in divZeroUnsafe)
                {
                    // Format: divExpr, divisor, line, col
                    var line = tuple[2];
                    var col = tuple[3];
                    sb.AppendLine($"  Division at line {line}, col {col} - divisor is definitely zero");
                    if (sourceCode != null)
                    {
                        try
                        {
                            var sourceLine = sourceCode.GetLine(int.Parse(line));
                            sb.AppendLine($"    > {sourceLine.Trim()}");
                        }
                        catch { }
                    }
                }
                sb.AppendLine();
            }
            
            // Divide-by-zero warnings (possibly unsafe)
            if (results.TryGetValue("divideByZeroPossiblyUnsafe", out var divZeroPossibly) && divZeroPossibly.Count > 0)
            {
                sb.AppendLine("? DIVIDE BY ZERO (POSSIBLY UNSAFE)");
                sb.AppendLine(new string('-', 40));
                foreach (var tuple in divZeroPossibly)
                {
                    // Format: divExpr, divisor, line, col
                    var line = tuple[2];
                    var col = tuple[3];
                    sb.AppendLine($"  Division at line {line}, col {col} - divisor may be zero");
                    if (sourceCode != null)
                    {
                        try
                        {
                            var sourceLine = sourceCode.GetLine(int.Parse(line));
                            sb.AppendLine($"    > {sourceLine.Trim()}");
                        }
                        catch { }
                    }
                }
                sb.AppendLine();
            }
            
            // Null dereference errors (provably unsafe)
            if (results.TryGetValue("nullDereferenceUnsafe", out var nullUnsafe) && nullUnsafe.Count > 0)
            {
                sb.AppendLine("? NULL DEREFERENCE (PROVABLY UNSAFE)");
                sb.AppendLine(new string('-', 40));
                foreach (var tuple in nullUnsafe)
                {
                    // Format: derefNode, var, line, col
                    var varName = tuple[1];
                    var line = tuple[2];
                    var col = tuple[3];
                    sb.AppendLine($"  Dereference of '{varName}' at line {line}, col {col} - variable is definitely null");
                    if (sourceCode != null)
                    {
                        try
                        {
                            var sourceLine = sourceCode.GetLine(int.Parse(line));
                            sb.AppendLine($"    > {sourceLine.Trim()}");
                        }
                        catch { }
                    }
                }
                sb.AppendLine();
            }
            
            // Null dereference warnings (possibly unsafe)
            if (results.TryGetValue("nullDereferencePossiblyUnsafe", out var nullPossibly) && nullPossibly.Count > 0)
            {
                sb.AppendLine("? NULL DEREFERENCE (POSSIBLY UNSAFE)");
                sb.AppendLine(new string('-', 40));
                foreach (var tuple in nullPossibly)
                {
                    // Format: derefNode, var, line, col
                    var varName = tuple[1];
                    var line = tuple[2];
                    var col = tuple[3];
                    sb.AppendLine($"  Dereference of '{varName}' at line {line}, col {col} - variable may be null");
                    if (sourceCode != null)
                    {
                        try
                        {
                            var sourceLine = sourceCode.GetLine(int.Parse(line));
                            sb.AppendLine($"    > {sourceLine.Trim()}");
                        }
                        catch { }
                    }
                }
                sb.AppendLine();
            }
            
            if (!results.Any(kv => kv.Value.Count > 0))
            {
                sb.AppendLine("? No issues found!");
            }
            
            return sb.ToString();
        }
    }
}
