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
            sb.AppendLine("// - reachable(node)");
            sb.AppendLine("//   All nodes reachable from entry points (for debugging)");
            sb.AppendLine("//");
            sb.AppendLine("// - reaches(var, defNode, atNode)");
            sb.AppendLine("//   Which definitions reach which program points (for debugging)");
            sb.AppendLine("//");
            sb.AppendLine("// - liveAfter(var, node) / liveBefore(var, node)");
            sb.AppendLine("//   Live variable analysis results (for debugging)");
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
            
            if (!results.Any(kv => kv.Value.Count > 0))
            {
                sb.AppendLine("? No issues found!");
            }
            
            return sb.ToString();
        }
    }
}
