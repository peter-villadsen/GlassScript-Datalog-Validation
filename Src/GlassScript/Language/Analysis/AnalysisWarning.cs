using System;

namespace GlassScript.Language.Analysis
{
    /// <summary>
    /// Represents a warning from static analysis with source location information.
    /// </summary>
    public class AnalysisWarning
    {
        public string RelationType { get; set; } = string.Empty;
        public int Line { get; set; }
        public int Column { get; set; }
        public string[] Data { get; set; } = Array.Empty<string>();
        
        public AnalysisWarning()
        {
        }
        
        public AnalysisWarning(string relationType, int line, int column, string[] data)
        {
            RelationType = relationType;
            Line = line;
            Column = column;
            Data = data;
        }
    }
}
