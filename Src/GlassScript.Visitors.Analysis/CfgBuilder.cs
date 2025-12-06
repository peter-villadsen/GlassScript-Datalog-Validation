using System.Collections.Generic;
using GlassScript.Language;
using GlassScript.Language.Syntax;

namespace GlassScript.Visitors.Analysis;

/// <summary>
/// Builds a Control Flow Graph (CFG) from an Abstract Syntax Tree (AST).
/// 
/// This is a **visitor-based** implementation that walks the AST and constructs
/// a CFG as a graph data structure (nodes + edges).
/// 
/// ## Purpose
/// The CFG is the foundation for dataflow analysis. It explicitly represents:
/// - Program points (statements, expressions, declarations)
/// - Control flow between points (which statement comes after which)
/// - Def/Use information (which variables are defined/used at each point)
/// 
/// ## Algorithm
/// 1. **Traverse the AST** using the visitor pattern
/// 2. **Create CFG nodes** for each AST node
/// 3. **Add edges** based on control flow:
///    - Sequential: `x = 1; y = 2;` ? edge from `x=1` to `y=2`
///    - Conditional: `if (c) { x=1; }` ? edge from `c` to `x=1`
///    - Loops: `while (c) { x=1; }` ? edge from `x=1` back to `c`
/// 4. **Track def/use** for each node
/// 
/// ## Example
/// Input:
/// ```
/// func example(int:c) {
///     x = 1;
///     if (c > 0) {
///         x = 2;
///     }
///     return x;
/// }
/// ```
/// 
/// CFG:
/// ```
/// n1[MethodDeclaration: example] (entry point)
///   ? n2[BlockStatement]
///     ? n3[Assignment: x=1]  (def: x, use: -)
///       ? n4[IfStatement]
///         ? n5[BinaryExpression: c>0]  (use: c)
///           ? n6[Assignment: x=2]  (def: x, use: -)
///       ? n7[ReturnStatement]  (use: x)
/// ```
/// 
/// ## Design Notes
/// - We use **structured IDs** like "ClassName.MethodName.LocalNum" for nodes
/// - This matches the Datalog fact generator for consistency
/// - The CFG is **immutable** after construction (analyses read, not modify)
/// </summary>
public sealed class CfgBuilder : SourceVisitor
{
    private readonly ControlFlowGraph _cfg = new();
    private readonly Dictionary<SyntaxNode, string> _nodeIds = new();
    
    // Context for generating structured IDs (matches DataLogFactGenerator)
    private string _currentClass = "Global";
    private string _currentMethod = "";
    private int _localCounter = 0;
    private int _lambdaCounter = 0;
    
    // Stack to track sequential flow (for connecting statements in blocks)
    private readonly Stack<string> _sequenceTail = new();
    
    /// <summary>
    /// Build the CFG from an AST.
    /// </summary>
    /// <param name="ast">Source document (root of AST)</param>
    /// <returns>Complete control flow graph</returns>
    public ControlFlowGraph BuildCfg(SourceDocument ast)
    {
        _cfg.Nodes.Clear();
        _cfg.Edges.Clear();
        _cfg.EntryPoints.Clear();
        _nodeIds.Clear();
        _sequenceTail.Clear();
        
        _currentClass = "Global";
        _currentMethod = "";
        _localCounter = 0;
        _lambdaCounter = 0;
        
        Visit(ast);
        
        return _cfg;
    }
    
    /// <summary>
    /// Get or create a unique ID for a syntax node.
    /// Uses structured naming: "ClassName.MethodName.LocalNum"
    /// </summary>
    private string GetOrCreateId(SyntaxNode node)
    {
        if (node == null) return "null";
        if (_nodeIds.TryGetValue(node, out var id)) return id;
        
        // Generate structured ID based on context
        if (node is ClassDeclaration cls)
        {
            id = cls.Name;
        }
        else if (node is MethodDeclaration method)
        {
            id = $"{_currentClass}.{method.Name}.0";
        }
        else if (node is ConstructorDeclaration ctor)
        {
            id = $"{_currentClass}.{ctor.Name}.0";
        }
        else if (node is LambdaExpression)
        {
            _lambdaCounter++;
            id = $"{_currentClass}.{_currentMethod}.lambda${_lambdaCounter}.0";
        }
        else
        {
            // Regular node within current method context
            _localCounter++;
            id = $"{_currentClass}.{_currentMethod}.{_localCounter}";
        }
        
        _nodeIds[node] = id;
        
        // Create CFG node
        _cfg.AddNode(id, node.Kind.ToString(), node.Span);
        
        return id;
    }
    
    /// <summary>
    /// Add a control flow edge between two nodes.
    /// </summary>
    private void AddEdge(SyntaxNode from, SyntaxNode to)
    {
        if (from == null || to == null) return;
        _cfg.AddEdge(GetOrCreateId(from), GetOrCreateId(to));
    }
    
    /// <summary>
    /// Connect a node to the sequential flow (previous statement ? next statement).
    /// Used for statement sequences in blocks.
    /// </summary>
    private void SeqConnect(SyntaxNode next)
    {
        var nextId = GetOrCreateId(next);
        if (_sequenceTail.Count > 0)
        {
            var tail = _sequenceTail.Pop();
            _cfg.AddEdge(tail, nextId);
        }
        _sequenceTail.Push(nextId);
    }
    
    /// <summary>
    /// Recursively collect all identifier uses in an expression.
    /// This finds all variables READ by an expression.
    /// 
    /// Example: "x + y * 2" ? uses = {x, y}
    /// </summary>
    private void CollectUses(Expression? expr, HashSet<string> uses)
    {
        if (expr == null) return;
        
        switch (expr)
        {
            case IdentifierExpression ident:
                uses.Add(ident.Identifier);
                break;
                
            case BinaryExpression binary:
                CollectUses(binary.Left, uses);
                CollectUses(binary.Right, uses);
                break;
                
            case UnaryExpression unary:
                CollectUses(unary.Argument, uses);
                break;
                
            case MethodCallExpression call:
                CollectUses(call.Reference, uses);
                foreach (var arg in call.Arguments)
                    CollectUses(arg, uses);
                break;
                
            case ArrayAccessExpression arrayAccess:
                CollectUses(arrayAccess.Reference, uses);
                foreach (var arg in arrayAccess.Arguments)
                    CollectUses(arg, uses);
                break;
                
            case ReferenceExpression reference:
                foreach (var part in reference.References)
                    CollectUses(part, uses);
                break;
                
            case NewExpression newExpr:
                foreach (var arg in newExpr.Arguments)
                    CollectUses(arg, uses);
                break;
                
            case LambdaExpression lambda:
                // Lambda body uses are internal to the lambda
                // Don't propagate to outer scope
                break;
                
            case ConstantExpression:
                // Constants don't use variables
                break;
        }
    }
    
    // ========================================
    // Visitor Methods
    // ========================================
    
    protected override void VisitMethod(MethodDeclaration method)
    {
        // Enter method context
        var prevMethod = _currentMethod;
        var prevCounter = _localCounter;
        var prevLambdaCounter = _lambdaCounter;
        
        _currentMethod = method.Name;
        _localCounter = 0;
        _lambdaCounter = 0;
        
        var methodId = GetOrCreateId(method);
        var methodNode = _cfg.Nodes[methodId];
        methodNode.IsEntryPoint = true;
        _cfg.EntryPoints.Add(methodId);
        
        // Parameters define variables (inputs to the method)
        foreach (var param in method.Parameters)
        {
            var paramId = GetOrCreateId(param);
            _cfg.Nodes[paramId].DefsHere.Add(param.Name);
        }
        
        // Method body
        if (method.Body != null)
        {
            AddEdge(method, method.Body);
            Visit(method.Body);
        }
        
        // Restore context
        _currentMethod = prevMethod;
        _localCounter = prevCounter;
        _lambdaCounter = prevLambdaCounter;
    }
    
    protected override void VisitConstructor(ConstructorDeclaration ctor)
    {
        // Same as method
        var prevMethod = _currentMethod;
        var prevCounter = _localCounter;
        var prevLambdaCounter = _lambdaCounter;
        
        _currentMethod = ctor.Name;
        _localCounter = 0;
        _lambdaCounter = 0;
        
        var ctorId = GetOrCreateId(ctor);
        var ctorNode = _cfg.Nodes[ctorId];
        ctorNode.IsEntryPoint = true;
        _cfg.EntryPoints.Add(ctorId);
        
        foreach (var param in ctor.Parameters)
        {
            var paramId = GetOrCreateId(param);
            _cfg.Nodes[paramId].DefsHere.Add(param.Name);
        }
        
        if (ctor.Body != null)
        {
            AddEdge(ctor, ctor.Body);
            Visit(ctor.Body);
        }
        
        _currentMethod = prevMethod;
        _localCounter = prevCounter;
        _lambdaCounter = prevLambdaCounter;
    }
    
    protected override void VisitBlock(BlockStatement block)
    {
        var blockId = GetOrCreateId(block);
        
        // Enter new sequential context
        _sequenceTail.Push(blockId);
        
        foreach (var statement in block.Contents)
        {
            SeqConnect(statement);
            
            // Mark return statements
            if (statement is ReturnStatement ret)
            {
                var retId = GetOrCreateId(ret);
                _cfg.Nodes[retId].IsReturn = true;
                
                if (ret.Value != null)
                {
                    // Return statement uses the value expression
                    CollectUses(ret.Value, _cfg.Nodes[retId].UsesHere);
                    AddEdge(ret, ret.Value);
                    Visit(ret.Value);
                }
            }
            else
            {
                Visit(statement);
            }
        }
        
        // Exit sequential context
        if (_sequenceTail.Count > 0 && _sequenceTail.Peek() == blockId)
        {
            _sequenceTail.Pop();
        }
    }
    
    protected override void VisitVariable(VariableDeclaration variable)
    {
        var varId = GetOrCreateId(variable);
        var varNode = _cfg.Nodes[varId];
        
        // Variable declaration defines the variable
        varNode.DefsHere.Add(variable.Name);
        
        // If there's an initializer, it uses variables
        if (variable.Value != null)
        {
            CollectUses(variable.Value, varNode.UsesHere);
            AddEdge(variable, variable.Value);
            Visit(variable.Value);
        }
    }
    
    protected override void VisitAssignment(BinaryExpression assignment)
    {
        var assignId = GetOrCreateId(assignment);
        var assignNode = _cfg.Nodes[assignId];
        
        // Assignment defines the left-hand side
        if (assignment.Left is IdentifierExpression ident)
        {
            assignNode.DefsHere.Add(ident.Identifier);
        }
        
        // Assignment uses the right-hand side
        CollectUses(assignment.Right, assignNode.UsesHere);
        
        // Also, compound assignments (+=, -=, etc.) USE the left-hand side
        if (assignment.Operator != BinaryOperator.Assign)
        {
            CollectUses(assignment.Left, assignNode.UsesHere);
        }
        
        // Build edges for sub-expressions
        if (assignment.Left != null)
        {
            AddEdge(assignment, assignment.Left);
            Visit(assignment.Left);
        }
        if (assignment.Right != null)
        {
            AddEdge(assignment, assignment.Right);
            Visit(assignment.Right);
        }
    }
    
    protected override void VisitIdentifier(IdentifierExpression identifier)
    {
        var identId = GetOrCreateId(identifier);
        var identNode = _cfg.Nodes[identId];
        
        // Reading an identifier is a USE
        identNode.UsesHere.Add(identifier.Identifier);
    }
    
    protected override void VisitIf(IfStatement ifStmt)
    {
        var ifId = GetOrCreateId(ifStmt);
        var ifNode = _cfg.Nodes[ifId];
        
        // Condition is evaluated
        if (ifStmt.Predicate != null)
        {
            var predId = GetOrCreateId(ifStmt.Predicate);
            CollectUses(ifStmt.Predicate, _cfg.Nodes[predId].UsesHere);
            
            AddEdge(ifStmt, ifStmt.Predicate);
            Visit(ifStmt.Predicate);
            
            // From predicate, flow to then-branch
            if (ifStmt.Body != null)
            {
                AddEdge(ifStmt.Predicate, ifStmt.Body);
                Visit(ifStmt.Body);
            }
            
            // From predicate, flow to else-branch (if present)
            if (ifStmt.ElseStatement != null)
            {
                AddEdge(ifStmt.Predicate, ifStmt.ElseStatement);
                Visit(ifStmt.ElseStatement);
            }
        }
    }
    
    protected override void VisitElse(ElseStatement elseStmt)
    {
        var elseId = GetOrCreateId(elseStmt);
        
        if (elseStmt.Body != null)
        {
            AddEdge(elseStmt, elseStmt.Body);
            Visit(elseStmt.Body);
        }
    }
    
    protected override void VisitWhile(WhileStatement whileStmt)
    {
        var whileId = GetOrCreateId(whileStmt);
        
        // Condition is evaluated
        if (whileStmt.Predicate != null)
        {
            var predId = GetOrCreateId(whileStmt.Predicate);
            CollectUses(whileStmt.Predicate, _cfg.Nodes[predId].UsesHere);
            
            AddEdge(whileStmt, whileStmt.Predicate);
            Visit(whileStmt.Predicate);
            
            // From predicate, flow to body (if condition is true)
            if (whileStmt.Body != null)
            {
                AddEdge(whileStmt, whileStmt.Body);
                Visit(whileStmt.Body);
                
                // Loop back: body flows back to while (and then to predicate)
                _cfg.AddEdge(GetOrCreateId(whileStmt.Body), whileId);
                
                // For do-while, predicate is evaluated after body
                if (whileStmt.IsDoWhile)
                {
                    AddEdge(whileStmt.Body, whileStmt.Predicate);
                }
            }
        }
    }
    
    protected override void VisitFor(ForStatement forStmt)
    {
        var forId = GetOrCreateId(forStmt);
        
        // Initialization (once)
        if (forStmt.Initialization != null)
        {
            AddEdge(forStmt, forStmt.Initialization);
            Visit(forStmt.Initialization);
        }
        
        // Condition (checked before each iteration)
        if (forStmt.Condition != null)
        {
            var condId = GetOrCreateId(forStmt.Condition);
            CollectUses(forStmt.Condition, _cfg.Nodes[condId].UsesHere);
            
            AddEdge(forStmt, forStmt.Condition);
            Visit(forStmt.Condition);
        }
        
        // Body
        if (forStmt.Body != null)
        {
            AddEdge(forStmt, forStmt.Body);
            Visit(forStmt.Body);
        }
        
        // Increment (after each iteration)
        if (forStmt.Increment != null)
        {
            AddEdge(forStmt, forStmt.Increment);
            Visit(forStmt.Increment);
        }
    }
    
    protected override void VisitSwitch(SwitchStatement switchStmt)
    {
        var switchId = GetOrCreateId(switchStmt);
        
        foreach (var caseStmt in switchStmt.Cases)
        {
            AddEdge(switchStmt, caseStmt);
            Visit(caseStmt);
        }
    }
    
    protected override void VisitCase(CaseStatement caseStmt)
    {
        var caseId = GetOrCreateId(caseStmt);
        
        // Case conditions
        foreach (var condition in caseStmt.Cases)
        {
            Visit(condition);
        }
        
        // Case body (sequential)
        foreach (var statement in caseStmt.Body)
        {
            SeqConnect(statement);
            Visit(statement);
        }
    }
    
    protected override void VisitClass(ClassDeclaration classDecl)
    {
        var prevClass = _currentClass;
        _currentClass = classDecl.Name;
        
        GetOrCreateId(classDecl);
        
        foreach (var field in classDecl.Fields) Visit(field);
        foreach (var ctor in classDecl.Constructors) Visit(ctor);
        foreach (var prop in classDecl.Properties) Visit(prop);
        foreach (var method in classDecl.Methods) Visit(method);
        
        _currentClass = prevClass;
    }
    
    // ========================================
    // Simple visitor methods (just create nodes)
    // ========================================
    
    protected override void VisitBreak(BreakStatement statement)
    {
        GetOrCreateId(statement);
    }
    
    protected override void VisitContinue(ContinueStatement statement)
    {
        GetOrCreateId(statement);
    }
    
    protected override void VisitEmpty(EmptyStatement statement)
    {
        GetOrCreateId(statement);
    }
    
    protected override void VisitConstant(ConstantExpression expression)
    {
        GetOrCreateId(expression);
        // Constants don't define or use variables
    }
    
    protected override void VisitArithmetic(BinaryExpression expression)
    {
        var exprId = GetOrCreateId(expression);
        CollectUses(expression, _cfg.Nodes[exprId].UsesHere);
        
        // Visit subexpressions
        if (expression.Left != null)
        {
            AddEdge(expression, expression.Left);
            Visit(expression.Left);
        }
        if (expression.Right != null)
        {
            AddEdge(expression, expression.Right);
            Visit(expression.Right);
        }
    }
    
    protected override void VisitLogical(BinaryExpression expression)
    {
        var exprId = GetOrCreateId(expression);
        CollectUses(expression, _cfg.Nodes[exprId].UsesHere);
        
        if (expression.Left != null)
        {
            AddEdge(expression, expression.Left);
            Visit(expression.Left);
        }
        if (expression.Right != null)
        {
            AddEdge(expression, expression.Right);
            Visit(expression.Right);
        }
    }
    
    protected override void VisitBitwise(BinaryExpression expression)
    {
        var exprId = GetOrCreateId(expression);
        CollectUses(expression, _cfg.Nodes[exprId].UsesHere);
        
        if (expression.Left != null)
        {
            AddEdge(expression, expression.Left);
            Visit(expression.Left);
        }
        if (expression.Right != null)
        {
            AddEdge(expression, expression.Right);
            Visit(expression.Right);
        }
    }
    
    protected override void VisitUnary(UnaryExpression expression)
    {
        var exprId = GetOrCreateId(expression);
        CollectUses(expression.Argument, _cfg.Nodes[exprId].UsesHere);
        
        if (expression.Argument != null)
        {
            AddEdge(expression, expression.Argument);
            Visit(expression.Argument);
        }
    }
    
    protected override void VisitMethodCall(MethodCallExpression expression)
    {
        var callId = GetOrCreateId(expression);
        CollectUses(expression, _cfg.Nodes[callId].UsesHere);
        
        if (expression.Reference != null)
        {
            AddEdge(expression, expression.Reference);
            Visit(expression.Reference);
        }
        
        foreach (var arg in expression.Arguments)
        {
            AddEdge(expression, arg);
            Visit(arg);
        }
    }
    
    protected override void VisitArrayAccess(ArrayAccessExpression expression)
    {
        var accessId = GetOrCreateId(expression);
        CollectUses(expression, _cfg.Nodes[accessId].UsesHere);
        
        if (expression.Reference != null)
        {
            AddEdge(expression, expression.Reference);
            Visit(expression.Reference);
        }
        
        foreach (var arg in expression.Arguments)
        {
            AddEdge(expression, arg);
            Visit(arg);
        }
    }
    
    protected override void VisitReference(ReferenceExpression expression)
    {
        var refId = GetOrCreateId(expression);
        CollectUses(expression, _cfg.Nodes[refId].UsesHere);
        
        foreach (var part in expression.References)
        {
            Visit(part);
        }
    }
    
    protected override void VisitNew(NewExpression expression)
    {
        var newId = GetOrCreateId(expression);
        CollectUses(expression, _cfg.Nodes[newId].UsesHere);
        
        if (expression.Reference != null)
        {
            AddEdge(expression, expression.Reference);
            Visit(expression.Reference);
        }
        
        foreach (var arg in expression.Arguments)
        {
            AddEdge(expression, arg);
            Visit(arg);
        }
    }
    
    protected override void VisitLambda(LambdaExpression expression)
    {
        var prevMethod = _currentMethod;
        var prevCounter = _localCounter;
        
        var lambdaId = GetOrCreateId(expression);
        _currentMethod = lambdaId;
        _localCounter = 0;
        
        // Parameters define variables
        foreach (var param in expression.Parameters)
        {
            var paramId = GetOrCreateId(param);
            _cfg.Nodes[paramId].DefsHere.Add(param.Name);
        }
        
        if (expression.Body != null)
        {
            Visit(expression.Body);
        }
        
        _currentMethod = prevMethod;
        _localCounter = prevCounter;
    }
    
    protected override void VisitField(FieldDeclaration field)
    {
        GetOrCreateId(field);
        if (field.DefaultValue != null)
            Visit(field.DefaultValue);
    }
    
    protected override void VisitProperty(PropertyDeclaration property)
    {
        GetOrCreateId(property);
        if (property.GetMethod != null) Visit(property.GetMethod);
        if (property.SetMethod != null) Visit(property.SetMethod);
    }
    
    protected override void VisitParameter(ParameterDeclaration parameter)
    {
        GetOrCreateId(parameter);
    }
}
