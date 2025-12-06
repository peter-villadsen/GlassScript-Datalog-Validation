using System;
using System.IO;
using GraphVizNet;

namespace GraphViz.Rendering
{
	/// <summary>
	/// Provides GraphViz rendering capabilities for DOT format strings.
	/// This is a generic, reusable renderer with no project-specific dependencies.
	/// </summary>
	public sealed class DotRenderer
	{
		/// <summary>
		/// Renders a DOT format string to a PNG image file.
		/// </summary>
		/// <param name="dotContent">The DOT format string to render</param>
		/// <param name="outputPath">Path where the PNG file should be saved</param>
		/// <returns>True if successful, false otherwise</returns>
		public bool RenderToPng(string dotContent, string outputPath)
		{
			return RenderToFormat(dotContent, outputPath, "png");
		}

		/// <summary>
		/// Renders a DOT format string to an SVG image file.
		/// </summary>
		/// <param name="dotContent">The DOT format string to render</param>
		/// <param name="outputPath">Path where the SVG file should be saved</param>
		/// <returns>True if successful, false otherwise</returns>
		public bool RenderToSvg(string dotContent, string outputPath)
		{
			return RenderToFormat(dotContent, outputPath, "svg");
		}

		/// <summary>
		/// Renders a DOT format string to a PDF file.
		/// </summary>
		/// <param name="dotContent">The DOT format string to render</param>
		/// <param name="outputPath">Path where the PDF file should be saved</param>
		/// <returns>True if successful, false otherwise</returns>
		public bool RenderToPdf(string dotContent, string outputPath)
		{
			return RenderToFormat(dotContent, outputPath, "pdf");
		}

		/// <summary>
		/// Renders a DOT format string to the specified format.
		/// </summary>
		/// <param name="dotContent">The DOT format string to render</param>
		/// <param name="outputPath">Path where the file should be saved</param>
		/// <param name="format">Output format (png, svg, pdf, etc.)</param>
		/// <returns>True if successful, false otherwise</returns>
		public bool RenderToFormat(string dotContent, string outputPath, string format)
		{
			try
			{
				var graphViz = new GraphVizNet.GraphViz();
				var image = graphViz.LayoutAndRenderDotGraph(dotContent, format);

				File.WriteAllBytes(outputPath, image);

				return true;
			}
			catch (Exception ex)
			{
				Console.Error.WriteLine($"Error rendering to {format}: {ex.Message}");
				Console.Error.WriteLine($"Stack trace: {ex.StackTrace}");
				return false;
			}
		}

		/// <summary>
		/// Renders a DOT format string to a byte array.
		/// </summary>
		/// <param name="dotContent">The DOT format string to render</param>
		/// <param name="format">Output format (png, svg, pdf, etc.)</param>
		/// <returns>Byte array of the rendered image, or null on error</returns>
		public byte[]? RenderToBytes(string dotContent, string format)
		{
			try
			{
				var graphViz = new GraphVizNet.GraphViz();
				return graphViz.LayoutAndRenderDotGraph(dotContent, format);
			}
			catch (Exception ex)
			{
				Console.Error.WriteLine($"Error rendering to {format}: {ex.Message}");
				return null;
			}
		}
	}
}
