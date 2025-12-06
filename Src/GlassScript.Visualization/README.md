# GlassScript.Visualization

This project provides GraphViz-based visualization capabilities for GlassScript Control Flow Graphs (CFGs).

## Purpose

The `GlassScript.Visualization` project separates the visualization rendering concerns from the core `GlassScript` library. This allows the core language library to remain dependency-free while providing optional visualization features to consumers.

## Architecture

- **Core Library (`GlassScript`)**: Generates DOT format strings via `GraphVizCfgGenerator`
- **Visualization Library (`GlassScript.Visualization`)**: Renders DOT to image formats (PNG, SVG, PDF) via `GraphVizRenderer`

## Dependencies

- **GlassScript**: Core language library
- **GraphVizNet**: Provides GraphViz rendering without requiring a system GraphViz installation

## Usage

```csharp
using GlassScript.Visualization;
using GlassScript.Language.Syntax;

// Parse your GlassScript source
SourceDocument ast = /* ... */;

// Create a renderer
var renderer = new GraphVizRenderer();

// Generate DOT format
string dotContent = renderer.GenerateDot(ast, includeSourceText: true);

// Generate PNG image
bool success = renderer.GeneratePng(ast, "output.png");

// Or SVG
renderer.GenerateSvg(ast, "output.svg");

// Or PDF
renderer.GeneratePdf(ast, "output.pdf");
```

## Native Dependencies

The `GraphVizNet` package includes native GraphViz binaries that are copied to the output directory during build. These files are in a `graphviz` folder and should **not** be checked into source control.

### .gitignore Entry

Add the following to your `.gitignore`:
```
**/graphviz/
```

## Projects Using This Library

- `GlassScript.InteractiveConsole`: Command-line compiler that generates CFG visualizations
- `GlassScript.Tests`: Unit tests that verify CFG generation correctness

## License

Same as the main GlassScript project.
