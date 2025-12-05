using System;
using System.Collections.Generic;
using System.Linq;
using GlassScript.Language;

namespace GlassScript.Language.Analysis
{
    /// <summary>
    /// Converts Datalog analysis results to ErrorEntry objects for consistent error reporting.
    /// </summary>
    public static class AnalysisErrorConverter
    {
        public static IEnumerable<ErrorEntry> ConvertToErrors(
            DatalogResults results, 
            SourceCode sourceCode)
        {
            foreach (var warning in GetWarningsWithPositions(results))
            {
                var severity = GetSeverity(warning.RelationType);
                var message = FormatMessage(warning);
                
                // Get the actual source span
                var span = GetSourceSpan(warning, sourceCode);
                
                // ErrorEntry constructor: (string message, string[] lines, Severity severity, SourceSpan span)
                var lines = sourceCode.GetLines(span.Start.Line, span.End.Line);
                
                yield return new ErrorEntry(
                    message,
                    lines,
                    severity,
                    span
                );
            }
        }
        
        private static IEnumerable<AnalysisWarning> GetWarningsWithPositions(DatalogResults results)
        {
            foreach (var relationName in results.GetRelationNames())
            {
                foreach (var tuple in results.GetTuples(relationName))
                {
                    if (TryParseWarning(relationName, tuple, out var warning))
                    {
                        yield return warning;
                    }
                }
            }
        }
        
        private static bool TryParseWarning(string relationName, string[] tuple, out AnalysisWarning warning)
        {
            warning = null!;
            
            // Most relations have line/col as last two fields
            // Example: unneededAssignment(var, defNode, line, col)
            if (tuple.Length >= 2 && 
                int.TryParse(tuple[^2], out int line) && 
                int.TryParse(tuple[^1], out int col))
            {
                warning = new AnalysisWarning(relationName, line, col, tuple);
                return true;
            }
            
            return false;
        }
        
        private static SourceSpan GetSourceSpan(AnalysisWarning warning, SourceCode sourceCode)
        {
            // SourceLocation constructor: (int index, int line, int column)
            // Calculate index by counting characters up to this position
            int startIndex = 0;
            var lines = sourceCode.Lines;
            for (int i = 0; i < warning.Line - 1 && i < lines.Length; i++)
            {
                startIndex += lines[i].Length + 1; // +1 for newline
            }
            startIndex += warning.Column;
            
            var start = new SourceLocation(startIndex, warning.Line, warning.Column);
            
            // Try to highlight a meaningful span
            var line = sourceCode.GetLine(warning.Line);
            if (line != null && warning.Column < line.Length)
            {
                // Find the end of the token at this position
                int endCol = warning.Column;
                while (endCol < line.Length && !char.IsWhiteSpace(line[endCol]))
                {
                    endCol++;
                }
                
                int endIndex = startIndex + (endCol - warning.Column);
                var end = new SourceLocation(endIndex, warning.Line, endCol);
                return new SourceSpan(start, end);
            }
            
            // Fallback: single character span
            return new SourceSpan(start, new SourceLocation(startIndex + 1, warning.Line, warning.Column + 1));
        }
        
        private static Severity GetSeverity(string relationType)
        {
            return relationType switch
            {
                // Errors - definite bugs
                "divideByZeroUnsafe" => Severity.Error,
                "nullDereferenceUnsafe" => Severity.Error,
                
                // Warnings - likely bugs or code quality issues
                "unreachableNode" => Severity.Warning,
                "unneededAssignment" => Severity.Warning,
                "redundantAssignment" => Severity.Warning,
                "unconsumedAssignment" => Severity.Warning,
                "writeOnlyVariable" => Severity.Warning,
                "constantCondition" => Severity.Warning,
                "deadBranch" => Severity.Warning,
                "deadLoop" => Severity.Warning,
                "codeAfterReturn" => Severity.Warning,
                "deadFunction" => Severity.Warning,
                "divideByZeroPossiblyUnsafe" => Severity.Warning,
                "nullDereferencePossiblyUnsafe" => Severity.Warning,
                
                // Info - suggestions
                "infiniteLoop" => Severity.Message,
                
                // Default
                _ => Severity.Message
            };
        }
        
        private static string FormatMessage(AnalysisWarning warning)
        {
            return warning.RelationType switch
            {
                "unneededAssignment" => 
                    $"Assignment to '{warning.Data[0]}' is never used",
                    
                "redundantAssignment" => 
                    $"Assignment to '{warning.Data[0]}' is overwritten before being used",
                    
                "unconsumedAssignment" => 
                    $"Variable '{warning.Data[0]}' is assigned but never read anywhere in the program",
                    
                "writeOnlyVariable" =>
                    $"Variable '{warning.Data[0]}' is written to but never read",
                    
                "unreachableNode" => 
                    $"Unreachable {FormatNodeKind(warning.Data[1])} detected",
                    
                "codeAfterReturn" => 
                    $"{FormatNodeKind(warning.Data[1])} appears after return statement at line {warning.Data[4]}",
                    
                "constantCondition" => 
                    FormatConstantCondition(warning.Data[1]),
                    
                "deadBranch" => 
                    $"Branch is unreachable (condition is always {FormatConditionValue(warning.Data[2])})",
                    
                "deadLoop" => 
                    $"Loop body never executes (condition is always false)",
                    
                "infiniteLoop" => 
                    $"Potential infinite loop (condition is always true)",
                    
                "divideByZeroUnsafe" => 
                    $"Division by zero detected",
                    
                "divideByZeroPossiblyUnsafe" => 
                    $"Possible division by zero",
                    
                "nullDereferenceUnsafe" => 
                    $"Null dereference of variable '{warning.Data[1]}'",
                    
                "nullDereferencePossiblyUnsafe" => 
                    $"Possible null dereference of variable '{warning.Data[1]}'",
                    
                "deadFunction" =>
                    $"Function '{warning.Data[2]}' is never called",
                    
                _ => $"Analysis issue: {warning.RelationType}"
            };
        }
        
        private static string FormatNodeKind(string kind)
        {
            // Convert PascalCase node kinds to readable names
            return kind switch
            {
                "VariableDeclaration" => "variable declaration",
                "ExpressionStatement" => "statement",
                "IfStatement" => "if statement",
                "WhileStatement" => "while loop",
                "ForStatement" => "for loop",
                "ReturnStatement" => "return statement",
                "BlockStatement" => "code block",
                "MethodDeclaration" => "method",
                "BinaryExpression" => "expression",
                _ => kind.ToLower()
            };
        }
        
        private static string FormatConditionValue(string value)
        {
            if (value == "0")
                return "false";
            if (double.TryParse(value, out double d) && d != 0)
                return "true";
            return value;
        }
        
        private static string FormatConstantCondition(string value)
        {
            if (value == "0")
                return "Condition is always false";
            if (double.TryParse(value, out double d) && d != 0)
                return "Condition is always true";
            return $"Condition is constant ({value})";
        }
    }
}
