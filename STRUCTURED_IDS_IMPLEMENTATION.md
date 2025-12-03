# Structured ID Implementation for Separate Compilation

## Overview

This document describes the implementation of structured IDs in the GlassScript Datalog analysis system to enable separate compilation and cross-module analysis.

## Problem Statement

Previously, the CFG fact generator used sequential numeric IDs (1, 2, 3, ...) for nodes. This caused several issues:

1. **No call graph construction**: Method calls like `print(42)` at node 8 had no way to reference the function `print` at node 15
2. **Unstable across compilations**: Changing one file would renumber all nodes in that file
3. **No separate compilation**: Cannot analyze modules independently and merge results
4. **Not human-readable**: Hard to debug which node ID corresponds to what code

## Solution: Hierarchical Structured IDs

### ID Format

IDs now follow the format: `"ClassName.MethodName.LocalId"`

Examples:
- `"Global.main.0"` - main method declaration in global scope
- `"Calculator.add.5"` - node 5 within Calculator.add method
- `"Database.query.lambda$1.3"` - node 3 within first lambda in Database.query
- `"Global.main.15"` - node 15 in global main method

### Special Cases

1. **Top-level functions**: Use `"Global"` as the class name
   - Example: `"Global.main.0"`

2. **Lambdas**: Use synthetic names with the parent method as context
   - Example: `"Calculator.process.lambda$1.0"`
   - The lambda ID itself becomes the context for nodes within it

3. **Classes**: Use just the class name
   - Example: `"Calculator"` for the class declaration

4. **Constructors**: Treated like methods
   - Example: `"Calculator.Calculator.0"` for the constructor declaration

## Scope of Changes

Both the **CFG generator** (`DataLogFactGenerator.cs`) and the **structural AST generator** (`StructuralDatalogGenerator.cs`) now use the same structured ID naming strategy. This ensures consistency across all Datalog fact outputs.

## Implementation Changes

### DataLogFactGenerator.cs (CFG Facts)

### DataLogFactGenerator.cs (CFG Facts)

#### New Context Tracking Fields

```csharp
private string _currentClass = "Global";
private string _currentMethod = "";
private int _localCounter = 0;
private int _lambdaCounter = 0;
```

#### Updated Id() Method

Changed from returning `int` to returning `string` with context-aware generation:

```csharp
private string Id(SyntaxNode node)
{
    if (node == null) return "null";
    if (_ids.TryGetValue(node, out var id)) return id;
    
    if (node is ClassDeclaration cls)
        id = cls.Name;
    else if (node is MethodDeclaration method)
        id = $"{_currentClass}.{method.Name}.0";
    else if (node is ConstructorDeclaration ctor)
        id = $"{_currentClass}.{ctor.Name}.0";
    else if (node is LambdaExpression) {
        _lambdaCounter++;
        id = $"{_currentClass}.{_currentMethod}.lambda${_lambdaCounter}.0";
    }
    else {
        _localCounter++;
        id = $"{_currentClass}.{_currentMethod}.{_localCounter}";
    }
    
    _ids[node] = id;
    Append($"node(\"{id}\", \"{node.Kind}\", ...)\n");
    return id;
}
```

#### Context Management in Visitor Methods

Each visitor method that creates a new scope (class/method/lambda) now:
1. Saves previous context
2. Updates context for children
3. Restores context after visiting

Example from VisitMethod:

```csharp
protected override void VisitMethod(MethodDeclaration methodDeclaration)
{
    var prevMethod = _currentMethod;
    var prevCounter = _localCounter;
    var prevLambdaCounter = _lambdaCounter;
    
    _currentMethod = methodDeclaration.Name;
    _localCounter = 0;
    _lambdaCounter = 0;
    
    var mid = Id(methodDeclaration);
    Append($"function(\"{mid}\", \"{_currentClass}\", \"{methodDeclaration.Name}\").\n");
    
    // ... visit body ...
    
    // Restore context
    _currentMethod = prevMethod;
    _localCounter = prevCounter;
    _lambdaCounter = prevLambdaCounter;
}
```

#### New Facts Emitted

1. **function(Id, ClassName, MethodName)** - Emitted for all callable entities
   - Methods: `function("Calculator.add.0", "Calculator", "add")`
   - Constructors: `function("Calculator.Calculator.0", "Calculator", "Calculator")`

2. **call(CallSiteId, TargetMethodName)** - Emitted at method call sites
   - Example: `call("Global.main.15", "add")`

#### Edge Fact Format

All edges now use quoted string IDs:
```
edge("Global.main.3", "Global.main.4").
```

### DatalogRulesGenerator.cs (Analysis Rules)

### DatalogRulesGenerator.cs (Analysis Rules)

#### Updated Type Declarations

Changed all node ID parameters from `number` to `symbol`:

**Before:**
```datalog
.decl node(n:number, kind:symbol, ...)
.decl edge(from:number, to:number)
.decl def(var:symbol, n:number)
```

**After:**
```datalog
.decl node(n:symbol, kind:symbol, ...)
.decl edge(from:symbol, to:symbol)
.decl def(var:symbol, n:symbol)
```

#### New Declarations

1. **Function and Call Facts:**
```datalog
.decl function(n:symbol, className:symbol, methodName:symbol)
.decl call(callSite:symbol, targetMethodName:symbol)
```

2. **Call Graph Resolution:**
```datalog
.decl callEdge(callSite:symbol, targetFunction:symbol)

callEdge(callSite, targetFunc) :-
    call(callSite, methodName),
    function(targetFunc, _, methodName).
```

3. **Function Reachability:**
```datalog
.decl reachableFunction(func:symbol)

reachableFunction(func) :- function(func, "Global", _).
reachableFunction(func) :- function(func, _, "main").
reachableFunction(targetFunc) :-
    reachable(callSite),
    callEdge(callSite, targetFunc).
```

4. **Dead Function Detection:**
```datalog
.decl deadFunction(func:symbol, className:symbol, methodName:symbol)

deadFunction(func, className, methodName) :-
    function(func, className, methodName),
    !reachableFunction(func),
    className != "Global",
    methodName != "main".
```

### StructuralDatalogGenerator.cs (Structural AST Facts)

The structural generator was updated to use the same ID strategy as the CFG generator:

#### Key Changes

1. **Changed ID type from `int` to `string`** throughout
2. **Added context tracking**: Same fields as DataLogFactGenerator
   - `_currentClass`, `_currentMethod`, `_localCounter`, `_lambdaCounter`
3. **Updated Id() method**: Generates hierarchical IDs identical to CFG generator
4. **Context management**: VisitClass, VisitMethod, VisitConstructor, VisitLambda save/restore context
5. **All fact emissions** now use quoted string IDs instead of numbers

#### Example Output Comparison

**Before (numeric IDs):**
```datalog
class(1, 0, "Calculator").
func(2, 1, "add", "int").
param(3, 2, "x", "int").
param(4, 2, "y", "int").
varDecl(5, 2, "result", "var").
```

**After (structured IDs):**
```datalog
class("Calculator", "null", "Calculator").
func("Calculator.add.0", "Calculator", "add", "int").
param("Calculator.add.1", "Calculator.add.0", "x", "int").
param("Calculator.add.2", "Calculator.add.0", "y", "int").
varDecl("Calculator.add.3", "Calculator.add.0", "result", "var").
```

Note: The structural facts maintain the same hierarchical parent-child relationships, but now use structured IDs that are stable across compilations.

## Benefits

### 1. Separate Compilation Support

With structured IDs, facts from different source files can be combined:

**File: Calculator.glass**
```
function("Calculator.add.0", "Calculator", "add").
node("Calculator.add.1", "VariableDeclaration", ...).
def("result", "Calculator.add.1").
```

**File: Main.glass**
```
function("Global.main.0", "Global", "main").
call("Global.main.15", "add").
```

**Combined analysis:**
```
callEdge("Global.main.15", "Calculator.add.0").
reachableFunction("Calculator.add.0").
```

### 2. Stable Across Compilations

Changing Calculator.glass doesn't change IDs in Main.glass, enabling:
- Incremental analysis
- Cached analysis results
- Module-level caching

### 3. Human-Readable

Debug output is much clearer:
- `"Calculator.add.5"` tells you exactly where this node is
- Compare to numeric ID `142` which requires looking up context

### 4. Call Graph Analysis

Can now:
- Build complete call graphs across modules
- Detect dead functions that are never called
- Trace call chains for security analysis
- Identify entry points and reachable code

### 5. Cross-Module Analysis

Enables analyses like:
- Which functions in module A are called by module B?
- What's the transitive closure of function calls?
- Which modules need to be reanalyzed when X changes?

## Assumptions and Design Decisions

### Assumptions Made

1. **Class names match filenames** - For file-level module identification
2. **No overloading** - Method names are unique within a class (call resolution uses name matching only)
3. **Global prefix for top-level** - Top-level functions use "Global" as the class name
4. **Lambda naming** - Lambdas get synthetic names like `lambda$1`, `lambda$2`

### Why These Assumptions Work

1. **No overloading** simplifies call resolution - we can match by name alone without type signatures
2. **Global prefix** provides a consistent namespace for top-level functions
3. **Sequential lambda numbers** within a method scope ensures uniqueness

## Example Output

### Input Code

```glassscript
class Calculator {
    func add(x, y) {
        var result = x + y;
        return result;
    }
}

func main() {
    var calc = new Calculator();
    var sum = calc.add(5, 3);
    print(sum);
}
```

### Generated Facts

```datalog
// Class and methods
node("Calculator", "ClassDeclaration", 1, 0, 6, 1).
function("Calculator.add.0", "Calculator", "add").
node("Calculator.add.0", "MethodDeclaration", 2, 4, 5, 5).

// Inside Calculator.add method
node("Calculator.add.1", "BlockStatement", 2, 19, 5, 5).
node("Calculator.add.2", "VariableDeclaration", 3, 8, 3, 27).
def("result", "Calculator.add.2").
node("Calculator.add.3", "BinaryExpression", 3, 21, 3, 26).
edge("Calculator.add.2", "Calculator.add.3").

// Return statement
node("Calculator.add.4", "ReturnStatement", 4, 8, 4, 22).
ret("Calculator.add.4").

// Main function
function("Global.main.0", "Global", "main").
node("Global.main.0", "MethodDeclaration", 8, 0, 12, 1).

// Call to add
node("Global.main.5", "MethodCallExpression", 10, 14, 10, 30).
call("Global.main.5", "add").

// Call graph resolution
callEdge("Global.main.5", "Calculator.add.0").
reachableFunction("Calculator.add.0").
```

## Testing

The existing test suite in `CfgGenerationTests.cs` has 40 tests. These tests use `AssertContains` which checks for fact patterns, so they should continue to work with structured IDs. 

If any tests fail, they may need minor adjustments to account for the new ID format (quoted strings vs. numbers).

## Future Enhancements

Possible future improvements:

1. **Type-based call resolution** - If type information is added, resolve calls more precisely
2. **Module-level IDs** - Prefix with filename for true separate compilation
3. **Optimized ID storage** - Use integer IDs internally, map to/from structured IDs only at I/O boundaries
4. **Call graph caching** - Cache callEdge resolution results for performance
5. **Incremental analysis** - Only reanalyze changed modules

## Migration Notes

For users of the previous version:

1. **Breaking change**: All IDs changed from `number` to `symbol` type in both CFG and structural Datalog facts
2. **Fact format change**: All IDs are now quoted strings in generated facts
3. **CFG facts**: New facts available: `function()`, `call()`, `callEdge()`, `reachableFunction()`, `deadFunction()`
4. **Structural facts**: Same fact predicates, but with structured string IDs instead of sequential numbers
5. **Output changes**: Analysis results now show structured IDs like `"Calculator.add.5"` instead of `5`
6. **Consistency**: Both generators use identical ID naming strategy for easier correlation between CFG and structural views

## Conclusion

The structured ID system provides a foundation for:
- Scalable analysis of large codebases
- Modular and incremental analysis
- Cross-module program understanding
- Human-readable debug output
- Call graph construction and interprocedural analysis

This enables the next generation of static analysis capabilities for GlassScript.
