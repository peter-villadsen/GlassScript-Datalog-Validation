using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlassScript.Language;
using GlassScript.Language.Lexer;
using GlassScript.Language.Parser;
using GlassScript.Language.Syntax;
using GlassScript.Visitors.Analysis;

namespace GlassScript.Visitors.InteractiveConsole;

/// <summary>
/// Interactive console for visitor-based dataflow analysis.
/// 
/// This demonstrates how to use the visitor-based analysis framework
/// to detect code quality issues without external tools like Soufflé.
/// 
/// ## Features
/// - Accepts GlassScript source files
/// - Builds Control Flow Graph (CFG)
/// - Runs dataflow analyses:
///   * Reachability (unreachable code detection)
///   * Reaching Definitions (tracks which defs reach which uses)
///   * Live Variables (tracks which variables are live)
///   * Dead Store Detection (finds unused assignments)
/// - Displays source code with inline error markers
/// 
/// ## Usage
/// 
/// ### File Mode:
/// ```
/// GlassScript.Visitors.InteractiveConsole.exe program.gs
/// GlassScript.Visitors.InteractiveConsole.exe program.gs -v  (verbose)
/// ```
/// 
/// ### REPL Mode:
/// ```
/// GlassScript.Visitors.InteractiveConsole.exe
/// ```
/// 
/// ## Output Format
/// Shows source code annotated with warnings:
/// ```
/// func example(int:c) {
///     x = 1;
///     ^^^^^
///     [WARNING] Dead store: assignment to 'x' is never used
///     
///     if (c > 0) {
///         x = 2;
///     }
///     return x;
/// }
/// 
/// Summary: 1 warning(s), 0 error(s)
/// ```
/// </summary>
class Program
{
    static void Main(string[] args)
    {
        var options = ParseArgs(args);
        
        if (options.ShowHelp)
        {
            ShowHelp();
            return;
        }
        
        if (options.InputFile != null)
        {
            AnalyzeFile(options);
        }
        else
        {
            RunRepl(options);
        }
    }
    
    static CommandLineOptions ParseArgs(string[] args)
    {
        var options = new CommandLineOptions();
        
        for (int i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            
            if (arg == "-v" || arg == "--verbose")
            {
                options.Verbose = true;
            }
            else if (arg == "-h" || arg == "--help")
            {
                options.ShowHelp = true;
            }
            else if (!arg.StartsWith("-"))
            {
                options.InputFile = arg;
            }
            else
            {
                Console.Error.WriteLine($"Unknown option: {arg}");
                options.ShowHelp = true;
            }
        }
        
        return options;
    }
    
    static void ShowHelp()
    {
        Console.WriteLine(@"
GlassScript Visitor-Based Analysis Console
==========================================

Performs dataflow analysis using visitor pattern (no external tools required).

Usage:
  GlassScript.Visitors.InteractiveConsole.exe [file] [options]

Options:
  -v, --verbose    Show detailed analysis results (CFG, live variables, etc.)
  -h, --help       Show this help message

File Mode:
  GlassScript.Visitors.InteractiveConsole.exe program.gs
  
REPL Mode:
  GlassScript.Visitors.InteractiveConsole.exe
  (Enter GlassScript code, then Ctrl+C to exit)

Analyses Performed:
  • Reachability Analysis       - Finds unreachable code
  • Reaching Definitions         - Tracks which defs reach which uses
  • Live Variable Analysis       - Determines which variables are live
  • Dead Store Detection         - Finds unused assignments (3 types)
    - Dead stores                (not live after assignment)
    - Redundant assignments      (always overwritten before use)
    - Unconsumed assignments     (variable never used anywhere)
");
    }
    
    static void AnalyzeFile(CommandLineOptions options)
    {
        if (!File.Exists(options.InputFile))
        {
            Console.Error.WriteLine($"Error: File not found '{options.InputFile}'");
            return;
        }
        
        var sourceText = File.ReadAllText(options.InputFile!);
        var sourceCode = new SourceCode(sourceText);
        
        Console.WriteLine("==============================================");
        Console.WriteLine("GlassScript Visitor-Based Analysis");
        Console.WriteLine("==============================================");
        Console.WriteLine();
        Console.WriteLine($"Source File: {options.InputFile}");
        Console.WriteLine();
        
        var (ast, diagnostics) = ParseSource(sourceCode);
        
        if (ast == null)
        {
            Console.Error.WriteLine("Failed to parse source code.");
            foreach (var error in diagnostics)
            {
                Console.Error.WriteLine($"  {error}");
            }
            return;
        }
        
        // Run analysis pipeline
        var pipeline = new AnalysisPipeline();
        var cfg = pipeline.BuildCfg(ast);
        
        pipeline.RunReachabilityAnalysis(cfg);
        pipeline.RunReachingDefinitionsAnalysis(cfg);
        pipeline.RunLiveVariableAnalysis(cfg);
        
        var analysisDiagnostics = pipeline.GetDiagnostics(cfg);
        
        // Show source code
        Console.WriteLine("Source Code:");
        Console.WriteLine("------------");
        Console.WriteLine(sourceCode.Contents);
        Console.WriteLine();
        
        // Show verbose analysis results
        if (options.Verbose)
        {
            Console.WriteLine(pipeline.GetCfgSummary(cfg));
            Console.WriteLine();
            
            Console.WriteLine("========================================");
            Console.WriteLine("Detailed Node Analysis");
            Console.WriteLine("========================================");
            foreach (var node in cfg.Nodes.Values.OrderBy(n => n.Span.Start.Line)
                .ThenBy(n => n.Span.Start.Column).Take(20))
            {
                Console.WriteLine(pipeline.GetNodeAnalysisDetails(node));
            }
            Console.WriteLine();
        }
        
        // Show diagnostics
        Console.WriteLine("==============================================");
        Console.WriteLine("Analysis Results");
        Console.WriteLine("==============================================");
        Console.WriteLine();
        
        if (analysisDiagnostics.Count == 0)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("? No issues found!");
            Console.ForegroundColor = ConsoleColor.Gray;
        }
        else
        {
            DisplayDiagnostics(analysisDiagnostics, sourceCode);
        }
        
        // Summary
        var warnings = analysisDiagnostics.Count(d => d.Severity == DiagnosticSeverity.Warning);
        var errors = analysisDiagnostics.Count(d => d.Severity == DiagnosticSeverity.Error);
        
        Console.WriteLine();
        Console.WriteLine("==============================================");
        Console.WriteLine($"Summary: {warnings} warning(s), {errors} error(s)");
        Console.WriteLine("==============================================");
    }
    
    static void RunRepl(CommandLineOptions options)
    {
        Console.WriteLine("GlassScript Visitor Analysis REPL");
        Console.WriteLine("Type code and press Enter. Ctrl+C to exit.");
        Console.WriteLine();
        
        while (true)
        {
            Console.Write("GlassScript> ");
            var input = Console.ReadLine();
            
            if (string.IsNullOrWhiteSpace(input))
                continue;
            
            var sourceCode = new SourceCode(input);
            var (ast, parseErrors) = ParseSource(sourceCode);
            
            if (ast == null)
            {
                Console.WriteLine("Parse error:");
                foreach (var error in parseErrors)
                {
                    Console.WriteLine($"  {error}");
                }
                Console.WriteLine();
                continue;
            }
            
            // Run analysis
            var pipeline = new AnalysisPipeline();
            var diagnostics = pipeline.RunAllAnalyses(ast);
            
            if (diagnostics.Count == 0)
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("? No issues found");
                Console.ForegroundColor = ConsoleColor.Gray;
            }
            else
            {
                DisplayDiagnostics(diagnostics, sourceCode);
            }
            
            Console.WriteLine();
        }
    }
    
    static (SourceDocument? ast, List<ErrorEntry> errors) ParseSource(SourceCode sourceCode)
    {
        var lexer = new GlassScriptLexer();
        var tokens = lexer.LexFile(sourceCode).ToArray();
        
        if (lexer.ErrorSink.Any())
        {
            return (null, lexer.ErrorSink.ToList());
        }
        
        var parser = new GlassScriptParser(lexer.ErrorSink);
        var ast = parser.ParseFile(sourceCode, tokens, GlassScriptParserOptions.OptionalSemicolons);
        
        if (lexer.ErrorSink.Any())
        {
            return (null, lexer.ErrorSink.ToList());
        }
        
        return (ast, new List<ErrorEntry>());
    }
    
    static void DisplayDiagnostics(List<AnalysisDiagnostic> diagnostics, SourceCode sourceCode)
    {
        // Group by line for better display
        var grouped = diagnostics.OrderBy(d => d.Span.Start.Line)
            .ThenBy(d => d.Span.Start.Column)
            .GroupBy(d => d.Span.Start.Line);
        
        foreach (var lineGroup in grouped)
        {
            var line = lineGroup.Key;
            
            // Get the source line
            var sourceLine = GetSourceLine(sourceCode, line);
            
            foreach (var diag in lineGroup)
            {
                // Show the source line
                Console.WriteLine($"Line {line}: {sourceLine}");
                
                // Show the caret (^^^) under the problematic code
                var startCol = diag.Span.Start.Column;
                var length = Math.Max(1, diag.Span.Length);
                var spaces = new string(' ', startCol + $"Line {line}: ".Length);
                var carets = new string('^', length);
                
                Console.ForegroundColor = diag.Severity switch
                {
                    DiagnosticSeverity.Error => ConsoleColor.Red,
                    DiagnosticSeverity.Warning => ConsoleColor.Yellow,
                    _ => ConsoleColor.Cyan
                };
                
                Console.WriteLine(spaces + carets);
                Console.WriteLine($"[{diag.Severity.ToString().ToUpper()}] {diag.Message}");
                
                if (diag.AnalysisName != null)
                {
                    Console.WriteLine($"  (from {diag.AnalysisName} analysis)");
                }
                
                Console.ForegroundColor = ConsoleColor.Gray;
                Console.WriteLine();
            }
        }
    }
    
    static string GetSourceLine(SourceCode sourceCode, int lineNumber)
    {
        // Lines in SourceCode are 1-indexed
        if (lineNumber >= 1 && lineNumber <= sourceCode.Lines.Length)
        {
            return sourceCode.GetLine(lineNumber);
        }
        return "";
    }
}

class CommandLineOptions
{
    public string? InputFile { get; set; }
    public bool Verbose { get; set; }
    public bool ShowHelp { get; set; }
}
