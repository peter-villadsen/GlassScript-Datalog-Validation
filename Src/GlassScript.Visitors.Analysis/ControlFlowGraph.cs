using System;
using System.Collections.Generic;
using GlassScript.Language;

namespace GlassScript.Visitors.Analysis;

/// <summary>
/// Represents the Control Flow Graph (CFG) of a program.
/// 
/// The CFG is a directed graph where:
/// - Nodes represent program points (statements, expressions, declarations)
/// - Edges represent possible control flow between nodes
/// 
/// The CFG is the foundation for dataflow analysis. It explicitly represents
/// how control flows through the program, enabling us to track:
/// - Which code is reachable
/// - Which definitions reach which uses
/// - Which variables are live at each point
/// - And many other flow-sensitive properties
/// 
/// Example CFG for "if (c) { x = 1; } else { x = 2; } return x;":
/// 
///     [IfStatement]
///          |
///     [Condition: c]
///       /        \
///   [Then]      [Else]
///      |          |
///   [x = 1]    [x = 2]
///       \        /
///     [return x]
/// 
/// Construction:
/// 1. Create CFG nodes for each AST node
/// 2. Add edges based on control flow:
///    - Sequential: statement S1 flows to next statement S2
///    - Conditional: predicate flows to both then/else branches
///    - Loops: body flows back to condition
/// 3. Track def/use information at each node
/// 
/// Usage:
///   var builder = new CfgBuilder();
///   var cfg = builder.BuildCfg(ast);
///   // Now run analyses on the CFG
/// </summary>
public class ControlFlowGraph
{
    /// <summary>
    /// All nodes in the CFG, indexed by unique node ID.
    /// </summary>
    public Dictionary<string, CfgNode> Nodes { get; } = new();
    
    /// <summary>
    /// All edges in the CFG (control flow transitions).
    /// </summary>
    public List<CfgEdge> Edges { get; } = new();
    
    /// <summary>
    /// Entry points into the CFG (method declarations, constructors, top-level code).
    /// These are the roots of dataflow analysis.
    /// </summary>
    public HashSet<string> EntryPoints { get; } = new();
    
    /// <summary>
    /// Add a node to the CFG.
    /// </summary>
    /// <param name="id">Unique identifier for this node</param>
    /// <param name="kind">Kind of syntax node (e.g., "IfStatement", "Assignment")</param>
    /// <param name="span">Source location of this node</param>
    public void AddNode(string id, string kind, SourceSpan span)
    {
        Nodes[id] = new CfgNode(id, kind, span);
    }
    
    /// <summary>
    /// Add a control flow edge from one node to another.
    /// This also updates the Successors/Predecessors lists in the nodes.
    /// </summary>
    /// <param name="from">Source node ID</param>
    /// <param name="to">Target node ID</param>
    public void AddEdge(string from, string to)
    {
        if (!Nodes.ContainsKey(from))
            throw new ArgumentException($"Node '{from}' does not exist in CFG", nameof(from));
        
        if (!Nodes.ContainsKey(to))
            throw new ArgumentException($"Node '{to}' does not exist in CFG", nameof(to));
        
        Edges.Add(new CfgEdge(from, to));
        Nodes[from].Successors.Add(Nodes[to]);
        Nodes[to].Predecessors.Add(Nodes[from]);
    }
    
    /// <summary>
    /// Get a summary of the CFG for debugging/visualization.
    /// </summary>
    public string GetSummary()
    {
        return $"CFG: {Nodes.Count} nodes, {Edges.Count} edges, {EntryPoints.Count} entry points";
    }
}

/// <summary>
/// Represents a single node in the Control Flow Graph.
/// 
/// Each node corresponds to a program point (statement, expression, declaration)
/// and contains:
/// - Structural information (kind, location)
/// - Control flow edges (predecessors, successors)
/// - Def/Use information (which variables are defined/used here)
/// - Analysis results (reachability, liveness, reaching definitions)
/// 
/// Design Note:
/// We store analysis results directly in the node to avoid separate maps.
/// This is a common pattern in production compilers (e.g., LLVM, Roslyn).
/// </summary>
public class CfgNode
{
    /// <summary>
    /// Unique identifier for this node (e.g., "n42").
    /// </summary>
    public string Id { get; }
    
    /// <summary>
    /// Kind of AST node (e.g., "IfStatement", "BinaryExpression", "MethodDeclaration").
    /// </summary>
    public string Kind { get; }
    
    /// <summary>
    /// Source location (line/column) of this node.
    /// Used for diagnostic reporting.
    /// </summary>
    public SourceSpan Span { get; }
    
    // ========================================
    // Control Flow Graph Structure
    // ========================================
    
    /// <summary>
    /// Nodes that can flow to this node (control flow predecessors).
    /// </summary>
    public List<CfgNode> Predecessors { get; } = new();
    
    /// <summary>
    /// Nodes this node can flow to (control flow successors).
    /// </summary>
    public List<CfgNode> Successors { get; } = new();
    
    // ========================================
    // Def/Use Information (from CFG construction)
    // ========================================
    
    /// <summary>
    /// Variables defined (assigned) at this node.
    /// Example: for "x = 1", DefsHere = {"x"}
    /// </summary>
    public HashSet<string> DefsHere { get; } = new();
    
    /// <summary>
    /// Variables used (read) at this node.
    /// Example: for "y = x + 1", UsesHere = {"x"}
    /// </summary>
    public HashSet<string> UsesHere { get; } = new();
    
    /// <summary>
    /// True if this node is a return statement.
    /// </summary>
    public bool IsReturn { get; set; }
    
    /// <summary>
    /// True if this node is an entry point (method declaration, etc.).
    /// </summary>
    public bool IsEntryPoint { get; set; }
    
    // ========================================
    // Analysis Results (computed by analyses)
    // ========================================
    
    /// <summary>
    /// Reaching Definitions IN:
    /// Set of (variable, definition-node) pairs that reach the entry of this node.
    /// 
    /// Computed by ReachingDefinitionsAnalysis (forward dataflow).
    /// 
    /// Example: If we have:
    ///   x = 1;  // node n1
    ///   y = 2;  // node n2
    ///   z = x + y;  // node n3
    /// 
    /// Then ReachingDefsIn[n3] = {(x, n1), (y, n2)}
    /// </summary>
    public HashSet<(string var, string defNode)> ReachingDefsIn { get; set; } = new();
    
    /// <summary>
    /// Reaching Definitions OUT:
    /// Set of (variable, definition-node) pairs that reach the exit of this node.
    /// 
    /// Computed by: OUT = (IN - kill) ? gen
    /// Where:
    /// - kill = definitions of variables defined at this node
    /// - gen = new definitions created at this node
    /// </summary>
    public HashSet<(string var, string defNode)> ReachingDefsOut { get; set; } = new();
    
    /// <summary>
    /// Live Variables IN:
    /// Set of variables that are live (may be used later) at the entry of this node.
    /// 
    /// Computed by LiveVariableAnalysis (backward dataflow).
    /// 
    /// A variable is "live" if its current value may be used before being redefined.
    /// </summary>
    public HashSet<string> LiveInVars { get; set; } = new();
    
    /// <summary>
    /// Live Variables OUT:
    /// Set of variables that are live at the exit of this node.
    /// 
    /// Computed by: OUT = Union of successors' IN sets
    /// </summary>
    public HashSet<string> LiveOutVars { get; set; } = new();
    
    /// <summary>
    /// Reachability:
    /// True if this node is reachable from an entry point.
    /// 
    /// Computed by ReachabilityAnalysis (forward propagation).
    /// </summary>
    public bool IsReachable { get; set; }
    
    public CfgNode(string id, string kind, SourceSpan span)
    {
        Id = id;
        Kind = kind;
        Span = span;
    }
    
    public override string ToString()
    {
        return $"{Id} ({Kind}) at {Span}";
    }
}

/// <summary>
/// Represents a control flow edge in the CFG.
/// 
/// An edge from A to B means: "control can flow from A to B".
/// 
/// Examples:
/// - Sequential: "x = 1;" ? "y = 2;" (statement to next statement)
/// - Conditional: "if (c)" ? "then-block" and "if (c)" ? "else-block"
/// - Loop: "while-body" ? "while-condition" (back edge)
/// </summary>
public record CfgEdge(string From, string To)
{
    public override string ToString() => $"{From} ? {To}";
}
