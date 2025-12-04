using System;
using System.Linq;
using Sharplog;

namespace GlassScript.Language.Analysis
{
    /// <summary>
    /// Sharpalog engine implementation - now fully functional!
    /// Sharpalog provides in-process Datalog execution without external dependencies.
    /// </summary>
    public class SharpalogEngine : IDatalogEngine
    {
        public DatalogDialect Dialect => DatalogDialect.Sharpalog;
        
        public DatalogResults Execute(string program)
        {
            if (!IsAvailable())
            {
                throw new InvalidOperationException(
                    "Sharpalog is not available. This should not happen as it's now included in the project.");
            }
            
            var universe = new Universe();
            var results = new DatalogResults();
            
            try
            {
                // Execute the Datalog program
                universe.ExecuteAll(program);
                
                // Extract results from the universe
                // Note: Sharpalog stores facts in the EDB (extensional database)
                // We need to query for our output relations
                
                // Get all facts from the universe
                var allFacts = universe.Edb.All;
                
                foreach (var fact in allFacts)
                {
                    // Extract relation name and arguments
                    var relationName = fact.Predicate;
                    var args = fact.Terms.Select(t => t.ToString()).ToArray();
                    
                    results.AddTuple(relationName, args);
                }
                
                return results;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"Sharpalog execution failed: {ex.Message}", ex);
            }
        }
        
        public bool IsAvailable()
        {
            // Sharpalog is now directly referenced, so it's always available
            return true;
        }
        
        public string GetInstallationInstructions()
        {
            return @"Sharpalog Integration:

? Sharpalog is NOW INTEGRATED into GlassScript!

The Sharpalog library has been cloned from GitHub and added as a project reference.
No additional installation is required.

Features:
- Pure C# implementation (no external binaries)
- In-process execution (fast startup)
- Cross-platform (.NET 9.0)
- No type annotations required

Usage:
  var engine = new SharpalogEngine();
  var runner = new DatalogAnalysisRunner(DatalogDialect.Sharpalog);
  var program = runner.GenerateCompleteProgram(ast);
  var results = engine.Execute(program);

Note: Sharpalog has different performance characteristics than Soufflé.
For large-scale analysis, Soufflé may still be preferable.";
        }
    }
}
