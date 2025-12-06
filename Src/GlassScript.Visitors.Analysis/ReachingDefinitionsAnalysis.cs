using System.Collections.Generic;

namespace GlassScript.Visitors.Analysis;

/// <summary>
/// Reaching Definitions Analysis - determines which variable definitions reach which program points.
/// 
/// ## Purpose
/// A definition of variable `v` at node `d` "reaches" a node `n` if:
/// - There's a path from `d` to `n`
/// - The definition is not "killed" (overwritten) along that path
/// 
/// This is used to answer: "What values could variable `v` have at point `n`?"
/// 
/// ## Algorithm
/// **Forward dataflow analysis** with Gen/Kill sets:
/// 
/// For each node `n`:
/// - **Gen(n)**: Definitions generated at `n` (variables assigned)
/// - **Kill(n)**: Definitions killed at `n` (previous defs of same variable)
/// - **In(n)**: Definitions reaching the entry of `n`
/// - **Out(n)**: Definitions reaching the exit of `n`
/// 
/// Dataflow equations:
/// ```
/// In(n) = Union of Out(p) for all predecessors p
/// Out(n) = (In(n) - Kill(n)) ? Gen(n)
/// ```
/// 
/// Meet operator: **Union** (a definition reaches if it comes from ANY path)
/// 
/// ## Example
/// ```
/// func f() {
///     x = 1;      // d1: defines x
///     y = 2;      // d2: defines y
///     if (c) {
///         x = 3;  // d3: defines x (kills d1)
///     }
///     z = x + y;  // Which defs of x and y reach here?
/// }
/// ```
/// 
/// Analysis:
/// ```
/// At "z = x + y":
///   In = {(x, d1), (x, d3), (y, d2)}
///   
///   Explanation:
///   - (y, d2) reaches: only one def of y, no killing
///   - (x, d1) reaches: from path that skips the if-statement
///   - (x, d3) reaches: from path through the then-branch
/// ```
/// 
/// Note: x has **two possible values** at this point!
/// This is why we track all reaching definitions.
/// 
/// ## Usage
/// ```csharp
/// var analysis = new ReachingDefinitionsAnalysis();
/// analysis.Analyze(cfg);
/// 
/// // Check what definitions reach a use
/// var node = cfg.Nodes["..."];
/// var reachingDefs = node.ReachingDefsIn;
/// foreach (var (var, defNode) in reachingDefs)
/// {
///     Console.WriteLine($"{var} defined at {defNode} reaches this point");
/// }
/// ```
/// </summary>
public class ReachingDefinitionsAnalysis
{
    /// <summary>
    /// Perform reaching definitions analysis on the CFG.
    /// Updates ReachingDefsIn and ReachingDefsOut on each node.
    /// </summary>
    public void Analyze(ControlFlowGraph cfg)
    {
        // Step 1: Initialize all nodes with empty reaching definitions
        foreach (var node in cfg.Nodes.Values)
        {
            node.ReachingDefsIn.Clear();
            node.ReachingDefsOut.Clear();
        }
        
        // Step 2: Initialize entry points
        // Parameters are "defined" at the entry of their method
        foreach (var node in cfg.Nodes.Values)
        {
            if (node.IsEntryPoint)
            {
                // Add parameter definitions to OUT set
                foreach (var def in node.DefsHere)
                {
                    node.ReachingDefsOut.Add((def, node.Id));
                }
            }
        }
        
        // Step 3: Fixed-point iteration
        // Continue until In/Out sets stop changing
        bool changed;
        int iterations = 0;
        
        do
        {
            changed = false;
            iterations++;
            
            foreach (var node in cfg.Nodes.Values)
            {
                // Compute ReachingDefsIn = Union of all predecessors' ReachingDefsOut
                var newIn = new HashSet<(string var, string defNode)>();
                
                foreach (var pred in node.Predecessors)
                {
                    newIn.UnionWith(pred.ReachingDefsOut);
                }
                
                // Check if In changed
                if (!newIn.SetEquals(node.ReachingDefsIn))
                {
                    node.ReachingDefsIn = newIn;
                    changed = true;
                }
                
                // Compute ReachingDefsOut = (ReachingDefsIn - Kill) ? Gen
                var newOut = new HashSet<(string var, string defNode)>(node.ReachingDefsIn);
                
                // Kill: Remove all definitions of variables defined at this node
                // If this node defines x, it kills all previous definitions of x
                foreach (var defVar in node.DefsHere)
                {
                    newOut.RemoveWhere(rd => rd.var == defVar);
                }
                
                // Gen: Add new definitions created at this node
                foreach (var defVar in node.DefsHere)
                {
                    newOut.Add((defVar, node.Id));
                }
                
                // Check if Out changed
                if (!newOut.SetEquals(node.ReachingDefsOut))
                {
                    node.ReachingDefsOut = newOut;
                    changed = true;
                }
            }
        } while (changed);
        
        // Typical convergence: 3-10 iterations for most programs
        // Worst case: O(|Nodes| * |Defs|) iterations, but rare in practice
    }
}
