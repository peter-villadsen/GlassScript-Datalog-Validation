# GraphViz Rendering Refactoring - Independent Library

## Overview

This document describes the second refactoring that extracted GraphViz rendering into a completely independent `GraphViz.Rendering` library, solving the circular dependency problem.

## Problem: Circular Dependencies

After the first refactoring, we had:
```
GlassScript.Visualization
    ? (depends on)
GlassScript
```

**The Issue**: If GlassScript wanted to use visualization features (e.g., to render custom DOT graphs), it couldn't depend on `GlassScript.Visualization` because that would create a circular dependency.

## Solution: Extract Independent Rendering Library

We created a new **independent** library that has no dependencies on GlassScript:

```
????????????????????????????????????
?   GraphViz.Rendering             ?  ? NEW: Independent, reusable
?   - DotRenderer                  ?
?   - Depends on: GraphVizNet only ?
????????????????????????????????????
                ?
                |
    ??????????????????????????
    |                        |
?????????????????   ??????????????????????
?  GlassScript  ?   ?  GlassScript.      ?
?               ?   ?  Visualization     ?
?  Can now use  ?   ?                    ?
?  DotRenderer! ?   ?  Combines both     ?
?????????????????   ??????????????????????
        ?                   ?
        ?????????????????????
                |
    ??????????????????????????
    |                        |
?????????????????????????  ??????????????
?  GlassScript.         ?  ? GlassScript?
?  InteractiveConsole   ?  ? .Tests     ?
?????????????????????????  ??????????????
```

## Changes Made

### 1. Created GraphViz.Rendering Project

**File**: `Src/GraphViz.Rendering/GraphViz.Rendering.csproj`
- **Independent** library (no GlassScript dependency)
- References `GraphVizNet` package only
- Target: .NET 9

**File**: `Src/GraphViz.Rendering/DotRenderer.cs`
- Generic DOT renderer with no project-specific dependencies
- Methods:
  - `RenderToPng(string dotContent, string outputPath)` ? PNG files
  - `RenderToSvg(string dotContent, string outputPath)` ? SVG files
  - `RenderToPdf(string dotContent, string outputPath)` ? PDF files
  - `RenderToFormat(string dotContent, string outputPath, string format)` ? Any format
  - `RenderToBytes(string dotContent, string format)` ? Byte arrays

**Key Design Decision**: Uses `GraphVizNet.GraphViz` with fully qualified name to avoid namespace collision with `GraphViz.Rendering` namespace.

### 2. Updated GlassScript.Visualization

**File**: `Src/GlassScript.Visualization/GraphViz.Visualization.csproj`
- **Removed**: `GraphVizNet` package reference
- **Added**: Project reference to `GraphViz.Rendering`
- Now depends on:
  - `GlassScript` (for AST types)
  - `GraphViz.Rendering` (for rendering)

**File**: `Src/GlassScript.Visualization/GraphVizRenderer.cs`
- Simplified to use `DotRenderer`
- No longer directly uses `GraphVizNet`
- Methods delegate to `DotRenderer`:

```csharp
public bool GeneratePng(SourceDocument doc, string outputPath, bool includeSourceText = true)
{
    var dotContent = GenerateDot(doc, includeSourceText);
    return _renderer.RenderToPng(dotContent, outputPath);
}
```

### 3. Updated Solution

Added `GraphViz.Rendering` to the solution file.

## New Architecture Benefits

### ? No Circular Dependencies
```
GraphViz.Rendering (independent)
    ?
    ??? GlassScript ? Can now render DOT!
    ??? GlassScript.Visualization
    ??? GlassScript.InteractiveConsole
    ??? GlassScript.Tests
```

### ? Reusable Across Projects
Any .NET project can use `GraphViz.Rendering` without needing GlassScript.

### ? Single Responsibility
- `GraphViz.Rendering` ? Renders DOT strings to images (generic)
- `GraphVizCfgGenerator` ? Generates DOT from GlassScript AST (specific)
- `GraphVizRenderer` ? Combines both for convenience (composition)

### ? Flexible Integration
```csharp
// GlassScript can now generate AND render DOT
using GlassScript.Language.Analysis;
using GraphViz.Rendering;

var generator = new GraphVizCfgGenerator();
var dotContent = generator.Generate(sourceDocument);

var renderer = new DotRenderer();
renderer.RenderToPng(dotContent, "output.png");
```

### ? Domain-Agnostic Rendering
```csharp
// Use DotRenderer for any DOT content
using GraphViz.Rendering;

string customDot = @"
digraph MyGraph {
    A -> B;
    B -> C;
}
";

var renderer = new DotRenderer();
renderer.RenderToPng(customDot, "my-graph.png");
```

## Usage Examples

### Example 1: GlassScript Using DotRenderer Directly

```csharp
// In GlassScript project - generate custom visualization
using GraphViz.Rendering;
using System.Text;

public class CustomVisualizer
{
    public void VisualizeDataStructure(MyDataStructure data, string outputPath)
    {
        var dot = new StringBuilder();
        dot.AppendLine("digraph CustomGraph {");
        
        foreach (var node in data.Nodes)
        {
            dot.AppendLine($"  {node.Id} [label=\"{node.Name}\"];");
        }
        
        foreach (var edge in data.Edges)
        {
            dot.AppendLine($"  {edge.From} -> {edge.To};");
        }
        
        dot.AppendLine("}");
        
        var renderer = new DotRenderer();
        renderer.RenderToPng(dot.ToString(), outputPath);
    }
}
```

### Example 2: Using GraphVizRenderer (Convenience Wrapper)

```csharp
// High-level API for GlassScript CFG visualization
using GlassScript.Visualization;

var renderer = new GraphVizRenderer();
renderer.GeneratePng(sourceDocument, "cfg.png");
```

### Example 3: Independent Tool Using DotRenderer

```csharp
// Completely separate project
using GraphViz.Rendering;

class Program
{
    static void Main()
    {
        string dot = File.ReadAllText("input.dot");
        var renderer = new DotRenderer();
        
        renderer.RenderToPng(dot, "output.png");
        renderer.RenderToSvg(dot, "output.svg");
        renderer.RenderToPdf(dot, "output.pdf");
    }
}
```

## Migration Guide

### If You Were Using GlassScript.Visualization

No changes needed! The API remains the same.

```csharp
// Still works exactly the same
using GlassScript.Visualization;

var renderer = new GraphVizRenderer();
renderer.GeneratePng(sourceDocument, "output.png");
```

### If GlassScript Needs to Render DOT

```csharp
// NEW: GlassScript can now render DOT directly!
using GraphViz.Rendering;

var dotContent = GenerateMyDotContent();
var renderer = new DotRenderer();
renderer.RenderToPng(dotContent, "output.png");
```

## Project Dependencies Summary

| Project | Depends On |
|---------|------------|
| **GraphViz.Rendering** | GraphVizNet only (independent) |
| **GlassScript** | Can optionally use GraphViz.Rendering |
| **GlassScript.Visualization** | GlassScript + GraphViz.Rendering |
| **GlassScript.InteractiveConsole** | GlassScript + GlassScript.Visualization |
| **GlassScript.Tests** | GlassScript + GlassScript.Visualization |

## Native Dependencies

The `graphviz/` folder (native binaries from GraphVizNet) now appears in:
- ? `GraphViz.Rendering/bin/`
- ? `GlassScript.Visualization/bin/` (via transitive dependency)
- ? `GlassScript.InteractiveConsole/bin/` (via transitive dependency)
- ? `GlassScript.Tests/bin/` (via transitive dependency)
- ? **NOT** in `GlassScript/bin/` (unless GlassScript explicitly references GraphViz.Rendering)

## Build Verification

```bash
# Build GraphViz.Rendering (independent)
cd Src/GraphViz.Rendering
dotnet build  # Should succeed with only GraphVizNet dependency

# Build GlassScript (can optionally use GraphViz.Rendering)
cd ../GlassScript
dotnet build  # Succeeds without GraphViz.Rendering

# Build entire solution
cd ../..
dotnet build  # All projects build successfully
```

## Summary

This refactoring successfully:
- ? Eliminated circular dependency constraints
- ? Created reusable, independent rendering library
- ? Maintained all existing functionality
- ? Enabled GlassScript to use visualization features
- ? Improved testability and modularity
- ? Follows SOLID principles (Single Responsibility, Dependency Inversion)

The architecture is now flexible, maintainable, and allows any component to visualize DOT graphs without circular dependencies.
