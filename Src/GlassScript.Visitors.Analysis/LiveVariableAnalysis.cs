using System.Collections.Generic;

namespace GlassScript.Visitors.Analysis;

/// <summary>
/// Live Variable Analysis - determines which variables are "live" (may be used later) at each program point.
/// 
/// ## Purpose
/// A variable `v` is **live** at point `n` if:
/// - Its current value may be used along some path from `n`
/// - Before being redefined
/// 
/// This answers: "Do I need to keep this variable's value?"
/// 
/// ## Algorithm
/// **Backward dataflow analysis** (flows from uses back to defs):
/// 
/// For each node `n`:
/// - **Use(n)**: Variables used (read) at `n`
/// - **Def(n)**: Variables defined (written) at `n`
/// - **LiveIn(n)**: Variables live at the entry of `n`
/// - **LiveOut(n)**: Variables live at the exit of `n`
/// 
/// Dataflow equations (note: BACKWARD flow):
/// ```
/// LiveOut(n) = Union of LiveIn(s) for all successors s
/// LiveIn(n) = Use(n) ? (LiveOut(n) - Def(n))
/// ```
/// 
/// Meet operator: **Union** (a variable is live if used on ANY future path)
/// 
/// ## Example
/// ```
/// func f() {
///     x = 1;      // Is x live here? ? No (overwritten before use)
///     if (c) {
///         x = 2;  // Is x live here? ? Yes (used in return)
///     } else {
///         x = 3;  // Is x live here? ? Yes (used in return)
///     }
///     return x;   // x is used here
/// }
/// ```
/// 
/// Analysis (working BACKWARD from return):
/// ```
/// At "return x":
///   LiveIn = {x}    (x is used here)
///   
/// At "x = 3":
///   LiveOut = {x}   (from successor: return)
///   LiveIn = {}     (x is defined, not used here)
///   
/// At "x = 2":
///   LiveOut = {x}   (from successor: return)
///   LiveIn = {}     (x is defined, not used here)
///   
/// At "x = 1":
///   LiveOut = {}    (both successors define x before using)
///   LiveIn = {}     (x is defined, not live after)
///   
///   ? DEAD STORE! The value "1" is never used.
/// ```
/// 
/// ## Why Backward?
/// We work backward because liveness depends on **future** uses.
/// - To know if a variable is live at point A, we need to know if it's used after A.
/// - This is opposite of reaching definitions (which works forward from defs to uses).
/// 
/// ## Usage
/// ```csharp
/// var analysis = new LiveVariableAnalysis();
/// analysis.Analyze(cfg);
/// 
/// // Check if a variable is live after a definition
/// var node = cfg.Nodes["..."];
/// if (!node.LiveOutVars.Contains("x"))
/// {
///     // x is not live after this node ? dead store!
/// }
/// ```
/// </summary>
public class LiveVariableAnalysis
{
    /// <summary>
    /// Perform live variable analysis on the CFG.
    /// Updates LiveInVars and LiveOutVars on each node.
    /// 
    /// Note: This is a BACKWARD analysis, but we can implement it
    /// with forward iteration over nodes (just using successors instead of predecessors).
    /// </summary>
    public void Analyze(ControlFlowGraph cfg)
    {
        // Step 1: Initialize all nodes with empty live variable sets
        foreach (var node in cfg.Nodes.Values)
        {
            node.LiveInVars.Clear();
            node.LiveOutVars.Clear();
        }
        
        // Step 2: Fixed-point iteration
        // Continue until Live sets stop changing
        bool changed;
        int iterations = 0;
        
        do
        {
            changed = false;
            iterations++;
            
            foreach (var node in cfg.Nodes.Values)
            {
                // Compute LiveOut = Union of all successors' LiveIn
                // (A variable is live after n if it's live before any successor)
                var newOut = new HashSet<string>();
                
                foreach (var succ in node.Successors)
                {
                    newOut.UnionWith(succ.LiveInVars);
                }
                
                // Check if LiveOut changed
                if (!newOut.SetEquals(node.LiveOutVars))
                {
                    node.LiveOutVars = newOut;
                    changed = true;
                }
                
                // Compute LiveIn = Use ? (LiveOut - Def)
                // A variable is live before n if:
                // - It's used at n (Use), OR
                // - It's live after n AND not defined at n (LiveOut - Def)
                var newIn = new HashSet<string>(node.UsesHere);
                
                foreach (var liveVar in node.LiveOutVars)
                {
                    // If the variable is not defined at this node, it must be live in
                    if (!node.DefsHere.Contains(liveVar))
                    {
                        newIn.Add(liveVar);
                    }
                }
                
                // Check if LiveIn changed
                if (!newIn.SetEquals(node.LiveInVars))
                {
                    node.LiveInVars = newIn;
                    changed = true;
                }
            }
        } while (changed);
        
        // Typical convergence: 3-10 iterations
        // The number of iterations is bounded by the depth of the CFG
    }
}
