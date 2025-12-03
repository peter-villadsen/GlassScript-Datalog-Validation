# GlassScript Compiler - Command Line Usage

## Overview

The GlassScript compiler can operate in two modes:
1. **File Compilation Mode**: Compile a source file and generate analysis artifacts
2. **Interactive REPL Mode**: Interactive read-eval-print loop for exploring the language

## Command Line Syntax

```
GlassScript.InteractiveConsole.exe [options] [file]
```

## Options

| Option | Long Form | Description |
|--------|-----------|-------------|
| `-v` | `--verbose` | Print tokens during compilation (useful for debugging lexer issues) |
| `-o <dir>` | `--output <dir>` | Specify output directory for generated files (default: same directory as input file) |
| `-h` | `--help` | Show help message and exit |

## File Compilation Mode

When a source file is provided, the compiler generates the following artifacts:

### Generated Files

| File | Description |
|------|-------------|
| `<basename>_cfg.dl` | Control Flow Graph facts in Datalog format with structured IDs |
| `<basename>_structural.dl` | Structural AST facts in Datalog format with structured IDs |
| `<basename>_analysis.dl` | Complete Soufflé analysis program (combines facts + rules) |
| `<basename>_cfg.dot` | GraphViz DOT file for visualizing the CFG |

### Examples

**Basic compilation:**
```bash
GlassScript.InteractiveConsole.exe myprogram.gs
```
Generates files in the same directory as `myprogram.gs`:
- `myprogram_cfg.dl`
- `myprogram_structural.dl`
- `myprogram_analysis.dl`
- `myprogram_cfg.dot`

**Compilation with verbose output:**
```bash
GlassScript.InteractiveConsole.exe -v myprogram.gs
```
Prints all tokens to the console before generating output files.

**Compilation with custom output directory:**
```bash
GlassScript.InteractiveConsole.exe -o analysis_output myprogram.gs
```
Generates files in the `analysis_output` directory (created if it doesn't exist).

**Combined options:**
```bash
GlassScript.InteractiveConsole.exe -v -o build/analysis myprogram.gs
```
Verbose mode with output to `build/analysis` directory.

## Interactive REPL Mode

When no file is provided, the compiler starts in interactive mode:

```bash
GlassScript.InteractiveConsole.exe
```

### REPL Features

- **Interactive Analysis**: Type code directly and see immediate analysis results
- **Pretty-Printed AST**: See the parsed abstract syntax tree
- **CFG Facts**: See control flow graph Datalog facts
- **GraphViz Output**: See DOT format for visualization
- **Structural Facts**: See hierarchical AST structure facts
- **Complete Analysis**: See the full Soufflé analysis program

### REPL Example Session

```
GlassScript Interactive REPL
Type code to analyze (Ctrl+C to exit)

GlassScript> var x = 5; print(x);
[SourceDocument 0:0-0:18]
  [VariableDeclaration 0:0-0:10 Name=x Type=var]
    [ConstantExpression 0:8-0:9 Value=5 Kind=Integer]
  [MethodCallExpression 0:12-0:21]
    [IdentifierExpression 0:12-0:17 Identifier=print]
    [IdentifierExpression 0:18-0:19 Identifier=x]
    
-------------------------------------------
Soufflé CFG facts:
node("Global..1", "SourceDocument", 0, 0, 0, 18).
node("Global..2", "VariableDeclaration", 0, 0, 0, 10).
def("x", "Global..2").
...
```

## Error Handling

### Compilation Errors

If the source file contains syntax errors, the compiler will:
1. Print error messages with line/column information
2. Highlight the error location with `^` markers
3. Exit without generating output files

**Example:**
```
Error: File 'myprogram.gs' line 5, column 12
var x = ;
        ^
Syntax Error: Expected expression
```

### File Not Found

If the specified input file doesn't exist:
```
Error: File not found 'myprogram.gs'
```

### Missing Output Directory Argument

If `-o` is specified without a directory:
```
Error: -o/--output requires a directory path
```

## Structured IDs

All generated facts use structured IDs instead of sequential numbers:

### ID Format: `"ClassName.MethodName.LocalId"`

**Examples:**
- `"Calculator.add.0"` - Method declaration for `Calculator.add`
- `"Calculator.add.5"` - Node 5 within `Calculator.add`
- `"Global.main.0"` - Top-level `main` function
- `"Calculator.process.lambda$1.3"` - Node 3 within first lambda in `Calculator.process`

### Benefits of Structured IDs

1. **Human-Readable**: Easy to understand which code a node represents
2. **Stable**: IDs don't change when other files are modified
3. **Separate Compilation**: Can analyze modules independently
4. **Debuggable**: Easy to trace nodes across different outputs
5. **Consistent**: Same ID in CFG facts and structural facts

## Working with Generated Files

### Running Soufflé Analysis

```bash
# Generate the analysis program
GlassScript.InteractiveConsole.exe myprogram.gs

# Run with Soufflé
souffle -D- myprogram_analysis.dl
```

The `-D-` flag outputs results to stdout.

### Visualizing CFG with GraphViz

```bash
# Generate the DOT file
GlassScript.InteractiveConsole.exe myprogram.gs

# Render to PNG with GraphViz
dot -Tpng myprogram_cfg.dot -o myprogram_cfg.png

# Render to SVG
dot -Tsvg myprogram_cfg.dot -o myprogram_cfg.svg
```

### Combining Facts in Custom Datalog Queries

The CFG and structural facts use the same ID scheme, so you can combine them:

**example_query.dl:**
```datalog
// Include the generated facts
#include "myprogram_cfg.dl"
#include "myprogram_structural.dl"

// Custom query: find arithmetic operations in unreachable code
.decl unreachableArithmetic(id:symbol, op:symbol, line:number)

unreachableArithmetic(id, op, line) :-
    arithmetic(id, _, op),      // from structural facts
    !reachable(id),             // from CFG analysis
    node(id, _, line, _, _, _). // from CFG facts

.output unreachableArithmetic
```

Run with: `souffle -D- example_query.dl`

## Workflow Examples

### Static Analysis Workflow

```bash
# 1. Compile source to generate analysis program
GlassScript.InteractiveConsole.exe -o analysis src/Calculator.gs

# 2. Run dead code analysis
souffle -D- analysis/Calculator_analysis.dl > analysis_results.txt

# 3. Review results
cat analysis_results.txt | grep unneededAssignment
```

### Visualization Workflow

```bash
# 1. Compile source
GlassScript.InteractiveConsole.exe -o viz src/Calculator.gs

# 2. Generate CFG image
dot -Tpng viz/Calculator_cfg.dot -o viz/Calculator_cfg.png

# 3. Open in browser/viewer
start viz/Calculator_cfg.png
```

### Multi-File Analysis Workflow

```bash
# Compile each file separately
GlassScript.InteractiveConsole.exe -o build File1.gs
GlassScript.InteractiveConsole.exe -o build File2.gs
GlassScript.InteractiveConsole.exe -o build File3.gs

# Create combined analysis
cat build/*_cfg.dl > build/combined_facts.dl
cat build/File1_analysis.dl | grep "^.decl\|^.output" > build/combined_analysis.dl
cat build/combined_facts.dl >> build/combined_analysis.dl

# Run combined analysis
souffle -D- build/combined_analysis.dl
```

## Tips and Best Practices

### 1. Use Verbose Mode for Debugging

When troubleshooting lexer issues, use `-v` to see exactly how your code is tokenized:
```bash
GlassScript.InteractiveConsole.exe -v problem.gs
```

### 2. Organize Output with Directories

Keep generated files organized by using output directories:
```bash
GlassScript.InteractiveConsole.exe -o build/debug src/myprogram.gs
```

### 3. Automate with Scripts

Create build scripts for larger projects:

**build.sh (bash):**
```bash
#!/bin/bash
for file in src/*.gs; do
    basename=$(basename "$file" .gs)
    GlassScript.InteractiveConsole.exe -o "build/$basename" "$file"
done
```

**build.bat (Windows):**
```batch
@echo off
for %%f in (src\*.gs) do (
    GlassScript.InteractiveConsole.exe -o build\%%~nf %%f
)
```

### 4. Version Control Integration

Add to `.gitignore`:
```
# GlassScript generated files
*_cfg.dl
*_structural.dl
*_analysis.dl
*_cfg.dot
*.png
*.svg
build/
output/
```

### 5. CI/CD Integration

**Example GitHub Actions workflow:**
```yaml
- name: Analyze GlassScript
  run: |
    GlassScript.InteractiveConsole.exe -o analysis src/main.gs
    souffle -D- analysis/main_analysis.dl > results.txt
    if grep -q "unneededAssignment" results.txt; then
      echo "Found dead code!"
      exit 1
    fi
```

## Troubleshooting

### Issue: "File not found" error
**Solution**: Use absolute paths or ensure the file exists:
```bash
GlassScript.InteractiveConsole.exe "C:\full\path\to\file.gs"
```

### Issue: Output directory not created
**Solution**: Check write permissions for the target directory

### Issue: No output in REPL
**Solution**: Check for syntax errors - the REPL only shows output for valid code

### Issue: Soufflé errors when running analysis
**Solution**: Ensure you have Soufflé installed and in your PATH:
```bash
souffle --version
```

## Additional Resources

- **Structured IDs Documentation**: See `STRUCTURED_IDS_IMPLEMENTATION.md`
- **ID Naming Consistency**: See `ID_NAMING_CONSISTENCY.md`
- **Analysis Examples**: See `Src\GlassScript\Language\Analysis\EXAMPLES.md`
- **Test Suite**: See `Src\GlassScript.Tests\CfgGenerationTests.cs`

## Summary

The GlassScript compiler provides:
- ? File compilation with multiple output formats
- ? Interactive REPL for experimentation
- ? Verbose mode for debugging
- ? Customizable output directories
- ? Structured IDs for stable, human-readable analysis
- ? Integration with Soufflé and GraphViz
- ? Support for separate compilation and modular analysis
