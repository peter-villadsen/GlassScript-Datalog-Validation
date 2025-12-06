using System.Collections.Generic;

namespace GlassScript.Visitors.Analysis;

/// <summary>
/// Reachability Analysis - determines which code is reachable from entry points.
/// 
/// ## Algorithm
/// **Forward dataflow analysis** with simple propagation:
/// 1. Mark all entry points (method declarations) as reachable
/// 2. Propagate reachability along control flow edges:
///    - If node A is reachable and there's an edge A ? B, then B is reachable
/// 3. Repeat until no new nodes become reachable (fixed-point)
/// 
/// ## Complexity
/// - Time: O(|V| + |E|) where V = nodes, E = edges
/// - Space: O(|V|) for reachability flags
/// 
/// ## Example
/// ```
/// func f() {
///     x = 1;      // REACHABLE (from entry)
///     return;
///     y = 2;      // UNREACHABLE (after return)
/// }
/// ```
/// 
/// CFG:
/// ```
/// [MethodDecl] ? [x=1] ? [return]  (y=2 has no incoming edge)
/// ```
/// 
/// Result:
/// - Reachable: {MethodDecl, x=1, return}
/// - Unreachable: {y=2}
/// 
/// ## Usage
/// ```csharp
/// var analysis = new ReachabilityAnalysis();
/// analysis.Analyze(cfg);
/// var diagnostics = analysis.GetUnreachableCodeDiagnostics(cfg);
/// ```
/// </summary>
public class ReachabilityAnalysis
{
    /// <summary>
    /// Perform reachability analysis on the CFG.
    /// Updates the IsReachable flag on each node.
    /// </summary>
    public void Analyze(ControlFlowGraph cfg)
    {
        // Step 1: Initialize all nodes as unreachable
        foreach (var node in cfg.Nodes.Values)
        {
            node.IsReachable = false;
        }
        
        // Step 2: Mark entry points as reachable
        foreach (var entryId in cfg.EntryPoints)
        {
            cfg.Nodes[entryId].IsReachable = true;
        }
        
        // Step 3: Fixed-point iteration - propagate reachability
        // Continue until no new nodes become reachable
        bool changed;
        int iterations = 0;
        
        do
        {
            changed = false;
            iterations++;
            
            // For each edge: if source is reachable, mark target as reachable
            foreach (var edge in cfg.Edges)
            {
                var fromNode = cfg.Nodes[edge.From];
                var toNode = cfg.Nodes[edge.To];
                
                if (fromNode.IsReachable && !toNode.IsReachable)
                {
                    toNode.IsReachable = true;
                    changed = true;
                }
            }
        } while (changed);
        
        // Note: In practice, this converges very quickly (usually < 5 iterations)
        // Worst case: length of longest path from entry to any node
    }
    
    /// <summary>
    /// Generate diagnostics for unreachable code.
    /// </summary>
    public List<AnalysisDiagnostic> GetUnreachableCodeDiagnostics(ControlFlowGraph cfg)
    {
        var diagnostics = new List<AnalysisDiagnostic>();
        
        foreach (var node in cfg.Nodes.Values)
        {
            // Skip nodes that should not be reported as unreachable
            if (node.IsReachable) continue;
            if (node.Kind == "SourceDocument") continue;  // Root node
            if (node.Kind == "ParameterDeclaration") continue;  // Metadata
            
            // Report unreachable code
            diagnostics.Add(new AnalysisDiagnostic(
                DiagnosticSeverity.Warning,
                $"Unreachable code: {node.Kind}",
                node.Span)
            {
                AnalysisName = "Reachability"
            });
        }
        
        return diagnostics;
    }
}
