# Implementing Datalog-Style Analysis in a Traditional Visitor Framework

## Question

All the analysis we have done here is useful because it can be performed at scale using Datalog engines like Soufflé. However, production quality compilers also need to do this kind of analysis, and they seldom have engines like Soufflé available for tooling and compilers.

Instead, they use ASTs and visitors over them. Typically, there are `Visit*` methods for each non-terminal and the functions typically have this format:

```csharp
Synthesized VisitMethod(Inherited payload, Method m) ...
```

**How would all the analysis we have created here be implemented in this framework?** If this is not possible, what would it take?

## Answer

Yes, **all the analyses implemented here can be implemented in a traditional attribute grammar/visitor-based framework**. In fact, many production compilers use exactly this approach. The key is understanding how to map the Datalog-style declarative specifications to imperative visitor-based computations.

## Core Concept: Attribute Grammars

The visitor pattern you describe follows the **attribute grammar** model:
- **Inherited attributes**: Information flowing down the tree (e.g., symbol table, type context)
- **Synthesized attributes**: Information flowing up the tree (e.g., type of expression, CFG nodes)

The general pattern is:
```csharp
SynthesizedAttrs VisitNode(InheritedAttrs inherited, Node node)
{
    // 1. Process inherited attributes
    // 2. Recursively visit children with appropriate inherited attributes
    // 3. Compute synthesized attributes from children's results
    // 4. Return synthesized attributes
}
```

## Architecture Overview

### Phase 1: Build the CFG (Already Done)

Your existing `DataLogFactGenerator` already implements this! It's a visitor that:
- **Inherited**: Current context (method, class, control flow predecessors)
- **Synthesized**: CFG nodes and edges

The CFG is the **foundation** for all flow-sensitive analyses. This is already working.

### Phase 2: Implement Analysis Passes

Instead of using Datalog to compute derived facts, implement **analysis passes** that traverse the CFG:

```
AST ? CFG ? Reachability ? Reaching Defs ? Live Variables ? Dead Code Detection
```

Each analysis is a **fixed-point iteration** over the CFG.

## Implementation Strategy

### 1. CFG Representation

Your current CFG is represented as facts. For a visitor-based approach, materialize it as objects:

```csharp
public class ControlFlowGraph
{
    public Dictionary<string, CfgNode> Nodes { get; } = new();
    public List<CfgEdge> Edges { get; } = new();
    public HashSet<string> EntryPoints { get; } = new();
    
    public void AddNode(string id, string kind, SourceSpan span)
    {
        Nodes[id] = new CfgNode(id, kind, span);
    }
    
    public void AddEdge(string from, string to)
    {
        Edges.Add(new CfgEdge(from, to));
        Nodes[from].Successors.Add(Nodes[to]);
        Nodes[to].Predecessors.Add(Nodes[from]);
    }
}

public class CfgNode
{
    public string Id { get; }
    public string Kind { get; }
    public SourceSpan Span { get; }
    
    public List<CfgNode> Successors { get; } = new();
    public List<CfgNode> Predecessors { get; } = new();
    
    // Analysis-specific data
    public HashSet<string> DefsHere { get; } = new();
    public HashSet<string> UsesHere { get; } = new();
    public bool IsReturn { get; set; }
    public bool IsEntryPoint { get; set; }
    
    // Flow-sensitive analysis results (computed by analyses)
    public HashSet<(string var, string defNode)> ReachingDefsIn { get; } = new();
    public HashSet<(string var, string defNode)> ReachingDefsOut { get; } = new();
    
    public HashSet<string> LiveInVars { get; } = new();
    public HashSet<string> LiveOutVars { get; } = new();
    
    public bool IsReachable { get; set; }
    
    public CfgNode(string id, string kind, SourceSpan span)
    {
        Id = id;
        Kind = kind;
        Span = span;
    }
}

public record CfgEdge(string From, string To);
```

### 2. Modify DataLogFactGenerator to Build CFG Objects

Instead of just generating text facts, also build the CFG object:

```csharp
public sealed class CfgBuilder : SourceVisitor
{
    private readonly ControlFlowGraph _cfg = new();
    private readonly Dictionary<SyntaxNode, string> _nodeIds = new();
    private int _counter = 0;
    
    public ControlFlowGraph BuildCfg(SourceDocument ast)
    {
        Visit(ast);
        return _cfg;
    }
    
    protected override void VisitMethod(MethodDeclaration method)
    {
        var methodId = GetOrCreateId(method);
        _cfg.AddNode(methodId, "MethodDeclaration", method.Span);
        _cfg.EntryPoints.Add(methodId);
        
        foreach (var param in method.Parameters)
        {
            var paramId = GetOrCreateId(param);
            _cfg.AddNode(paramId, "Parameter", param.Span);
            _cfg.Nodes[paramId].DefsHere.Add(param.Name);
        }
        
        if (method.Body != null)
        {
            _cfg.AddEdge(methodId, GetOrCreateId(method.Body));
            Visit(method.Body);
        }
    }
    
    protected override void VisitAssignment(BinaryExpression expr)
    {
        var assignId = GetOrCreateId(expr);
        _cfg.AddNode(assignId, "Assignment", expr.Span);
        
        if (expr.Left is IdentifierExpression ident)
        {
            _cfg.Nodes[assignId].DefsHere.Add(ident.Identifier);
        }
        
        // Track uses in right-hand side
        CollectUses(expr.Right, _cfg.Nodes[assignId].UsesHere);
        
        // Continue building CFG...
    }
    
    private void CollectUses(Expression expr, HashSet<string> uses)
    {
        // Recursively collect all identifier uses in an expression
        if (expr is IdentifierExpression ident)
        {
            uses.Add(ident.Identifier);
        }
        else if (expr is BinaryExpression binary)
        {
            CollectUses(binary.Left, uses);
            CollectUses(binary.Right, uses);
        }
        // ... other expression types
    }
    
    private string GetOrCreateId(SyntaxNode node)
    {
        if (_nodeIds.TryGetValue(node, out var id))
            return id;
        
        id = $"n{_counter++}";
        _nodeIds[node] = id;
        return id;
    }
}
```

### 3. Implement Reachability Analysis

This is a simple **forward dataflow analysis**:

```csharp
public class ReachabilityAnalysis
{
    public void Analyze(ControlFlowGraph cfg)
    {
        // Initialize: all nodes unreachable
        foreach (var node in cfg.Nodes.Values)
            node.IsReachable = false;
        
        // Mark entry points as reachable
        foreach (var entryId in cfg.EntryPoints)
            cfg.Nodes[entryId].IsReachable = true;
        
        // Fixed-point iteration: propagate reachability along edges
        bool changed;
        do
        {
            changed = false;
            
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
    }
    
    public List<Diagnostic> GetUnreachableCodeDiagnostics(ControlFlowGraph cfg)
    {
        var diagnostics = new List<Diagnostic>();
        
        foreach (var node in cfg.Nodes.Values)
        {
            if (!node.IsReachable && 
                node.Kind != "SourceDocument" && 
                node.Kind != "ParameterDeclaration")
            {
                diagnostics.Add(new Diagnostic(
                    Severity.Warning,
                    $"Unreachable code: {node.Kind}",
                    node.Span));
            }
        }
        
        return diagnostics;
    }
}
```

### 4. Implement Reaching Definitions Analysis

This is a **forward dataflow analysis** with meet operator = **union**:

```csharp
public class ReachingDefinitionsAnalysis
{
    public void Analyze(ControlFlowGraph cfg)
    {
        // Initialize all nodes with empty reaching definitions
        foreach (var node in cfg.Nodes.Values)
        {
            node.ReachingDefsIn.Clear();
            node.ReachingDefsOut.Clear();
        }
        
        // Add parameter definitions at entry points
        foreach (var node in cfg.Nodes.Values)
        {
            if (node.IsEntryPoint)
            {
                foreach (var def in node.DefsHere)
                {
                    node.ReachingDefsOut.Add((def, node.Id));
                }
            }
        }
        
        // Fixed-point iteration
        bool changed;
        do
        {
            changed = false;
            
            foreach (var node in cfg.Nodes.Values)
            {
                // Compute ReachingDefsIn = Union of predecessors' ReachingDefsOut
                var newIn = new HashSet<(string var, string defNode)>();
                foreach (var pred in node.Predecessors)
                {
                    newIn.UnionWith(pred.ReachingDefsOut);
                }
                
                if (!newIn.SetEquals(node.ReachingDefsIn))
                {
                    node.ReachingDefsIn = newIn;
                    changed = true;
                }
                
                // Compute ReachingDefsOut = (ReachingDefsIn - kill) ? gen
                var newOut = new HashSet<(string var, string defNode)>(node.ReachingDefsIn);
                
                // Kill: remove all definitions of variables defined here
                foreach (var defVar in node.DefsHere)
                {
                    newOut.RemoveWhere(rd => rd.var == defVar);
                }
                
                // Gen: add definitions created at this node
                foreach (var defVar in node.DefsHere)
                {
                    newOut.Add((defVar, node.Id));
                }
                
                if (!newOut.SetEquals(node.ReachingDefsOut))
                {
                    node.ReachingDefsOut = newOut;
                    changed = true;
                }
            }
        } while (changed);
    }
}
```

### 5. Implement Live Variable Analysis

This is a **backward dataflow analysis** with meet operator = **union**:

```csharp
public class LiveVariableAnalysis
{
    public void Analyze(ControlFlowGraph cfg)
    {
        // Initialize all nodes with empty live variable sets
        foreach (var node in cfg.Nodes.Values)
        {
            node.LiveInVars.Clear();
            node.LiveOutVars.Clear();
        }
        
        // Fixed-point iteration (backward)
        bool changed;
        do
        {
            changed = false;
            
            foreach (var node in cfg.Nodes.Values)
            {
                // Compute LiveOut = Union of successors' LiveIn
                var newOut = new HashSet<string>();
                foreach (var succ in node.Successors)
                {
                    newOut.UnionWith(succ.LiveInVars);
                }
                
                if (!newOut.SetEquals(node.LiveOutVars))
                {
                    node.LiveOutVars = newOut;
                    changed = true;
                }
                
                // Compute LiveIn = use ? (LiveOut - def)
                var newIn = new HashSet<string>(node.UsesHere);
                
                foreach (var liveVar in node.LiveOutVars)
                {
                    if (!node.DefsHere.Contains(liveVar))
                    {
                        newIn.Add(liveVar);
                    }
                }
                
                if (!newIn.SetEquals(node.LiveInVars))
                {
                    node.LiveInVars = newIn;
                    changed = true;
                }
            }
        } while (changed);
    }
}
```

### 6. Implement Dead Store Detection

Now we can detect dead stores using the computed liveness information:

```csharp
public class DeadStoreDetector
{
    public List<Diagnostic> DetectDeadStores(ControlFlowGraph cfg)
    {
        var diagnostics = new List<Diagnostic>();
        
        foreach (var node in cfg.Nodes.Values)
        {
            foreach (var defVar in node.DefsHere)
            {
                // Skip parameters
                if (node.Kind == "Parameter")
                    continue;
                
                // Check if variable is live after the definition
                if (!node.LiveOutVars.Contains(defVar))
                {
                    diagnostics.Add(new Diagnostic(
                        Severity.Warning,
                        $"Dead store: assignment to '{defVar}' is never used",
                        node.Span));
                }
            }
        }
        
        return diagnostics;
    }
    
    public List<Diagnostic> DetectRedundantAssignments(ControlFlowGraph cfg)
    {
        var diagnostics = new List<Diagnostic>();
        
        foreach (var node in cfg.Nodes.Values)
        {
            foreach (var defVar in node.DefsHere)
            {
                if (node.Kind == "Parameter")
                    continue;
                
                // Check if this definition reaches any use
                bool reachesUse = false;
                
                foreach (var otherNode in cfg.Nodes.Values)
                {
                    if (otherNode.UsesHere.Contains(defVar) &&
                        otherNode.ReachingDefsIn.Contains((defVar, node.Id)))
                    {
                        reachesUse = true;
                        break;
                    }
                }
                
                if (!reachesUse && node.IsReachable)
                {
                    diagnostics.Add(new Diagnostic(
                        Severity.Warning,
                        $"Redundant assignment: '{defVar}' is always overwritten before use",
                        node.Span));
                }
            }
        }
        
        return diagnostics;
    }
    
    public List<Diagnostic> DetectUnconsumedAssignments(ControlFlowGraph cfg)
    {
        var diagnostics = new List<Diagnostic>();
        
        // Collect all variables that are ever used
        var usedVars = new HashSet<string>();
        foreach (var node in cfg.Nodes.Values)
        {
            usedVars.UnionWith(node.UsesHere);
        }
        
        // Find definitions of variables that are never used
        foreach (var node in cfg.Nodes.Values)
        {
            foreach (var defVar in node.DefsHere)
            {
                if (node.Kind == "Parameter")
                    continue;
                
                if (!usedVars.Contains(defVar) && node.IsReachable)
                {
                    diagnostics.Add(new Diagnostic(
                        Severity.Warning,
                        $"Unconsumed assignment: variable '{defVar}' is never used",
                        node.Span));
                }
            }
        }
        
        return diagnostics;
    }
}
```

### 7. Putting It All Together

```csharp
public class CompilerPipeline
{
    public List<Diagnostic> Analyze(SourceDocument ast)
    {
        var diagnostics = new List<Diagnostic>();
        
        // Phase 1: Build CFG
        var cfgBuilder = new CfgBuilder();
        var cfg = cfgBuilder.BuildCfg(ast);
        
        // Phase 2: Run analyses in order
        // (Each analysis depends on results from previous ones)
        
        var reachability = new ReachabilityAnalysis();
        reachability.Analyze(cfg);
        diagnostics.AddRange(reachability.GetUnreachableCodeDiagnostics(cfg));
        
        var reachingDefs = new ReachingDefinitionsAnalysis();
        reachingDefs.Analyze(cfg);
        
        var liveVars = new LiveVariableAnalysis();
        liveVars.Analyze(cfg);
        
        var deadStores = new DeadStoreDetector();
        diagnostics.AddRange(deadStores.DetectDeadStores(cfg));
        diagnostics.AddRange(deadStores.DetectRedundantAssignments(cfg));
        diagnostics.AddRange(deadStores.DetectUnconsumedAssignments(cfg));
        
        return diagnostics;
    }
}
```

## Advanced Analyses

### Constant Propagation

The constant propagation analysis you have in Datalog can be implemented as a forward analysis:

```csharp
public class ConstantPropagationAnalysis
{
    public void Analyze(ControlFlowGraph cfg, Dictionary<string, Expression> nodeToExpr)
    {
        // Map from (node, variable) to constant value (if known)
        var constantValues = new Dictionary<(string nodeId, string var), int>();
        
        // Fixed-point iteration
        bool changed;
        do
        {
            changed = false;
            
            foreach (var node in cfg.Nodes.Values)
            {
                if (node.Kind == "Assignment")
                {
                    var expr = nodeToExpr[node.Id];
                    if (expr is BinaryExpression bin && bin.Operator == BinaryOperator.Assign)
                    {
                        // Try to evaluate right-hand side as constant
                        if (TryEvaluateConstant(bin.Right, node.ReachingDefsIn, 
                            constantValues, out int value))
                        {
                            if (bin.Left is IdentifierExpression ident)
                            {
                                var key = (node.Id, ident.Identifier);
                                if (!constantValues.ContainsKey(key) || 
                                    constantValues[key] != value)
                                {
                                    constantValues[key] = value;
                                    changed = true;
                                }
                            }
                        }
                    }
                }
            }
        } while (changed);
        
        // Store results in CFG nodes for later use
        foreach (var ((nodeId, var), value) in constantValues)
        {
            if (!cfg.Nodes[nodeId].ConstantValues.ContainsKey(var))
                cfg.Nodes[nodeId].ConstantValues[var] = value;
        }
    }
    
    private bool TryEvaluateConstant(
        Expression expr, 
        HashSet<(string var, string defNode)> reachingDefs,
        Dictionary<(string nodeId, string var), int> constantValues,
        out int result)
    {
        result = 0;
        
        switch (expr)
        {
            case ConstantExpression constant when constant.Value is int intVal:
                result = intVal;
                return true;
                
            case IdentifierExpression ident:
                // Look up if this variable has a constant value at this point
                // This requires checking all reaching definitions
                foreach (var (var, defNode) in reachingDefs)
                {
                    if (var == ident.Identifier && 
                        constantValues.TryGetValue((defNode, var), out result))
                    {
                        return true;
                    }
                }
                return false;
                
            case BinaryExpression binary:
                if (TryEvaluateConstant(binary.Left, reachingDefs, constantValues, out int left) &&
                    TryEvaluateConstant(binary.Right, reachingDefs, constantValues, out int right))
                {
                    result = binary.Operator switch
                    {
                        BinaryOperator.Add => left + right,
                        BinaryOperator.Sub => left - right,
                        BinaryOperator.Mul => left * right,
                        BinaryOperator.Div when right != 0 => left / right,
                        _ => 0
                    };
                    return binary.Operator != BinaryOperator.Div || right != 0;
                }
                return false;
                
            default:
                return false;
        }
    }
}
```

### Null Safety Analysis

Similar to constant propagation, but tracking null/non-null states:

```csharp
public enum NullState { Unknown, Null, NotNull }

public class NullSafetyAnalysis
{
    public void Analyze(ControlFlowGraph cfg)
    {
        // Map from (node, variable) to null state
        var nullStates = new Dictionary<(string nodeId, string var), NullState>();
        
        // Fixed-point iteration...
        // Track assignments of null
        // Track null checks (if (x != null) { ... })
        // Propagate null/non-null states through CFG
        // Similar to constant propagation but simpler
    }
}
```

## Comparison: Datalog vs. Visitor-Based

### Datalog Approach (What You Have)

**Advantages:**
- Declarative: specify *what* to compute, not *how*
- Automatic optimization by Soufflé engine
- Easy to prototype new analyses
- Scales to millions of facts
- Natural expression of recursive rules

**Disadvantages:**
- Requires external Soufflé tool
- Harder to debug (opaque fixed-point computation)
- All data must be serialized to facts/relations
- Less control over performance

### Visitor-Based Approach

**Advantages:**
- No external dependencies
- Full control over algorithms and performance
- Easy to debug (step through code)
- Can integrate complex logic not expressible in Datalog
- Direct access to AST and type information

**Disadvantages:**
- More code to write
- Must manually implement fixed-point iteration
- Easier to make mistakes in dataflow equations
- Performance depends on implementation quality

## Hybrid Approach: Best of Both Worlds

Many production compilers use a **hybrid approach**:

1. **Use visitors to build intermediate representations** (CFG, call graph, symbol tables)
2. **Use dataflow frameworks for standard analyses** (reaching defs, liveness)
3. **Use Datalog for complex interprocedural analyses** (points-to, taint analysis)

Example: **Microsoft's CodeQL** uses exactly this approach:
- C++ visitor builds AST/CFG
- Datalog (QL language) performs complex queries
- Used for security analysis at GitHub scale

## What Would It Take?

To migrate your analyses from Datalog to pure visitor-based:

### Already Have:
? AST visitor (`SourceVisitor`)  
? CFG construction (`DataLogFactGenerator` - just need to materialize objects)  
? Def/use tracking  

### Need to Implement:
1. **CFG object representation** (see `ControlFlowGraph` class above)
2. **Dataflow analysis framework** (generic fixed-point solver)
3. **Specific analyses** (reachability, reaching defs, liveness)
4. **Diagnostic reporting** (convert analysis results to user-facing warnings)

### Estimated Effort:
- **CFG representation**: 200 lines
- **Dataflow framework**: 300 lines
- **Each analysis**: 100-200 lines
- **Total**: ~1000-1500 lines to replicate all your Datalog analyses

### Recommendation:
**Keep both!**
- **Visitor-based**: For IDE integration, fast incremental analysis
- **Datalog-based**: For batch analysis, CI/CD, deep interprocedural checks

## Example: Visitor-Based Analysis in Real Compilers

### Roslyn (C# Compiler)

```csharp
// Simplified from Roslyn source
internal class DataFlowPass : BoundTreeWalker
{
    private readonly BitVector _aliveVariables;
    
    public override BoundNode VisitBlock(BoundBlock node)
    {
        foreach (var statement in node.Statements.Reverse())
        {
            Visit(statement); // Backward pass for liveness
        }
        return node;
    }
    
    public override BoundNode VisitAssignmentOperator(BoundAssignmentOperator node)
    {
        var variable = node.Left as BoundLocal;
        if (variable != null && !_aliveVariables[variable.LocalSymbol.Ordinal])
        {
            Diagnostics.Add(ErrorCode.WRN_UnreferencedVar, variable.Syntax.Location);
        }
        
        // Process right-hand side (marks variables as alive)
        Visit(node.Right);
        
        // Kill the assigned variable
        _aliveVariables[variable.LocalSymbol.Ordinal] = false;
        
        return node;
    }
}
```

### LLVM

LLVM uses a **pass manager** architecture where each analysis is a pass:

```cpp
// Simplified LLVM-style pass
class LivenessAnalysisPass : public FunctionPass {
public:
    bool runOnFunction(Function &F) override {
        // Get CFG from function
        auto &CFG = getAnalysis<CFGAnalysis>().getCFG(F);
        
        // Fixed-point iteration
        bool changed;
        do {
            changed = false;
            for (auto &BB : F) {
                auto oldLiveOut = LiveOut[&BB];
                LiveOut[&BB] = computeLiveOut(&BB);
                if (oldLiveOut != LiveOut[&BB])
                    changed = true;
            }
        } while (changed);
        
        return false; // Doesn't modify CFG
    }
};
```

## Conclusion

**Yes, all your Datalog analyses can be implemented in a traditional visitor-based framework.** The key is:

1. **Build the CFG** using visitors (you already have this)
2. **Implement dataflow analyses** as fixed-point iterations over the CFG
3. **Use the analysis results** to generate diagnostics

The Datalog approach is more declarative and easier to prototype, but the visitor-based approach gives you more control and doesn't require external tools. Production compilers often use both approaches for different analyses.

Your current architecture with `SourceVisitor` is already perfectly suited for this! You just need to:
- Materialize the CFG as objects (instead of just text facts)
- Implement the dataflow analyses as iterative algorithms
- Keep the Datalog version for advanced/experimental analyses

This gives you the best of both worlds: fast, integrated analyses for IDE scenarios, and powerful Datalog queries for deep batch analysis.
