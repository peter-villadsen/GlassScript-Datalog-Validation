# GraphViz.Rendering

A generic, reusable .NET library for rendering GraphViz DOT format strings to various image formats (PNG, SVG, PDF).

## Purpose

This library provides a simple, dependency-free (except GraphVizNet) wrapper around GraphViz rendering. It is **not** tied to any specific project or domain - it simply takes DOT format strings and produces images.

## Why This Library Exists

This library was extracted from `GlassScript.Visualization` to solve a circular dependency problem:
- Projects that depend on `GlassScript` couldn't use `GlassScript.Visualization` (which depends on `GlassScript`)
- Any project can now use `GraphViz.Rendering` to render DOT strings without circular dependencies

## Dependencies

- **GraphVizNet**: Provides GraphViz rendering without requiring a system GraphViz installation
- **No other dependencies**: This is a standalone library

## Usage

### Basic Rendering

```csharp
using GraphViz.Rendering;

// Create your DOT content (from any source)
string dotContent = @"
digraph MyGraph {
    A -> B;
    B -> C;
    C -> A;
}
";

// Render to PNG
var renderer = new DotRenderer();
bool success = renderer.RenderToPng(dotContent, "output.png");

// Or SVG
renderer.RenderToSvg(dotContent, "output.svg");

// Or PDF
renderer.RenderToPdf(dotContent, "output.pdf");

// Or get bytes directly
byte[] pngBytes = renderer.RenderToBytes(dotContent, "png");
```

### Integration with GlassScript

```csharp
using GlassScript.Language.Analysis;
using GraphViz.Rendering;

// Generate DOT from GlassScript AST
var generator = new GraphVizCfgGenerator();
string dotContent = generator.Generate(sourceDocument);

// Render to image
var renderer = new DotRenderer();
renderer.RenderToPng(dotContent, "cfg.png");
```

### Custom DOT Generation

```csharp
using GraphViz.Rendering;

// Generate DOT from your own data structures
public string GenerateMyGraphDot(MyDataStructure data)
{
    var sb = new StringBuilder();
    sb.AppendLine("digraph MyCustomGraph {");
    sb.AppendLine("  node [shape=box];");
    
    foreach (var node in data.Nodes)
    {
        sb.AppendLine($"  {node.Id} [label=\"{node.Label}\"];");
    }
    
    foreach (var edge in data.Edges)
    {
        sb.AppendLine($"  {edge.From} -> {edge.To};");
    }
    
    sb.AppendLine("}");
    return sb.ToString();
}

// Render it
var renderer = new DotRenderer();
var dotContent = GenerateMyGraphDot(myData);
renderer.RenderToPng(dotContent, "my-graph.png");
```

## API Reference

### `DotRenderer` Class

#### Methods

- **`bool RenderToPng(string dotContent, string outputPath)`**
  - Renders DOT to PNG file
  - Returns true on success

- **`bool RenderToSvg(string dotContent, string outputPath)`**
  - Renders DOT to SVG file
  - Returns true on success

- **`bool RenderToPdf(string dotContent, string outputPath)`**
  - Renders DOT to PDF file
  - Returns true on success

- **`bool RenderToFormat(string dotContent, string outputPath, string format)`**
  - Renders DOT to any supported GraphViz format
  - Supported formats: png, svg, pdf, ps, etc.
  - Returns true on success

- **`byte[]? RenderToBytes(string dotContent, string format)`**
  - Renders DOT to byte array
  - Returns null on error
  - Useful for in-memory processing or streaming

## Error Handling

All methods return `bool` for success/failure. Errors are written to `Console.Error` with details:
- Error message
- Stack trace (for debugging)

```csharp
if (!renderer.RenderToPng(dotContent, "output.png"))
{
    Console.WriteLine("Failed to render - check Console.Error for details");
}
```

## Native Dependencies

The `GraphVizNet` package includes native GraphViz binaries that are copied to the output directory during build. These files are in a `graphviz` folder and should **not** be checked into source control.

### .gitignore Entry

```
**/graphviz/
```

## Projects Using This Library

- **GlassScript**: Core language library (can now render any DOT content)
- **GlassScript.Visualization**: Combines GlassScript DOT generation with rendering
- **GlassScript.InteractiveConsole**: CLI tool for compiling and visualizing GlassScript
- **GlassScript.Tests**: Unit tests for CFG generation and visualization

## License

Same as the main GlassScript project.
