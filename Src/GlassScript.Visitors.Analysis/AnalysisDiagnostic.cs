using GlassScript.Language;

namespace GlassScript.Visitors.Analysis;

/// <summary>
/// Diagnostic message from analysis.
/// Represents a warning or error found by static analysis.
/// </summary>
public class AnalysisDiagnostic
{
    /// <summary>
    /// Severity level of the diagnostic.
    /// </summary>
    public DiagnosticSeverity Severity { get; }
    
    /// <summary>
    /// Human-readable message describing the issue.
    /// </summary>
    public string Message { get; }
    
    /// <summary>
    /// Source location where the issue occurs.
    /// </summary>
    public SourceSpan Span { get; }
    
    /// <summary>
    /// Optional: Name of the analysis that produced this diagnostic.
    /// </summary>
    public string? AnalysisName { get; set; }
    
    public AnalysisDiagnostic(DiagnosticSeverity severity, string message, SourceSpan span)
    {
        Severity = severity;
        Message = message;
        Span = span;
    }
    
    public override string ToString()
    {
        var severityStr = Severity switch
        {
            DiagnosticSeverity.Error => "ERROR",
            DiagnosticSeverity.Warning => "WARNING",
            DiagnosticSeverity.Info => "INFO",
            _ => "UNKNOWN"
        };
        
        return $"[{severityStr}] {Message} at {Span}";
    }
}

/// <summary>
/// Severity of a diagnostic message.
/// </summary>
public enum DiagnosticSeverity
{
    /// <summary>
    /// Informational message (FYI).
    /// </summary>
    Info,
    
    /// <summary>
    /// Warning: potential issue, but code is valid.
    /// </summary>
    Warning,
    
    /// <summary>
    /// Error: definite problem, code is invalid.
    /// </summary>
    Error
}
