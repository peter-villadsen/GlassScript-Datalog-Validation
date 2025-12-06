using System;
using GraphViz.Rendering;
using GlassScript.Language.Analysis;
using GlassScript.Language.Syntax;

namespace GlassScript.Visualization
{
	/// <summary>
	/// Provides GraphViz rendering capabilities for GlassScript Control Flow Graphs.
	/// This class combines DOT generation from GraphVizCfgGenerator with image rendering from DotRenderer.
	/// </summary>
	public sealed class GraphVizRenderer
	{
		private readonly GraphVizCfgGenerator _generator;
		private readonly DotRenderer _renderer;

		public GraphVizRenderer()
		{
			_generator = new GraphVizCfgGenerator();
			_renderer = new DotRenderer();
		}

		/// <summary>
		/// Generates DOT format string for the CFG.
		/// </summary>
		public string GenerateDot(SourceDocument doc, bool includeSourceText = true)
		{
			return _generator.Generate(doc, includeSourceText);
		}

		/// <summary>
		/// Generates a PNG image file from the CFG.
		/// </summary>
		/// <param name="doc">The source document to visualize</param>
		/// <param name="outputPath">Path where the PNG file should be saved</param>
		/// <param name="includeSourceText">Whether to include source code snippets in nodes</param>
		/// <returns>True if successful, false otherwise</returns>
		public bool GeneratePng(SourceDocument doc, string outputPath, bool includeSourceText = true)
		{
			var dotContent = GenerateDot(doc, includeSourceText);
			return _renderer.RenderToPng(dotContent, outputPath);
		}

		/// <summary>
		/// Generates an SVG image file from the CFG.
		/// </summary>
		/// <param name="doc">The source document to visualize</param>
		/// <param name="outputPath">Path where the SVG file should be saved</param>
		/// <param name="includeSourceText">Whether to include source code snippets in nodes</param>
		/// <returns>True if successful, false otherwise</returns>
		public bool GenerateSvg(SourceDocument doc, string outputPath, bool includeSourceText = true)
		{
			var dotContent = GenerateDot(doc, includeSourceText);
			return _renderer.RenderToSvg(dotContent, outputPath);
		}

		/// <summary>
		/// Generates a PDF file from the CFG.
		/// </summary>
		public bool GeneratePdf(SourceDocument doc, string outputPath, bool includeSourceText = true)
		{
			var dotContent = GenerateDot(doc, includeSourceText);
			return _renderer.RenderToPdf(dotContent, outputPath);
		}
	}
}
