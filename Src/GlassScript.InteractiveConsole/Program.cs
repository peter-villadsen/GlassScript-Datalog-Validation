using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using GlassScript.Language;
using GlassScript.Language.Lexer;
using GlassScript.Language.Parser;
using GlassScript.Language.Syntax;
using GlassScript.Language.Analysis;

namespace GlassScript.InteractiveConsole
{
    internal class Program
    {
        private static void Main(string[] args)
        {
            // Parse command-line arguments
            var options = ParseArguments(args);
            
            if (options.ShowHelp)
            {
                ShowHelp();
                return;
            }
            
            if (options.InputFile != null)
            {
                // File mode
                CompileFile(options);
            }
            else
            {
                // Interactive REPL mode
                RunRepl();
            }
        }

        private static CommandLineOptions ParseArguments(string[] args)
        {
            var options = new CommandLineOptions();
            
            for (int i = 0; i < args.Length; i++)
            {
                var arg = args[i];
                
                if (arg == "-v" || arg == "--verbose")
                {
                    options.Verbose = true;
                }
                else if (arg == "-o" || arg == "--output")
                {
                    if (i + 1 < args.Length)
                    {
                        options.OutputDirectory = args[++i];
                    }
                    else
                    {
                        Console.Error.WriteLine("Error: -o/--output requires a directory path");
                        options.ShowHelp = true;
                    }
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
                    Console.Error.WriteLine($"Error: Unknown option '{arg}'");
                    options.ShowHelp = true;
                }
            }
            
            return options;
        }

        private static void ShowHelp()
        {
            Console.WriteLine("GlassScript Compiler");
            Console.WriteLine();
            Console.WriteLine("Usage: GlassScript.InteractiveConsole.exe [options] [file]");
            Console.WriteLine();
            Console.WriteLine("Options:");
            Console.WriteLine("  -v, --verbose         Print tokens during compilation");
            Console.WriteLine("  -o, --output <dir>    Output directory for generated files (default: same as input)");
            Console.WriteLine("  -h, --help            Show this help message");
            Console.WriteLine();
            Console.WriteLine("If no file is specified, starts interactive REPL mode.");
        }

        private static void CompileFile(CommandLineOptions options)
        {
            if (!File.Exists(options.InputFile))
            {
                Console.Error.WriteLine($"Error: File not found '{options.InputFile}'");
                return;
            }
            
            GlassScriptLexer lexer = new GlassScriptLexer();
            GlassScriptParser parser = new GlassScriptParser(lexer.ErrorSink);
            
            // Read source file
            string sourceText = File.ReadAllText(options.InputFile);
            var sourceCode = new SourceCode(sourceText);
            var tokens = lexer.LexFile(sourceCode).ToArray();
            
            // Verbose: print tokens
            if (options.Verbose)
            {
                Console.WriteLine("=== TOKENS ===");
                foreach (var token in tokens)
                {
                    Console.WriteLine($"{token.Kind} ( \"{token.Value}\" )");
                }
                Console.WriteLine();
            }
            
            // Check for lexer errors
            if (lexer.ErrorSink.Count() > 0)
            {
                foreach (var error in lexer.ErrorSink)
                {
                    WriteError(error);
                }
                return;
            }
            
            // Parse
            var ast = parser.ParseFile(sourceCode, tokens, GlassScriptParserOptions.OptionalSemicolons);
            
            // Check for parser errors
            if (lexer.ErrorSink.Count() > 0)
            {
                foreach (var error in lexer.ErrorSink)
                {
                    WriteError(error);
                }
                return;
            }
            
            if (ast == null)
            {
                Console.Error.WriteLine("Error: Failed to parse file");
                return;
            }
            
            // Determine output directory and base filename
            string outputDir = options.OutputDirectory ?? Path.GetDirectoryName(Path.GetFullPath(options.InputFile));
            string baseName = Path.GetFileNameWithoutExtension(options.InputFile);
            
            if (!Directory.Exists(outputDir))
            {
                Directory.CreateDirectory(outputDir);
            }
            
            // Generate all outputs
            Console.WriteLine($"Compiling '{options.InputFile}'...");
            
            // Generate CFG Datalog facts
            var factGen = new DataLogFactGenerator();
            var facts = factGen.Generate(ast);
            string cfgFactsFile = Path.Combine(outputDir, baseName + "_cfg.dl");
            File.WriteAllText(cfgFactsFile, facts);
            Console.WriteLine($"  Generated CFG facts: {cfgFactsFile}");
            
            // Generate structural Datalog facts
            var structuralGen = new StructuralDatalogGenerator();
            var structuralFacts = structuralGen.Generate(ast);
            string structuralFactsFile = Path.Combine(outputDir, baseName + "_structural.dl");
            File.WriteAllText(structuralFactsFile, structuralFacts);
            Console.WriteLine($"  Generated structural facts: {structuralFactsFile}");
            
            // Generate complete Datalog analysis program
            var analysisRunner = new DatalogAnalysisRunner();
            var completeProgram = analysisRunner.GenerateCompleteProgram(ast);
            string analysisFile = Path.Combine(outputDir, baseName + "_analysis.dl");
            File.WriteAllText(analysisFile, completeProgram);
            Console.WriteLine($"  Generated analysis program: {analysisFile}");
            
            // Generate GraphViz DOT
            var dotGen = new GraphVizCfgGenerator();
            var dot = dotGen.Generate(ast);
            string dotFile = Path.Combine(outputDir, baseName + "_cfg.dot");
            File.WriteAllText(dotFile, dot);
            Console.WriteLine($"  Generated GraphViz DOT: {dotFile}");
            
            Console.WriteLine();
            Console.WriteLine("Compilation successful!");
            Console.WriteLine();
            Console.WriteLine(analysisRunner.GenerateUsageInstructions());
        }

        private static void RunRepl()
        {
            GlassScriptLexer lexer = new GlassScriptLexer();
            GlassScriptParser parser = new GlassScriptParser(lexer.ErrorSink);

            Console.WriteLine("GlassScript Interactive REPL");
            Console.WriteLine("Type code to analyze (Ctrl+C to exit)");
            Console.WriteLine();

            while (true)
            {
                Console.Write("GlassScript> ");
                var program = Console.ReadLine();
                var sourceCode = new SourceCode(program);
                var tokens = lexer.LexFile(sourceCode).ToArray();

                if (lexer.ErrorSink.Count() > 0)
                {
                    foreach (var error in lexer.ErrorSink)
                    {
                        Console.WriteLine(new string('-', Console.WindowWidth / 3));

                        WriteError(error);
                    }
                    lexer.ErrorSink.Clear();
                }
                else
                {
                    var ast = parser.ParseFile(sourceCode, tokens, GlassScriptParserOptions.OptionalSemicolons);
                    if (lexer.ErrorSink.Count() > 0)
                    {
                        foreach (var error in lexer.ErrorSink)
                        {
                            Console.WriteLine(new string('-', Console.WindowWidth / 3));

                            WriteError(error);
                        }
                        lexer.ErrorSink.Clear();
                    }
                    else if (ast != null)
                    {
                        // Show pretty-printed AST
                        var visitor = new PrettyPrintVisitor();
                        visitor.Visit(ast);
                        Console.WriteLine(visitor.ToString());

                        // Generate Soufflé Datalog facts (CFG-based)
                        var factGen = new DataLogFactGenerator();
                        var facts = factGen.Generate(ast);
                        Console.WriteLine(new string('-', Console.WindowWidth / 3));
                        Console.WriteLine("Soufflé CFG facts:");
                        Console.WriteLine(facts);

                        // Generate GraphViz DOT for CFG
                        var dotGen = new GraphVizCfgGenerator();
                        var dot = dotGen.Generate(ast);
                        Console.WriteLine(new string('-', Console.WindowWidth / 3));
                        Console.WriteLine("GraphViz CFG (DOT):");
                        Console.WriteLine(dot);

                        // Generate structural Datalog facts (AST-based)
                        var structuralGen = new StructuralDatalogGenerator();
                        var structuralFacts = structuralGen.Generate(ast);
                        Console.WriteLine(new string('-', Console.WindowWidth / 3));
                        Console.WriteLine("Structural Datalog facts:");
                        Console.WriteLine(structuralFacts);

                        // Generate complete Datalog analysis program
                        var analysisRunner = new DatalogAnalysisRunner();
                        var completeProgram = analysisRunner.GenerateCompleteProgram(ast);
                        Console.WriteLine(new string('-', Console.WindowWidth / 3));
                        Console.WriteLine("Complete Soufflé Analysis Program:");
                        Console.WriteLine(completeProgram);
                        
                        // Show usage instructions
                        Console.WriteLine(new string('-', Console.WindowWidth / 3));
                        Console.WriteLine(analysisRunner.GenerateUsageInstructions());
                    }
                }

                Console.WriteLine(new string('-', Console.WindowWidth / 2));
            }
        }

        private static void WriteError(ErrorEntry error)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            if (error.Lines.Length > 1)
            {
                Console.WriteLine(error.Lines.First());
                Console.CursorLeft = error.Span.Start.Column;
                Console.WriteLine(new string('^', error.Lines[0].Length - error.Span.Start.Column));
                for (int i = 1; i < error.Lines.Length - 1; i++)
                {
                    Console.WriteLine(error.Lines[i]);
                    Console.WriteLine(new string('^', error.Lines[i].Length));
                }
                Console.WriteLine(error.Lines.Last());
                Console.WriteLine(new string('^', error.Lines.Last().Length - error.Span.End.Column));
            }
            else
            {
                Console.WriteLine(error.Lines.First());
                Console.CursorLeft = error.Span.Start.Column;
                Console.WriteLine(new string('^', error.Span.Length));
                Console.WriteLine($"{error.Severity} {error.Span}: {error.Message}");
            }
            Console.ForegroundColor = ConsoleColor.Gray;
        }
    }

    internal class CommandLineOptions
    {
        public bool Verbose { get; set; }
        public string OutputDirectory { get; set; }
        public string InputFile { get; set; }
        public bool ShowHelp { get; set; }
    }
}
