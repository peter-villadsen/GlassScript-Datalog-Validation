using System.Collections.Generic;
using System.Linq;

namespace GlassScript.Visitors.Analysis;

/// <summary>
/// Dead Store Detection - finds assignments whose values are never used.
/// 
/// ## Three Types of Dead Stores
/// 
/// ### 1. Dead Store (Not Live After)
/// Assignment where the variable is not live immediately after the assignment.
/// 
/// Example:
/// ```
/// x = 1;      // DEAD: x not live after
/// if (c) {
///     x = 2;  // Always assigns before any use
/// } else {
///     x = 3;  // Always assigns before any use
/// }
/// return x;
/// ```
/// 
/// ### 2. Redundant Assignment (Never Reaches Use)
/// Assignment that is always overwritten before being used.
/// 
/// Example:
/// ```
/// x = 1;      // REDUNDANT: always killed before use
/// x = 2;      // Always executes before x is used
/// return x;
/// ```
/// 
/// ### 3. Unconsumed Assignment (Never Used)
/// Variable is assigned but NEVER read anywhere in the program.
/// 
/// Example:
/// ```
/// x = 1;      // UNCONSUMED: x never read
/// return 0;
/// ```
/// 
/// ## Relationships
/// - **Unconsumed** ? **Redundant** ? **Dead Store**
/// - Most severe: Unconsumed (variable is useless)
/// - Least severe: Dead Store (value not needed, but variable may be used later)
/// 
/// ## Implementation Strategy
/// 
/// Uses results from previous analyses:
/// - **LiveVariableAnalysis**: Detect dead stores (LiveOut test)
/// - **ReachingDefinitionsAnalysis**: Detect redundant assignments (reaches-use test)
/// - **Global scan**: Detect unconsumed assignments (never-used test)
/// 
/// ## Usage
/// ```csharp
/// var detector = new DeadStoreDetector();
/// 
/// var deadStores = detector.DetectDeadStores(cfg);
/// var redundant = detector.DetectRedundantAssignments(cfg);
/// var unconsumed = detector.DetectUnconsumedAssignments(cfg);
/// ```
/// </summary>
public class DeadStoreDetector
{
    /// <summary>
    /// Detect dead stores: assignments where the variable is not live after.
    /// 
    /// Requires: LiveVariableAnalysis must be run first.
    /// 
    /// Algorithm:
    /// For each node that defines a variable v:
    ///   If v ? LiveOut(node):
    ///     ? Dead store (value is never used)
    /// </summary>
    public List<AnalysisDiagnostic> DetectDeadStores(ControlFlowGraph cfg)
    {
        var diagnostics = new List<AnalysisDiagnostic>();
        
        foreach (var node in cfg.Nodes.Values)
        {
            // Only check reachable code
            if (!node.IsReachable) continue;
            
            foreach (var defVar in node.DefsHere)
            {
                // Skip parameters (they're inputs, not dead stores)
                if (node.Kind == "Parameter" || node.Kind == "ParameterDeclaration")
                    continue;
                
                // Check if variable is live after the definition
                if (!node.LiveOutVars.Contains(defVar))
                {
                    diagnostics.Add(new AnalysisDiagnostic(
                        DiagnosticSeverity.Warning,
                        $"Dead store: assignment to '{defVar}' is never used",
                        node.Span)
                    {
                        AnalysisName = "DeadStore"
                    });
                }
            }
        }
        
        return diagnostics;
    }
    
    /// <summary>
    /// Detect redundant assignments: assignments that are always overwritten before use.
    /// 
    /// Requires: ReachingDefinitionsAnalysis must be run first.
    /// 
    /// Algorithm:
    /// For each node that defines a variable v:
    ///   If there is NO use-node where (v, node) ? ReachingDefsIn(use-node):
    ///     ? Redundant (definition never reaches any use)
    /// </summary>
    public List<AnalysisDiagnostic> DetectRedundantAssignments(ControlFlowGraph cfg)
    {
        var diagnostics = new List<AnalysisDiagnostic>();
        
        foreach (var node in cfg.Nodes.Values)
        {
            if (!node.IsReachable) continue;
            
            foreach (var defVar in node.DefsHere)
            {
                if (node.Kind == "Parameter" || node.Kind == "ParameterDeclaration")
                    continue;
                
                // Check if this definition reaches any use
                bool reachesUse = false;
                
                foreach (var otherNode in cfg.Nodes.Values)
                {
                    // Is defVar used at otherNode?
                    if (otherNode.UsesHere.Contains(defVar))
                    {
                        // Does our definition reach this use?
                        if (otherNode.ReachingDefsIn.Contains((defVar, node.Id)))
                        {
                            reachesUse = true;
                            break;
                        }
                    }
                }
                
                if (!reachesUse)
                {
                    diagnostics.Add(new AnalysisDiagnostic(
                        DiagnosticSeverity.Warning,
                        $"Redundant assignment: '{defVar}' is always overwritten before use",
                        node.Span)
                    {
                        AnalysisName = "RedundantAssignment"
                    });
                }
            }
        }
        
        return diagnostics;
    }
    
    /// <summary>
    /// Detect unconsumed assignments: variables that are never used anywhere.
    /// 
    /// This is the most severe form of dead store - the variable is completely useless.
    /// 
    /// Algorithm:
    /// 1. Collect all variables that are ever used (global scan)
    /// 2. For each definition:
    ///    If the variable is never used anywhere:
    ///      ? Unconsumed assignment
    /// </summary>
    public List<AnalysisDiagnostic> DetectUnconsumedAssignments(ControlFlowGraph cfg)
    {
        var diagnostics = new List<AnalysisDiagnostic>();
        
        // Step 1: Collect all variables that are ever used
        var usedVars = new HashSet<string>();
        foreach (var node in cfg.Nodes.Values)
        {
            usedVars.UnionWith(node.UsesHere);
        }
        
        // Step 2: Find definitions of variables that are never used
        foreach (var node in cfg.Nodes.Values)
        {
            if (!node.IsReachable) continue;
            
            foreach (var defVar in node.DefsHere)
            {
                if (node.Kind == "Parameter" || node.Kind == "ParameterDeclaration")
                    continue;
                
                // Is this variable NEVER used anywhere?
                if (!usedVars.Contains(defVar))
                {
                    diagnostics.Add(new AnalysisDiagnostic(
                        DiagnosticSeverity.Warning,
                        $"Unconsumed assignment: variable '{defVar}' is never used",
                        node.Span)
                    {
                        AnalysisName = "UnconsumedAssignment"
                    });
                }
            }
        }
        
        return diagnostics;
    }
    
    /// <summary>
    /// Get all dead store diagnostics (combines all three types).
    /// 
    /// Note: This may report the same assignment multiple times with different
    /// diagnostic types. You may want to filter to show only the most severe.
    /// </summary>
    public List<AnalysisDiagnostic> DetectAllDeadStores(ControlFlowGraph cfg)
    {
        var all = new List<AnalysisDiagnostic>();
        
        all.AddRange(DetectUnconsumedAssignments(cfg));  // Most severe
        all.AddRange(DetectRedundantAssignments(cfg));
        all.AddRange(DetectDeadStores(cfg));            // Least severe
        
        // Remove duplicates (same location reported by multiple analyses)
        // Keep the most severe diagnosis for each location
        var byLocation = all.GroupBy(d => (d.Span.Start.Line, d.Span.Start.Column))
            .Select(g => g.First())  // Take first (most severe due to order above)
            .ToList();
        
        return byLocation;
    }
}
