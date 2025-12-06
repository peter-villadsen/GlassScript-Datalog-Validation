# GraphViz Visualization Refactoring

## Overview

This document describes the refactoring that separated GraphViz visualization functionality from the core GlassScript library into a dedicated `GlassScript.Visualization` project.

## Motivation

The `graphviz` folder in the GlassScript project contained native binaries from the `GraphVizNet` NuGet package. However, the core GlassScript library is focused on language parsing, AST generation, and analysis - it should not depend on visualization libraries.

### Issues with Original Design

1. **Dependency Pollution**: Core language library had a dependency on GraphVizNet
2. **Build Artifacts**: Native GraphViz binaries were copied to the core library output
3. **Separation of Concerns**: Visualization is not a core language concern
4. **Reusability**: Other projects couldn't use GlassScript without pulling in visualization dependencies

## Solution

Created a new project structure with clear separation:

```
GlassScript/
??? Src/
?   ??? GlassScript/                    (Core library)
?   ?   ??? Language/
?   ?       ??? Analysis/
?   ?           ??? GraphVizCfgGenerator.cs  (DOT generation only)
?   ?
?   ??? GlassScript.Visualization/      (NEW - Visualization library)
?   ?   ??? GraphVizRenderer.cs         (PNG/SVG/PDF rendering)
?   ?   ??? graphviz/                   (Native binaries - at build time)
?   ?
?   ??? GlassScript.InteractiveConsole/ (Console app)
?   ?   ??? graphviz/                   (Native binaries - at build time)
?   ?
?   ??? GlassScript.Tests/              (Test project)
?       ??? graphviz/                   (Native binaries - at build time)
```

## Changes Made

### 1. Created GlassScript.Visualization Project

**File**: `Src/GlassScript.Visualization/GlassScript.Visualization.csproj`
- References `GlassScript` project
- Includes `GraphVizNet` NuGet package

**File**: `Src/GlassScript.Visualization/GraphVizRenderer.cs`
- New class that wraps `GraphVizCfgGenerator`
- Provides `GeneratePng()`, `GenerateSvg()`, `GeneratePdf()` methods
- Moved PNG rendering logic from core library

### 2. Updated GlassScript Core Project

**File**: `Src/GlassScript/GlassScript.csproj`
- **Removed**: `GraphVizNet` package reference

**File**: `Src/GlassScript/Language/Analysis/GraphVizCfgGenerator.cs`
- **Removed**: `using GraphVizNet;`
- **Removed**: `using System.IO;`
- **Removed**: `using System.Diagnostics;`
- **Removed**: `GeneratePng()` method
- **Kept**: `Generate()` method (DOT string generation)

### 3. Updated Consumer Projects

**File**: `Src/GlassScript.InteractiveConsole/GlassScript.InteractiveConsole.csproj`
- **Added**: Project reference to `GlassScript.Visualization`

**File**: `Src/GlassScript.InteractiveConsole/Program.cs`
- **Added**: `using GlassScript.Visualization;`
- **Changed**: Replaced `dotGen.GeneratePng()` with `new GraphVizRenderer().GeneratePng()`

**File**: `Src/GlassScript.Tests/GlassScript.Tests.csproj`
- **Added**: Project reference to `GlassScript.Visualization`

### 4. Updated Git Configuration

**File**: `.gitignore`
- **Added**: `graphviz/` and `**/graphviz/` entries

## Benefits

### 1. Clean Dependency Graph
```
GlassScript (no external deps)
    ?
    |
GlassScript.Visualization (depends on GraphVizNet)
    ?
    |
    +--- GlassScript.InteractiveConsole
    |
    +--- GlassScript.Tests
```

### 2. Reduced Core Library Footprint
- Core library has no NuGet package dependencies
- Smaller binary size
- Faster build times for core library

### 3. Optional Visualization
- Projects can use GlassScript without visualization
- Visualization is opt-in via project reference

### 4. Native Binaries Only Where Needed
- `graphviz/` folder only appears in Visualization project and its consumers
- Not in core library output
- Properly excluded from source control

### 5. Better Testability
- Core library can be tested without visualization dependencies
- Visualization can be tested independently

## API Changes

### Before (Old API)
```csharp
using GlassScript.Language.Analysis;

var generator = new GraphVizCfgGenerator();
var dot = generator.Generate(ast);           // DOT string
var success = generator.GeneratePng(ast, "output.png");  // PNG file
```

### After (New API)
```csharp
using GlassScript.Language.Analysis;
using GlassScript.Visualization;

// DOT generation (core library)
var generator = new GraphVizCfgGenerator();
var dot = generator.Generate(ast);

// Image rendering (visualization library)
var renderer = new GraphVizRenderer();
var success = renderer.GeneratePng(ast, "output.png");   // PNG
renderer.GenerateSvg(ast, "output.svg");                 // SVG
renderer.GeneratePdf(ast, "output.pdf");                 // PDF
```

## Migration Guide

If you have code using the old `GeneratePng()` method:

1. Add a reference to `GlassScript.Visualization` project
2. Add `using GlassScript.Visualization;`
3. Replace:
   ```csharp
   var generator = new GraphVizCfgGenerator();
   generator.GeneratePng(ast, outputPath);
   ```
   With:
   ```csharp
   var renderer = new GraphVizRenderer();
   renderer.GeneratePng(ast, outputPath);
   ```

## Build Verification

To verify the refactoring:

```bash
# Build entire solution
dotnet build

# Build core library (should not restore GraphVizNet)
cd Src/GlassScript
dotnet build

# Build visualization library (should restore GraphVizNet)
cd ../GlassScript.Visualization
dotnet build

# Verify graphviz folder locations
# Should exist in:
#   - Src/GlassScript.Visualization/bin/Debug/net9.0/graphviz/
#   - Src/GlassScript.InteractiveConsole/bin/Debug/net9.0/graphviz/
#   - Src/GlassScript.Tests/bin/Debug/net9.0/graphviz/
# Should NOT exist in:
#   - Src/GlassScript/bin/Debug/net9.0/graphviz/
```

## Summary

This refactoring successfully:
- ? Removed GraphVizNet dependency from core library
- ? Created dedicated visualization project
- ? Updated all consumers to use new API
- ? Excluded native binaries from source control
- ? Maintained all existing functionality
- ? Improved project structure and maintainability
