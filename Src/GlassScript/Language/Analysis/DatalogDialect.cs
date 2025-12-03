using System;
using System.Linq;

namespace GlassScript.Language.Analysis
{
    /// <summary>
    /// Specifies which Datalog engine/dialect to target.
    /// </summary>
    public enum DatalogDialect
    {
        /// <summary>
        /// Soufflé Datalog - default, most features.
        /// </summary>
        Souffle,
        
        /// <summary>
        /// Sharpalog - C# embedded Datalog.
        /// </summary>
        Sharpalog
    }
    
    /// <summary>
    /// Handles syntax differences between Datalog dialects.
    /// This is the ONLY place where dialect-specific syntax is defined.
    /// </summary>
    public static class DatalogSyntax
    {
        /// <summary>
        /// Generates a relation declaration based on dialect.
        /// </summary>
        public static string DeclareRelation(DatalogDialect dialect, string name, params (string name, string type)[] parameters)
        {
            switch (dialect)
            {
                case DatalogDialect.Souffle:
                    var paramList = string.Join(", ", Array.ConvertAll(parameters, p => $"{p.name}:{p.type}"));
                    return $".decl {name}({paramList})";
                    
                case DatalogDialect.Sharpalog:
                    // Sharpalog doesn't need explicit type declarations for derived relations
                    return $"// {name} relation (inferred)";
                    
                default:
                    throw new ArgumentException($"Unknown dialect: {dialect}");
            }
        }
        
        /// <summary>
        /// Generates an output declaration based on dialect.
        /// </summary>
        public static string DeclareOutput(DatalogDialect dialect, string relationName)
        {
            switch (dialect)
            {
                case DatalogDialect.Souffle:
                    return $".output {relationName}";
                    
                case DatalogDialect.Sharpalog:
                    // Sharpalog doesn't need explicit output declarations
                    return $"// Output: {relationName}";
                    
                default:
                    throw new ArgumentException($"Unknown dialect: {dialect}");
            }
        }
    }
}
