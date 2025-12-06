# GlassScript Visitor-Based Analysis Console

This console application demonstrates **how to implement Datalog-style dataflow analyses using traditional compiler visitor patterns**, without requiring external tools like Soufflé.

## Overview

This is a complete implementation of the visitor-based analysis architecture described in `Docs/VisitorBasedAnalysisArchitecture.md`. It proves that **all the Datalog analyses can be implemented in a traditional visitor framework**.

The application performs the following analyses:
1. **Reachability Analysis** - Detects unreachable code
2. **Reaching Definitions Analysis** - Tracks which variable definitions reach which uses
3. **Live Variable Analysis** - Determines which variables are live at each point
4. **Dead Store Detection** - Finds 3 types of unused assignments:
   - Dead stores (not live after assignment)
   - Redundant assignments (always overwritten before use)
   - Unconsumed assignments (variable never used anywhere)

## Quick Start

### Analyze a File

```bash
cd Src/GlassScript.Visitors.InteractiveConsole
dotnet run -- ..\..\TestFiles\analysis-test.gs
```

### Verbose Mode (Shows CFG Details)

```bash
dotnet run -- ..\..\TestFiles\analysis-test.gs -v
```

### REPL Mode

```bash
dotnet run
```

Then type GlassScript code and press Enter to analyze it.

## Example Output

Given this code:
```glassscript
func example(int:c) {
    x = 1;
    
    if (c > 0) {
        x = 2;
    } else {
        x = 3;
    }
    
    return x;
}
```

The analyzer outputs:
```
==============================================
Analysis Results
==============================================

Line 2:     x = 1;
            ^^^^^
[WARNING] Dead store: assignment to 'x' is never used
  (from Dead Store analysis)

==============================================
Summary: 1 warning(s), 0 error(s)
==============================================
```

## Architecture

The analysis follows a multi-phase pipeline:

```
Source Code
    ?
[Parser] ? AST
    ?
[CfgBuilder Visitor] ? Control Flow Graph
    ?
[Reachability Analysis] ? Mark unreachable nodes
    ?
[Reaching Definitions] ? Track variable definitions
    ?
[Live Variable Analysis] ? Determine liveness
    ?
[Dead Store Detector] ? Generate diagnostics
```

### Key Components

1. **CfgBuilder** (`GlassScript.Visitors.Analysis`)
   - Extends `SourceVisitor` to traverse AST
   - Builds CFG with nodes and edges
   - Tracks variable definitions and uses at each node

2. **Dataflow Analyses** (`GlassScript.Visitors.Analysis`)
   - **ReachabilityAnalysis**: Forward propagation from entry points
   - **ReachingDefinitionsAnalysis**: Forward Gen/Kill analysis
   - **LiveVariableAnalysis**: Backward Use/Def analysis
   - All use fixed-point iteration until convergence

3. **Dead Store Detector** (`GlassScript.Visitors.Analysis`)
   - Uses analysis results to find 3 types of issues
   - Generates diagnostics with precise source locations

4. **AnalysisPipeline** (`GlassScript.Visitors.Analysis`)
   - Orchestrates all analyses in correct order
   - Provides summary and detailed reporting

## Command Line Options

```
Usage:
  GlassScript.Visitors.InteractiveConsole.exe [file] [options]

Options:
  -v, --verbose    Show detailed analysis results (CFG, live variables, etc.)
  -h, --help       Show this help message

File Mode:
  Analyze a GlassScript source file
  
REPL Mode:
  Enter code interactively (when no file specified)
```

## Comparison with Datalog Approach

This visitor-based implementation provides:

**Advantages:**
- ? No external dependencies (Soufflé not required)
- ? Full control over algorithms
- ? Easy to debug (step through code)
- ? Direct access to AST and type information
- ? Can integrate complex logic not expressible in Datalog

**Trade-offs:**
- More code to write (~1,600 lines vs ~300 lines of Datalog)
- Must manually implement fixed-point iteration
- Performance depends on implementation quality

## Test Files

See `TestFiles/analysis-test.gs` for example code demonstrating:
- Dead stores
- Unreachable code
- Unconsumed variables
- Good code (no issues)

## Implementation Details

### Fixed-Point Iteration

All dataflow analyses use fixed-point iteration:

```csharp
bool changed;
do
{
    changed = false;
    
    foreach (var node in cfg.Nodes.Values)
    {
        var oldValue = node.AnalysisResult;
        var newValue = ComputeNewValue(node);
        
        if (!oldValue.Equals(newValue))
        {
            node.AnalysisResult = newValue;
            changed = true;
        }
    }
} while (changed);
```

### CFG Node Structure

Each CFG node stores:
- **DefsHere**: Variables defined at this node
- **UsesHere**: Variables used at this node
- **Successors/Predecessors**: CFG edges
- **ReachingDefsIn/Out**: Reaching definitions (forward analysis)
- **LiveInVars/LiveOutVars**: Live variables (backward analysis)
- **IsReachable**: Reachability flag

### Dataflow Equations

**Reachability:**
```
Reachable(n) = n is entry point OR ? predecessor p: Reachable(p)
```

**Reaching Definitions:**
```
In(n)  = ? Out(p) for all predecessors p
Out(n) = (In(n) - Kill(n)) ? Gen(n)
```

**Live Variables:**
```
Out(n) = ? In(s) for all successors s
In(n)  = Use(n) ? (Out(n) - Def(n))
```

## Building from Source

```bash
cd Src/GlassScript.Visitors.InteractiveConsole
dotnet build
dotnet run -- [options]
```

## Running Tests

The test file demonstrates all analysis capabilities:

```bash
dotnet run -- ..\..\TestFiles\analysis-test.gs
```

Expected output: 3 warnings (dead store, unreachable code, unconsumed variable)

## Extension Points

To add new analyses:

1. Create analysis class in `GlassScript.Visitors.Analysis`
2. Implement `Analyze(ControlFlowGraph cfg)` method
3. Add to `AnalysisPipeline`
4. Generate diagnostics

Example analyses to add:
- Constant propagation
- Null safety analysis
- Uninitialized variable detection
- Type inference

See `Docs/VisitorBasedAnalysisArchitecture.md` for detailed examples.

## Related Documentation

- `Docs/VisitorBasedAnalysisArchitecture.md` - Architecture overview and theory
- `Docs/VisitorBasedImplementationSummary.md` - Implementation details
- `Docs/QuickStartGuide.md` - Getting started guide
- `Src/GlassScript.Visitors.Analysis/README.md` - Analysis library documentation

## License

Same as GlassScript project.
