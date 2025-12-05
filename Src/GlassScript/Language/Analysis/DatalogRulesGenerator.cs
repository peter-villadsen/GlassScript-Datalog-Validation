using System;
using System.Text;
using GlassScript.Language.Syntax;

namespace GlassScript.Language.Analysis
{
    /// <summary>
    /// Generates Datalog rules for program analysis including:
    /// - Reaching definitions analysis
    /// - Dead store detection (unneeded assignments)
    /// - Unreachable code detection
    /// Supports multiple Datalog dialects (Soufflé, Sharpalog).
    /// </summary>
    public sealed class DatalogRulesGenerator
    {
        private readonly DatalogDialect _dialect;
        
        public DatalogRulesGenerator() : this(DatalogDialect.Souffle)
        {
        }
        
        public DatalogRulesGenerator(DatalogDialect dialect)
        {
            _dialect = dialect;
        }
        
        public string GenerateRules()
        {
            var sb = new StringBuilder();
            
            sb.AppendLine("// ========================================");
            sb.AppendLine("// GlassScript Datalog Analysis Rules");
            sb.AppendLine($"// Dialect: {_dialect}");
            sb.AppendLine("// ========================================");
            sb.AppendLine();
            
            // Input facts (from DataLogFactGenerator)
            sb.AppendLine("// Input Facts");
            sb.AppendLine("// -----------");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "node", ("n", "symbol"), ("kind", "symbol"), ("startLine", "number"), ("startCol", "number"), ("endLine", "number"), ("endCol", "number")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "edge", ("from", "symbol"), ("to", "symbol")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "def", ("var", "symbol"), ("n", "symbol")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "use", ("var", "symbol"), ("n", "symbol")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "param", ("var", "symbol"), ("n", "symbol")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "ret", ("n", "symbol")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "function", ("n", "symbol"), ("className", "symbol"), ("methodName", "symbol")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "call", ("callSite", "symbol"), ("targetMethodName", "symbol")));
            sb.AppendLine();
            sb.AppendLine("// Safety Analysis Facts");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "constantValue", ("n", "symbol"), ("value", "symbol")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "constantZero", ("n", "symbol")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "constantNull", ("n", "symbol")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "division", ("divExpr", "symbol"), ("leftOperand", "symbol"), ("rightOperand", "symbol")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "comparison", ("exprId", "symbol"), ("var", "symbol"), ("operator", "symbol"), ("constantNode", "symbol")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "ifCondition", ("ifNode", "symbol"), ("predicateNode", "symbol")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "thenBranch", ("ifNode", "symbol"), ("blockNode", "symbol")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "elseBranch", ("ifNode", "symbol"), ("blockNode", "symbol")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "dereference", ("derefNode", "symbol"), ("var", "symbol")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "binaryOp", ("exprNode", "symbol"), ("operator", "symbol"), ("leftOperand", "symbol"), ("rightOperand", "symbol")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "loopCondition", ("loopNode", "symbol"), ("predicateNode", "symbol")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "contains", ("funcId", "symbol"), ("nodeId", "symbol")));
            sb.AppendLine();
            
            // Derived relations
            sb.AppendLine("// Derived Relations");
            sb.AppendLine("// -----------------");
            sb.AppendLine();
            
            // Call graph reachability
            sb.AppendLine("// Call Graph");
            sb.AppendLine("// ----------");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "callEdge", ("callSite", "symbol"), ("targetFunction", "symbol")));
            sb.AppendLine();
            sb.AppendLine("// Resolve call edges by matching method names");
            sb.AppendLine("callEdge(callSite, targetFunc) :-");
            sb.AppendLine("    call(callSite, methodName),");
            sb.AppendLine("    function(targetFunc, _, methodName).");
            sb.AppendLine();
            
            // Function Summaries for Interprocedural Analysis
            sb.AppendLine("// ========================================");
            sb.AppendLine("// Function Summaries (Interprocedural)");
            sb.AppendLine("// ========================================");
            sb.AppendLine();
            
            // Which return statements belong to which function
            sb.AppendLine("// Track which return statements belong to which function");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "functionReturn", ("funcId", "symbol"), ("retNode", "symbol")));
            sb.AppendLine();
            sb.AppendLine("functionReturn(funcId, retNode) :-");
            sb.AppendLine("    ret(retNode),");
            sb.AppendLine("    contains(funcId, retNode).");
            sb.AppendLine();
            
            // alwaysReturns: function has return statement on all paths
            sb.AppendLine("// Function always returns if it has at least one return and no exit without return");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "hasReturn", ("funcId", "symbol")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "alwaysReturns", ("funcId", "symbol")));
            sb.AppendLine();
            sb.AppendLine("// Function has a return statement");
            sb.AppendLine("hasReturn(funcId) :-");
            sb.AppendLine("    functionReturn(funcId, _).");
            sb.AppendLine();
            sb.AppendLine("// For simple analysis: function always returns if it has any return statement");
            sb.AppendLine("// (More sophisticated: check all paths lead to return)");
            sb.AppendLine("alwaysReturns(funcId) :-");
            sb.AppendLine("    hasReturn(funcId).");
            sb.AppendLine();
            
            // mayNotReturn: function may exit without returning
            sb.AppendLine("// Function may not return if it has no return statement or has non-returning paths");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "mayNotReturn", ("funcId", "symbol")));
            sb.AppendLine();
            sb.AppendLine("mayNotReturn(funcId) :-");
            sb.AppendLine("    function(funcId, _, _),");
            sb.AppendLine("    !hasReturn(funcId).");
            sb.AppendLine();
            
            // hasSideEffects: function calls other functions or modifies variables
            sb.AppendLine("// Function has side effects if it contains calls or assignments");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "hasSideEffects", ("funcId", "symbol")));
            sb.AppendLine();
            sb.AppendLine("// Function has side effects if it contains a function call");
            sb.AppendLine("hasSideEffects(funcId) :-");
            sb.AppendLine("    contains(funcId, callSite),");
            sb.AppendLine("    call(callSite, _).");
            sb.AppendLine();
            sb.AppendLine("// Function has side effects if it contains a definition (assignment)");
            sb.AppendLine("hasSideEffects(funcId) :-");
            sb.AppendLine("    contains(funcId, defNode),");
            sb.AppendLine("    def(_, defNode),");
            sb.AppendLine("    !param(_, defNode).  // Exclude parameter declarations");
            sb.AppendLine();
            
            // constantReturn: function always returns the same constant value
            sb.AppendLine("// Function returns a constant if all return statements return the same value");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "returnValue", ("retNode", "symbol"), ("value", "number")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "constantReturn", ("funcId", "symbol"), ("value", "number")));
            sb.AppendLine();
            sb.AppendLine("// Track return value if it's a computed constant");
            sb.AppendLine("returnValue(retNode, val) :-");
            sb.AppendLine("    ret(retNode),");
            sb.AppendLine("    edge(retNode, valueNode),");
            sb.AppendLine("    computedValue(valueNode, val).");
            sb.AppendLine();
            sb.AppendLine("// Function has constant return if all returns have the same constant value");
            sb.AppendLine("constantReturn(funcId, val) :-");
            sb.AppendLine("    function(funcId, _, _),");
            sb.AppendLine("    functionReturn(funcId, retNode),");
            sb.AppendLine("    returnValue(retNode, val),");
            sb.AppendLine("    !hasMultipleReturnValues(funcId).");
            sb.AppendLine();
            sb.AppendLine("// Helper: function has multiple different return values");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "hasMultipleReturnValues", ("funcId", "symbol")));
            sb.AppendLine("hasMultipleReturnValues(funcId) :-");
            sb.AppendLine("    functionReturn(funcId, ret1),");
            sb.AppendLine("    functionReturn(funcId, ret2),");
            sb.AppendLine("    returnValue(ret1, val1),");
            sb.AppendLine("    returnValue(ret2, val2),");
            sb.AppendLine("    ret1 != ret2,");
            sb.AppendLine("    val1 != val2.");
            sb.AppendLine();
            
            // Apply function summaries at call sites
            sb.AppendLine("// Apply function summaries at call sites");
            sb.AppendLine();
            
            sb.AppendLine("// Code after a call to a non-returning function is dead");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "codeAfterNonReturningCall", ("callSite", "symbol"), ("afterNode", "symbol"), ("line", "number"), ("col", "number")));
            sb.AppendLine();
            sb.AppendLine("codeAfterNonReturningCall(callSite, afterNode, line, col) :-");
            sb.AppendLine("    callEdge(callSite, targetFunc),");
            sb.AppendLine("    !alwaysReturns(targetFunc),");
            sb.AppendLine("    mayNotReturn(targetFunc),");
            sb.AppendLine("    edge(callSite, afterNode),");
            sb.AppendLine("    node(afterNode, _, line, col, _, _),");
            sb.AppendLine("    reachable(callSite).");
            sb.AppendLine();
            
            sb.AppendLine("// Propagate constant return values");
            sb.AppendLine("// If a function always returns a constant, its call site has that computed value");
            sb.AppendLine("computedValue(callSite, val) :-");
            sb.AppendLine("    callEdge(callSite, targetFunc),");
            sb.AppendLine("    constantReturn(targetFunc, val).");
            sb.AppendLine();
            
            // CFG reachability
            sb.AppendLine("// CFG Reachability: which nodes are reachable from entry points");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "reachable", ("n", "symbol")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "entryPoint", ("n", "symbol")));
            sb.AppendLine();
            sb.AppendLine("// Entry points are method declarations and standalone blocks");
            sb.AppendLine("entryPoint(n) :- node(n, \"MethodDeclaration\", _, _, _, _).");
            sb.AppendLine("entryPoint(n) :- node(n, \"ConstructorDeclaration\", _, _, _, _).");
            sb.AppendLine("entryPoint(n) :- node(n, \"SourceDocument\", _, _, _, _).");
            sb.AppendLine();
            sb.AppendLine("// A node is reachable if it's an entry point or reachable from a reachable node");
            sb.AppendLine("reachable(n) :- entryPoint(n).");
            sb.AppendLine("reachable(to) :- reachable(from), edge(from, to).");
            sb.AppendLine();
            
            // Function reachability
            sb.AppendLine("// Function Reachability");
            sb.AppendLine("// A function is reachable if it contains a reachable call site that targets it");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "reachableFunction", ("func", "symbol")));
            sb.AppendLine();
            sb.AppendLine("// Functions in Global scope or entry methods are reachable");
            sb.AppendLine("reachableFunction(func) :- function(func, \"Global\", _).");
            sb.AppendLine("reachableFunction(func) :- function(func, _, \"main\").");
            sb.AppendLine();
            sb.AppendLine("// A function is reachable if called from a reachable call site");
            sb.AppendLine("reachableFunction(targetFunc) :-");
            sb.AppendLine("    reachable(callSite),");
            sb.AppendLine("    callEdge(callSite, targetFunc).");
            sb.AppendLine();
            
            // Reaching definitions
            sb.AppendLine("// Reaching Definitions Analysis");
            sb.AppendLine("// Computes which definitions reach which program points");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "reaches", ("var", "symbol"), ("defNode", "symbol"), ("atNode", "symbol")));
            sb.AppendLine();
            sb.AppendLine("// A definition reaches itself");
            sb.AppendLine("reaches(var, defNode, defNode) :- def(var, defNode).");
            sb.AppendLine();
            sb.AppendLine("// A parameter definition reaches its declaration point");
            sb.AppendLine("reaches(var, paramNode, paramNode) :- param(var, paramNode).");
            sb.AppendLine();
            sb.AppendLine("// A definition reaches a successor node if there's an edge and no redefinition");
            sb.AppendLine("reaches(var, defNode, to) :-");
            sb.AppendLine("    reaches(var, defNode, from),");
            sb.AppendLine("    edge(from, to),");
            sb.AppendLine("    !def(var, to).");
            sb.AppendLine();
            
            // Live variables
            sb.AppendLine("// Live Variable Analysis");
            sb.AppendLine("// A variable is live at a point if its value may be used later");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "liveAfter", ("var", "symbol"), ("n", "symbol")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "liveBefore", ("var", "symbol"), ("n", "symbol")));
            sb.AppendLine();
            sb.AppendLine("// A variable is live after a node if it's used at a successor");
            sb.AppendLine("liveAfter(var, n) :- edge(n, succ), use(var, succ).");
            sb.AppendLine();
            sb.AppendLine("// A variable is live after a node if it's live before a successor and not redefined at successor");
            sb.AppendLine("liveAfter(var, n) :-");
            sb.AppendLine("    edge(n, succ),");
            sb.AppendLine("    liveBefore(var, succ),");
            sb.AppendLine("    !def(var, succ).");
            sb.AppendLine();
            sb.AppendLine("// A variable is live before a node if it's used at that node");
            sb.AppendLine("liveBefore(var, n) :- use(var, n).");
            sb.AppendLine();
            sb.AppendLine("// A variable is live before a node if it's live after and not defined at that node");
            sb.AppendLine("liveBefore(var, n) :-");
            sb.AppendLine("    liveAfter(var, n),");
            sb.AppendLine("    !def(var, n).");
            sb.AppendLine();
            
            // Unneeded assignments (dead stores)
            sb.AppendLine("// Dead Store Detection");
            sb.AppendLine("// ---------------------");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "unneededAssignment", ("var", "symbol"), ("defNode", "symbol"), ("line", "number"), ("col", "number")));
            sb.AppendLine();
            sb.AppendLine("// An assignment is unneeded if the variable is not live after the definition");
            sb.AppendLine("unneededAssignment(var, defNode, line, col) :-");
            sb.AppendLine("    def(var, defNode),");
            sb.AppendLine("    !liveAfter(var, defNode),");
            sb.AppendLine("    !param(var, defNode),  // exclude parameters");
            sb.AppendLine("    node(defNode, _, line, col, _, _).");
            sb.AppendLine();
            
            // Killed definitions (overwritten before use)
            sb.AppendLine("// Killed Definitions");
            sb.AppendLine("// A definition is killed if it's overwritten before any use");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "killedDef", ("var", "symbol"), ("defNode", "symbol"), ("killerNode", "symbol")));
            sb.AppendLine();
            sb.AppendLine("// A def is killed if all paths from it lead to another def before any use");
            sb.AppendLine("killedDef(var, defNode, killerNode) :-");
            sb.AppendLine("    def(var, defNode),");
            sb.AppendLine("    reaches(var, defNode, killerNode),");
            sb.AppendLine("    def(var, killerNode),");
            sb.AppendLine("    defNode != killerNode,");
            sb.AppendLine("    !usesBetween(var, defNode, killerNode).");
            sb.AppendLine();
            sb.AppendLine("// Helper: checks if a variable is used between two nodes");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "usesBetween", ("var", "symbol"), ("fromNode", "symbol"), ("toNode", "symbol")));
            sb.AppendLine("usesBetween(var, from, to) :-");
            sb.AppendLine("    reaches(var, from, useNode),");
            sb.AppendLine("    use(var, useNode),");
            sb.AppendLine("    pathExists(from, useNode, to).");
            sb.AppendLine();
            sb.AppendLine("// Helper: path exists from 'from' through 'via' to 'to'");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "pathExists", ("from", "symbol"), ("via", "symbol"), ("to", "symbol")));
            sb.AppendLine("pathExists(from, via, to) :-");
            sb.AppendLine("    edge(from, via),");
            sb.AppendLine("    reaches(_, from, to),");
            sb.AppendLine("    reaches(_, via, to).");
            sb.AppendLine();
            
            // Redundant assignment (overwritten on all paths without use)
            sb.AppendLine("// Redundant Assignment Detection");
            sb.AppendLine("// An assignment that's always overwritten before being used");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "redundantAssignment", ("var", "symbol"), ("defNode", "symbol"), ("line", "number"), ("col", "number")));
            sb.AppendLine();
            sb.AppendLine("redundantAssignment(var, defNode, line, col) :-");
            sb.AppendLine("    def(var, defNode),");
            sb.AppendLine("    !param(var, defNode),");
            sb.AppendLine("    alwaysKilledBeforeUse(var, defNode),");
            sb.AppendLine("    node(defNode, _, line, col, _, _).");
            sb.AppendLine();
            sb.AppendLine("// A definition is always killed before use if it never reaches any use");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "alwaysKilledBeforeUse", ("var", "symbol"), ("defNode", "symbol")));
            sb.AppendLine("alwaysKilledBeforeUse(var, defNode) :-");
            sb.AppendLine("    def(var, defNode),");
            sb.AppendLine("    !defReachesUse(var, defNode).");
            sb.AppendLine();
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "defReachesUse", ("var", "symbol"), ("defNode", "symbol")));
            sb.AppendLine("defReachesUse(var, defNode) :-");
            sb.AppendLine("    reaches(var, defNode, useNode),");
            sb.AppendLine("    use(var, useNode).");
            sb.AppendLine();
            
            // Unconsumed assignments (variable never used anywhere)
            sb.AppendLine("// Unconsumed Assignment Detection");
            sb.AppendLine("// Assignment where the variable is NEVER used in the entire program");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "unconsumedAssignment", ("var", "symbol"), ("defNode", "symbol"), ("line", "number"), ("col", "number")));
            sb.AppendLine();
            sb.AppendLine("// Helper: track which variables are ever used");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "varEverUsed", ("var", "symbol")));
            sb.AppendLine("varEverUsed(var) :- use(var, _).");
            sb.AppendLine();
            sb.AppendLine("// An assignment is unconsumed if the variable is never used anywhere");
            sb.AppendLine("unconsumedAssignment(var, defNode, line, col) :-");
            sb.AppendLine("    def(var, defNode),");
            sb.AppendLine("    !param(var, defNode),  // exclude parameters");
            sb.AppendLine("    !varEverUsed(var),     // variable is NEVER used");
            sb.AppendLine("    reachable(defNode),    // only report reachable code");
            sb.AppendLine("    node(defNode, _, line, col, _, _).");
            sb.AppendLine();
            sb.AppendLine("// Helper: variables that are written but never read (waste of computation)");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "writeOnlyVariable", ("var", "symbol")));
            sb.AppendLine("writeOnlyVariable(var) :-");
            sb.AppendLine("    def(var, _),");
            sb.AppendLine("    !varEverUsed(var),");
            sb.AppendLine("    !param(var, _).");
            sb.AppendLine();
            
            
            // Unreachable code
            sb.AppendLine("// Unreachable Code Detection");
            sb.AppendLine("// ---------------------------");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "unreachableNode", ("n", "symbol"), ("kind", "symbol"), ("line", "number"), ("col", "number")));
            sb.AppendLine();
            sb.AppendLine("unreachableNode(n, kind, line, col) :-");
            sb.AppendLine("    node(n, kind, line, col, _, _),");
            sb.AppendLine("    !reachable(n),");
            sb.AppendLine("    kind != \"SourceDocument\",  // Don't report root");
            sb.AppendLine("    kind != \"ParameterDeclaration\".  // Parameters are metadata");
            sb.AppendLine();
            
            // Code after return
            sb.AppendLine("// Code After Return Detection");
            sb.AppendLine("// Statements that follow a return in the same block");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "codeAfterReturn", ("n", "symbol"), ("kind", "symbol"), ("line", "number"), ("col", "number"), ("returnLine", "number")));
            sb.AppendLine();
            sb.AppendLine("codeAfterReturn(n, kind, line, col, retLine) :-");
            sb.AppendLine("    ret(retNode),");
            sb.AppendLine("    node(retNode, \"ReturnStatement\", retLine, _, _, _),");
            sb.AppendLine("    edge(retNode, n),");
            sb.AppendLine("    node(n, kind, line, col, _, _),");
            sb.AppendLine("    !node(n, \"BlockStatement\", _, _, _, _),  // Don't report block wrappers");
            sb.AppendLine("    line > retLine.");  // Code comes after the return in source
            sb.AppendLine();
            
            // Dead function detection
            sb.AppendLine("// Dead Function Detection");
            sb.AppendLine("// Functions that are never called");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "deadFunction", ("func", "symbol"), ("className", "symbol"), ("methodName", "symbol")));
            sb.AppendLine();
            sb.AppendLine("deadFunction(func, className, methodName) :-");
            sb.AppendLine("    function(func, className, methodName),");
            sb.AppendLine("    !reachableFunction(func),");
            sb.AppendLine("    className != \"Global\",  // Don't report global functions");
            sb.AppendLine("    methodName != \"main\".");  // Don't report entry points
            sb.AppendLine();
            
            // ========================================
            // SAFETY ANALYSIS
            // ========================================
            
            // ========================================
            // Constant Folding & Dead Code Analysis
            // ========================================
            
            sb.AppendLine("// ========================================");
            sb.AppendLine("// Constant Folding Analysis");
            sb.AppendLine("// ========================================");
            sb.AppendLine();
            
            // Compute constant values for expressions
            sb.AppendLine("// Computed constant values for expressions");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "computedValue", ("exprNode", "symbol"), ("value", "number")));
            sb.AppendLine();
            
            // Base case: constant literals have their own value
            sb.AppendLine("// Literal constants");
            sb.AppendLine("computedValue(n, val) :-");
            sb.AppendLine("    constantValue(n, valStr),");
            sb.AppendLine("    val = to_number(valStr).");
            sb.AppendLine();
            
            // Arithmetic operations
            sb.AppendLine("// Addition");
            sb.AppendLine("computedValue(expr, leftVal + rightVal) :-");
            sb.AppendLine("    binaryOp(expr, \"Add\", left, right),");
            sb.AppendLine("    computedValue(left, leftVal),");
            sb.AppendLine("    computedValue(right, rightVal).");
            sb.AppendLine();
            
            sb.AppendLine("// Subtraction");
            sb.AppendLine("computedValue(expr, leftVal - rightVal) :-");
            sb.AppendLine("    binaryOp(expr, \"Sub\", left, right),");
            sb.AppendLine("    computedValue(left, leftVal),");
            sb.AppendLine("    computedValue(right, rightVal).");
            sb.AppendLine();
            
            sb.AppendLine("// Multiplication");
            sb.AppendLine("computedValue(expr, leftVal * rightVal) :-");
            sb.AppendLine("    binaryOp(expr, \"Mul\", left, right),");
            sb.AppendLine("    computedValue(left, leftVal),");
            sb.AppendLine("    computedValue(right, rightVal).");
            sb.AppendLine();
            
            sb.AppendLine("// Division (avoid divide by zero in analysis)");
            sb.AppendLine("computedValue(expr, leftVal / rightVal) :-");
            sb.AppendLine("    binaryOp(expr, \"Div\", left, right),");
            sb.AppendLine("    computedValue(left, leftVal),");
            sb.AppendLine("    computedValue(right, rightVal),");
            sb.AppendLine("    rightVal != 0.");
            sb.AppendLine();
            
            sb.AppendLine("// Modulus");
            sb.AppendLine("computedValue(expr, leftVal % rightVal) :-");
            sb.AppendLine("    binaryOp(expr, \"Mod\", left, right),");
            sb.AppendLine("    computedValue(left, leftVal),");
            sb.AppendLine("    computedValue(right, rightVal),");
            sb.AppendLine("    rightVal != 0.");
            sb.AppendLine();
            
            // Comparison operations (return 1 for true, 0 for false)
            sb.AppendLine("// Comparisons - Greater Than");
            sb.AppendLine("computedValue(expr, 1) :-");
            sb.AppendLine("    binaryOp(expr, \"GreaterThan\", left, right),");
            sb.AppendLine("    computedValue(left, leftVal),");
            sb.AppendLine("    computedValue(right, rightVal),");
            sb.AppendLine("    leftVal > rightVal.");
            sb.AppendLine();
            
            sb.AppendLine("computedValue(expr, 0) :-");
            sb.AppendLine("    binaryOp(expr, \"GreaterThan\", left, right),");
            sb.AppendLine("    computedValue(left, leftVal),");
            sb.AppendLine("    computedValue(right, rightVal),");
            sb.AppendLine("    leftVal <= rightVal.");
            sb.AppendLine();
            
            sb.AppendLine("// Comparisons - Less Than");
            sb.AppendLine("computedValue(expr, 1) :-");
            sb.AppendLine("    binaryOp(expr, \"LessThan\", left, right),");
            sb.AppendLine("    computedValue(left, leftVal),");
            sb.AppendLine("    computedValue(right, rightVal),");
            sb.AppendLine("    leftVal < rightVal.");
            sb.AppendLine();
            
            sb.AppendLine("computedValue(expr, 0) :-");
            sb.AppendLine("    binaryOp(expr, \"LessThan\", left, right),");
            sb.AppendLine("    computedValue(left, leftVal),");
            sb.AppendLine("    computedValue(right, rightVal),");
            sb.AppendLine("    leftVal >= rightVal.");
            sb.AppendLine();
            
            sb.AppendLine("// Comparisons - Equal");
            sb.AppendLine("computedValue(expr, 1) :-");
            sb.AppendLine("    binaryOp(expr, \"Equal\", left, right),");
            sb.AppendLine("    computedValue(left, leftVal),");
            sb.AppendLine("    computedValue(right, rightVal),");
            sb.AppendLine("    leftVal = rightVal.");
            sb.AppendLine();
            
            sb.AppendLine("computedValue(expr, 0) :-");
            sb.AppendLine("    binaryOp(expr, \"Equal\", left, right),");
            sb.AppendLine("    computedValue(left, leftVal),");
            sb.AppendLine("    computedValue(right, rightVal),");
            sb.AppendLine("    leftVal != rightVal.");
            sb.AppendLine();
            
            sb.AppendLine("// Comparisons - Not Equal");
            sb.AppendLine("computedValue(expr, 1) :-");
            sb.AppendLine("    binaryOp(expr, \"NotEqual\", left, right),");
            sb.AppendLine("    computedValue(left, leftVal),");
            sb.AppendLine("    computedValue(right, rightVal),");
            sb.AppendLine("    leftVal != rightVal.");
            sb.AppendLine();
            
            sb.AppendLine("computedValue(expr, 0) :-");
            sb.AppendLine("    binaryOp(expr, \"NotEqual\", left, right),");
            sb.AppendLine("    computedValue(left, leftVal),");
            sb.AppendLine("    computedValue(right, rightVal),");
            sb.AppendLine("    leftVal = rightVal.");
            sb.AppendLine();
            
            // Logical operations
            sb.AppendLine("// Logical AND (&&): 0 if either operand is 0, else 1");
            sb.AppendLine("computedValue(expr, 0) :-");
            sb.AppendLine("    binaryOp(expr, \"LogicalAnd\", left, right),");
            sb.AppendLine("    computedValue(left, leftVal),");
            sb.AppendLine("    leftVal = 0.");
            sb.AppendLine();
            
            sb.AppendLine("computedValue(expr, 0) :-");
            sb.AppendLine("    binaryOp(expr, \"LogicalAnd\", left, right),");
            sb.AppendLine("    computedValue(right, rightVal),");
            sb.AppendLine("    rightVal = 0.");
            sb.AppendLine();
            
            sb.AppendLine("computedValue(expr, 1) :-");
            sb.AppendLine("    binaryOp(expr, \"LogicalAnd\", left, right),");
            sb.AppendLine("    computedValue(left, leftVal),");
            sb.AppendLine("    computedValue(right, rightVal),");
            sb.AppendLine("    leftVal != 0,");
            sb.AppendLine("    rightVal != 0.");
            sb.AppendLine();
            
            sb.AppendLine("// Logical OR (||): 1 if either operand is non-zero, else 0");
            sb.AppendLine("computedValue(expr, 1) :-");
            sb.AppendLine("    binaryOp(expr, \"LogicalOr\", left, right),");
            sb.AppendLine("    computedValue(left, leftVal),");
            sb.AppendLine("    leftVal != 0.");
            sb.AppendLine();
            
            sb.AppendLine("computedValue(expr, 1) :-");
            sb.AppendLine("    binaryOp(expr, \"LogicalOr\", left, right),");
            sb.AppendLine("    computedValue(right, rightVal),");
            sb.AppendLine("    rightVal != 0.");
            sb.AppendLine();
            
            sb.AppendLine("computedValue(expr, 0) :-");
            sb.AppendLine("    binaryOp(expr, \"LogicalOr\", left, right),");
            sb.AppendLine("    computedValue(left, leftVal),");
            sb.AppendLine("    computedValue(right, rightVal),");
            sb.AppendLine("    leftVal = 0,");
            sb.AppendLine("    rightVal = 0.");
            sb.AppendLine();
            
            // Bitwise operations
            sb.AppendLine("// Bitwise AND");
            sb.AppendLine("computedValue(expr, leftVal band rightVal) :-");
            sb.AppendLine("    binaryOp(expr, \"BitwiseAnd\", left, right),");
            sb.AppendLine("    computedValue(left, leftVal),");
            sb.AppendLine("    computedValue(right, rightVal).");
            sb.AppendLine();
            
            sb.AppendLine("// Bitwise OR");
            sb.AppendLine("computedValue(expr, leftVal bor rightVal) :-");
            sb.AppendLine("    binaryOp(expr, \"BitwiseOr\", left, right),");
            sb.AppendLine("    computedValue(left, leftVal),");
            sb.AppendLine("    computedValue(right, rightVal).");
            sb.AppendLine();
            
            sb.AppendLine("// Bitwise XOR");
            sb.AppendLine("computedValue(expr, leftVal bxor rightVal) :-");
            sb.AppendLine("    binaryOp(expr, \"BitwiseXor\", left, right),");
            sb.AppendLine("    computedValue(left, leftVal),");
            sb.AppendLine("    computedValue(right, rightVal).");
            sb.AppendLine();
            
            // Dead branch detection
            sb.AppendLine("// ========================================");
            sb.AppendLine("// Dead Branch Detection");
            sb.AppendLine("// ========================================");
            sb.AppendLine();
            
            sb.AppendLine("// Track branches with constant conditions");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "deadBranch", ("ifNode", "symbol"), ("branchBlock", "symbol"), ("conditionValue", "number"), ("line", "number"), ("col", "number")));
            sb.AppendLine();
            
            sb.AppendLine("// Dead then-branch: condition is always false (0)");
            sb.AppendLine("deadBranch(ifNode, thenBlock, condVal, line, col) :-");
            sb.AppendLine("    ifCondition(ifNode, predicate),");
            sb.AppendLine("    thenBranch(ifNode, thenBlock),");
            sb.AppendLine("    computedValue(predicate, condVal),");
            sb.AppendLine("    condVal = 0,");
            sb.AppendLine("    node(thenBlock, _, line, col, _, _).");
            sb.AppendLine();
            
            sb.AppendLine("// Dead else-branch: condition is always true (non-zero)");
            sb.AppendLine("deadBranch(ifNode, elseBlock, condVal, line, col) :-");
            sb.AppendLine("    ifCondition(ifNode, predicate),");
            sb.AppendLine("    elseBranch(ifNode, elseBlock),");
            sb.AppendLine("    computedValue(predicate, condVal),");
            sb.AppendLine("    condVal != 0,");
            sb.AppendLine("    node(elseBlock, _, line, col, _, _).");
            sb.AppendLine();
            
            // Constant condition warnings
            sb.AppendLine("// Constant condition warnings");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "constantCondition", ("ifNode", "symbol"), ("conditionValue", "number"), ("line", "number"), ("col", "number")));
            sb.AppendLine();
            
            sb.AppendLine("constantCondition(ifNode, condVal, line, col) :-");
            sb.AppendLine("    ifCondition(ifNode, predicate),");
            sb.AppendLine("    computedValue(predicate, condVal),");
            sb.AppendLine("    node(ifNode, _, line, col, _, _).");
            sb.AppendLine();
            
            // Dead loop detection
            sb.AppendLine("// Dead loop warnings");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "deadLoop", ("loopNode", "symbol"), ("conditionValue", "number"), ("line", "number"), ("col", "number")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "infiniteLoop", ("loopNode", "symbol"), ("conditionValue", "number"), ("line", "number"), ("col", "number")));
            sb.AppendLine();
            
            sb.AppendLine("// Dead loop: condition is always false, body never executes");
            sb.AppendLine("deadLoop(loopNode, condVal, line, col) :-");
            sb.AppendLine("    loopCondition(loopNode, predicate),");
            sb.AppendLine("    computedValue(predicate, condVal),");
            sb.AppendLine("    condVal = 0,");
            sb.AppendLine("    node(loopNode, _, line, col, _, _).");
            sb.AppendLine();
            
            sb.AppendLine("// Infinite loop: condition is always true (warning, not necessarily error)");
            sb.AppendLine("infiniteLoop(loopNode, condVal, line, col) :-");
            sb.AppendLine("    loopCondition(loopNode, predicate),");
            sb.AppendLine("    computedValue(predicate, condVal),");
            sb.AppendLine("    condVal != 0,");
            sb.AppendLine("    node(loopNode, _, line, col, _, _).");
            sb.AppendLine();
            
            // Divide-by-zero analysis
            sb.AppendLine("// ========================================");
            sb.AppendLine("// Divide-by-Zero Safety Analysis");
            sb.AppendLine("// ========================================");
            sb.AppendLine();
            
            // Track which variables/expressions may be zero
            sb.AppendLine("// Track which variables may be zero");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "mayBeZero", ("var", "symbol"), ("atNode", "symbol")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "cannotBeZero", ("var", "symbol"), ("atNode", "symbol")));
            sb.AppendLine();
            
            // A variable may be zero if it reaches a definition that assigns zero
            sb.AppendLine("// A variable may be zero if assigned from a zero constant");
            sb.AppendLine("mayBeZero(var, atNode) :-");
            sb.AppendLine("    def(var, defNode),");
            sb.AppendLine("    edge(defNode, zeroNode),");
            sb.AppendLine("    constantZero(zeroNode),");
            sb.AppendLine("    reaches(var, defNode, atNode).");
            sb.AppendLine();
            
            // Propagate non-zero constraints from comparisons
            sb.AppendLine("// In then-branch of 'if (var > 0)', var cannot be zero");
            sb.AppendLine("cannotBeZero(var, inNode) :-");
            sb.AppendLine("    comparison(compNode, var, \"GreaterThan\", constNode),");
            sb.AppendLine("    constantZero(constNode),");
            sb.AppendLine("    ifCondition(ifNode, compNode),");
            sb.AppendLine("    thenBranch(ifNode, thenBlock),");
            sb.AppendLine("    reaches(var, _, inNode),");
            sb.AppendLine("    reachable(inNode),");
            sb.AppendLine("    edge(thenBlock, inNode).");
            sb.AppendLine();
            
            sb.AppendLine("// In then-branch of 'if (var != 0)', var cannot be zero");
            sb.AppendLine("cannotBeZero(var, inNode) :-");
            sb.AppendLine("    comparison(compNode, var, \"NotEqual\", constNode),");
            sb.AppendLine("    constantZero(constNode),");
            sb.AppendLine("    ifCondition(ifNode, compNode),");
            sb.AppendLine("    thenBranch(ifNode, thenBlock),");
            sb.AppendLine("    reaches(var, _, inNode),");
            sb.AppendLine("    reachable(inNode),");
            sb.AppendLine("    edge(thenBlock, inNode).");
            sb.AppendLine();
            
            sb.AppendLine("// In else-branch of 'if (var > 0)', var may be <= 0 (can be zero)");
            sb.AppendLine("mayBeZero(var, inNode) :-");
            sb.AppendLine("    comparison(compNode, var, \"GreaterThan\", constNode),");
            sb.AppendLine("    constantZero(constNode),");
            sb.AppendLine("    ifCondition(ifNode, compNode),");
            sb.AppendLine("    elseBranch(ifNode, elseBlock),");
            sb.AppendLine("    reaches(var, _, inNode),");
            sb.AppendLine("    reachable(inNode),");
            sb.AppendLine("    edge(elseBlock, inNode).");
            sb.AppendLine();
            
            sb.AppendLine("// In else-branch of 'if (var != 0)', var must be zero");
            sb.AppendLine("mayBeZero(var, inNode) :-");
            sb.AppendLine("    comparison(compNode, var, \"NotEqual\", constNode),");
            sb.AppendLine("    constantZero(constNode),");
            sb.AppendLine("    ifCondition(ifNode, compNode),");
            sb.AppendLine("    elseBranch(ifNode, elseBlock),");
            sb.AppendLine("    reaches(var, _, inNode),");
            sb.AppendLine("    reachable(inNode),");
            sb.AppendLine("    edge(elseBlock, inNode).");
            sb.AppendLine();
            
            // Detect unsafe divisions
            sb.AppendLine("// Divide-by-zero detection");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "divideByZeroUnsafe", ("divExpr", "symbol"), ("divisor", "symbol"), ("line", "number"), ("col", "number")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "divideByZeroPossiblyUnsafe", ("divExpr", "symbol"), ("divisor", "symbol"), ("line", "number"), ("col", "number")));
            sb.AppendLine();
            
            sb.AppendLine("// Provably unsafe: divisor is definitely zero");
            sb.AppendLine("divideByZeroUnsafe(divExpr, divisor, line, col) :-");
            sb.AppendLine("    division(divExpr, _, divisor),");
            sb.AppendLine("    constantZero(divisor),");
            sb.AppendLine("    reachable(divExpr),");
            sb.AppendLine("    node(divExpr, _, line, col, _, _).");
            sb.AppendLine();
            
            sb.AppendLine("// Provably unsafe: divisor variable is assigned zero and reaches division");
            sb.AppendLine("divideByZeroUnsafe(divExpr, divisor, line, col) :-");
            sb.AppendLine("    division(divExpr, _, divisor),");
            sb.AppendLine("    use(var, divisor),");
            sb.AppendLine("    def(var, defNode),");
            sb.AppendLine("    edge(defNode, zeroNode),");
            sb.AppendLine("    constantZero(zeroNode),");
            sb.AppendLine("    reaches(var, defNode, divisor),");
            sb.AppendLine("    !cannotBeZero(var, divisor),");
            sb.AppendLine("    reachable(divExpr),");
            sb.AppendLine("    node(divExpr, _, line, col, _, _).");
            sb.AppendLine();
            
            sb.AppendLine("// Possibly unsafe: divisor may be zero");
            sb.AppendLine("divideByZeroPossiblyUnsafe(divExpr, divisor, line, col) :-");
            sb.AppendLine("    division(divExpr, _, divisor),");
            sb.AppendLine("    use(var, divisor),");
            sb.AppendLine("    mayBeZero(var, divisor),");
            sb.AppendLine("    !cannotBeZero(var, divisor),");
            sb.AppendLine("    !divideByZeroUnsafe(divExpr, divisor, _, _),  // Don't double-report");
            sb.AppendLine("    reachable(divExpr),");
            sb.AppendLine("    node(divExpr, _, line, col, _, _).");
            sb.AppendLine();
            
            // Null dereference analysis
            sb.AppendLine("// ========================================");
            sb.AppendLine("// Null Dereference Safety Analysis");
            sb.AppendLine("// ========================================");
            sb.AppendLine();
            
            // Track which variables may be null
            sb.AppendLine("// Track which variables may be null");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "mayBeNull", ("var", "symbol"), ("atNode", "symbol")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "cannotBeNull", ("var", "symbol"), ("atNode", "symbol")));
            sb.AppendLine();
            
            // A variable may be null if it reaches a definition that assigns null
            sb.AppendLine("// A variable may be null if assigned from a null constant");
            sb.AppendLine("mayBeNull(var, atNode) :-");
            sb.AppendLine("    def(var, defNode),");
            sb.AppendLine("    edge(defNode, nullNode),");
            sb.AppendLine("    constantNull(nullNode),");
            sb.AppendLine("    reaches(var, defNode, atNode).");
            sb.AppendLine();
            
            // Propagate non-null constraints from comparisons
            sb.AppendLine("// In then-branch of 'if (ptr != null)', ptr cannot be null");
            sb.AppendLine("cannotBeNull(var, inNode) :-");
            sb.AppendLine("    comparison(compNode, var, \"NotEqual\", constNode),");
            sb.AppendLine("    constantNull(constNode),");
            sb.AppendLine("    ifCondition(ifNode, compNode),");
            sb.AppendLine("    thenBranch(ifNode, thenBlock),");
            sb.AppendLine("    reaches(var, _, inNode),");
            sb.AppendLine("    reachable(inNode),");
            sb.AppendLine("    edge(thenBlock, inNode).");
            sb.AppendLine();
            
            sb.AppendLine("// In else-branch of 'if (ptr != null)', ptr must be null");
            sb.AppendLine("mayBeNull(var, inNode) :-");
            sb.AppendLine("    comparison(compNode, var, \"NotEqual\", constNode),");
            sb.AppendLine("    constantNull(constNode),");
            sb.AppendLine("    ifCondition(ifNode, compNode),");
            sb.AppendLine("    elseBranch(ifNode, elseBlock),");
            sb.AppendLine("    reaches(var, _, inNode),");
            sb.AppendLine("    reachable(inNode),");
            sb.AppendLine("    edge(elseBlock, inNode).");
            sb.AppendLine();
            
            sb.AppendLine("// In then-branch of 'if (ptr == null)', ptr must be null");
            sb.AppendLine("mayBeNull(var, inNode) :-");
            sb.AppendLine("    comparison(compNode, var, \"Equal\", constNode),");
            sb.AppendLine("    constantNull(constNode),");
            sb.AppendLine("    ifCondition(ifNode, compNode),");
            sb.AppendLine("    thenBranch(ifNode, thenBlock),");
            sb.AppendLine("    reaches(var, _, inNode),");
            sb.AppendLine("    reachable(inNode),");
            sb.AppendLine("    edge(thenBlock, inNode).");
            sb.AppendLine();
            
            sb.AppendLine("// In else-branch of 'if (ptr == null)', ptr cannot be null");
            sb.AppendLine("cannotBeNull(var, inNode) :-");
            sb.AppendLine("    comparison(compNode, var, \"Equal\", constNode),");
            sb.AppendLine("    constantNull(constNode),");
            sb.AppendLine("    ifCondition(ifNode, compNode),");
            sb.AppendLine("    elseBranch(ifNode, elseBlock),");
            sb.AppendLine("    reaches(var, _, inNode),");
            sb.AppendLine("    reachable(inNode),");
            sb.AppendLine("    edge(elseBlock, inNode).");
            sb.AppendLine();
            
            // After 'if (ptr == null) return;', everything after is non-null
            sb.AppendLine("// After 'if (ptr == null) return;', ptr cannot be null in subsequent code");
            sb.AppendLine("cannotBeNull(var, afterNode) :-");
            sb.AppendLine("    comparison(compNode, var, \"Equal\", constNode),");
            sb.AppendLine("    constantNull(constNode),");
            sb.AppendLine("    ifCondition(ifNode, compNode),");
            sb.AppendLine("    thenBranch(ifNode, thenBlock),");
            sb.AppendLine("    edge(thenBlock, retNode),");
            sb.AppendLine("    ret(retNode),");
            sb.AppendLine("    edge(ifNode, afterNode),");
            sb.AppendLine("    reaches(var, _, afterNode),");
            sb.AppendLine("    reachable(afterNode).");
            sb.AppendLine();
            
            // Detect unsafe dereferences
            sb.AppendLine("// Null dereference detection");
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "nullDereferenceUnsafe", ("derefNode", "symbol"), ("var", "symbol"), ("line", "number"), ("col", "number")));
            sb.AppendLine(DatalogSyntax.DeclareRelation(_dialect, "nullDereferencePossiblyUnsafe", ("derefNode", "symbol"), ("var", "symbol"), ("line", "number"), ("col", "number")));
            sb.AppendLine();
            
            sb.AppendLine("// Provably unsafe: dereferencing a variable that's definitely null");
            sb.AppendLine("nullDereferenceUnsafe(derefNode, var, line, col) :-");
            sb.AppendLine("    dereference(derefNode, var),");
            sb.AppendLine("    def(var, defNode),");
            sb.AppendLine("    edge(defNode, nullNode),");
            sb.AppendLine("    constantNull(nullNode),");
            sb.AppendLine("    reaches(var, defNode, derefNode),");
            sb.AppendLine("    !cannotBeNull(var, derefNode),");
            sb.AppendLine("    reachable(derefNode),");
            sb.AppendLine("    node(derefNode, _, line, col, _, _).");
            sb.AppendLine();
            
            sb.AppendLine("// Possibly unsafe: dereferencing a variable that may be null");
            sb.AppendLine("nullDereferencePossiblyUnsafe(derefNode, var, line, col) :-");
            sb.AppendLine("    dereference(derefNode, var),");
            sb.AppendLine("    mayBeNull(var, derefNode),");
            sb.AppendLine("    !cannotBeNull(var, derefNode),");
            sb.AppendLine("    !nullDereferenceUnsafe(derefNode, var, _, _),  // Don't double-report");
            sb.AppendLine("    reachable(derefNode),");
            sb.AppendLine("    node(derefNode, _, line, col, _, _).");
            sb.AppendLine();
            
            // Output relations
            sb.AppendLine("// Output Relations");
            sb.AppendLine("// ----------------");
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "unneededAssignment"));
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "redundantAssignment"));
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "unconsumedAssignment"));
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "writeOnlyVariable"));
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "unreachableNode"));
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "codeAfterReturn"));
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "deadFunction"));
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "computedValue"));
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "deadBranch"));
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "constantCondition"));
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "deadLoop"));
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "infiniteLoop"));
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "divideByZeroUnsafe"));
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "divideByZeroPossiblyUnsafe"));
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "nullDereferenceUnsafe"));
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "nullDereferencePossiblyUnsafe"));
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "reachableFunction"));
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "callEdge"));
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "reachable"));
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "reaches"));
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "liveAfter"));
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "liveBefore"));
            sb.AppendLine();
            sb.AppendLine("// Function Summary Outputs");
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "alwaysReturns"));
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "mayNotReturn"));
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "hasSideEffects"));
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "constantReturn"));
            sb.AppendLine(DatalogSyntax.DeclareOutput(_dialect, "codeAfterNonReturningCall"));
            sb.AppendLine();
            
            
            return sb.ToString();
        }
    }
}
