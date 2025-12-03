# ID Naming Consistency Across Generators

## Overview

Both the CFG generator (`DataLogFactGenerator`) and the structural AST generator (`StructuralDatalogGenerator`) now use **identical ID naming strategies**. This ensures that the same AST node has the same ID in both outputs, making it easy to correlate CFG facts with structural facts.

## Unified ID Format

Both generators use: `"ClassName.MethodName.LocalId"`

### Examples

| Context | ID Format | Example |
|---------|-----------|---------|
| Class declaration | `"ClassName"` | `"Calculator"` |
| Method declaration | `"ClassName.MethodName.0"` | `"Calculator.add.0"` |
| Node in method | `"ClassName.MethodName.N"` | `"Calculator.add.5"` |
| Constructor | `"ClassName.CtorName.0"` | `"Calculator.Calculator.0"` |
| Top-level function | `"Global.FuncName.N"` | `"Global.main.0"` |
| Lambda | `"ClassName.MethodName.lambda$N.0"` | `"Calculator.process.lambda$1.0"` |
| Node in lambda | `"ClassName.MethodName.lambda$N.M"` | `"Calculator.process.lambda$1.3"` |

## Benefits of Consistency

### 1. Easy Cross-Reference

The same node has the same ID in both outputs:

**CFG facts:**
```datalog
node("Calculator.add.3", "BinaryExpression", 5, 8, 5, 17).
edge("Calculator.add.2", "Calculator.add.3").
use("x", "Calculator.add.3").
```

**Structural facts:**
```datalog
arithmetic("Calculator.add.3", "Calculator.add.0", "+").
leftOperand("Calculator.add.4", "Calculator.add.3").
rightOperand("Calculator.add.5", "Calculator.add.3").
```

You can now correlate these facts: node `"Calculator.add.3"` is a `BinaryExpression` in the CFG and an `arithmetic` operation in the structural view.

### 2. Unified Queries

Write Datalog queries that combine both CFG and structural facts:

```datalog
// Find arithmetic operations in unreachable code
unreachableArithmetic(id, op) :-
    arithmetic(id, _, op),
    !reachable(id).
```

This query works because both `arithmetic()` (structural) and `reachable()` (CFG) use the same IDs.

### 3. Consistent Debugging

When debugging, you see the same ID regardless of which view you're using:
- CFG view shows: `edge("Calculator.add.3", "Calculator.add.4")`
- Structural view shows: `leftOperand("Calculator.add.4", "Calculator.add.3")`
- Both refer to the same nodes

## Implementation Details

### Shared Context Tracking

Both generators maintain:
```csharp
private string _currentClass = "Global";
private string _currentMethod = "";
private int _localCounter = 0;
private int _lambdaCounter = 0;
```

### Shared Id() Logic

Both use identical logic to generate IDs:
```csharp
private string Id(SyntaxNode node)
{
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
    // ...
}
```

### Shared Context Management

Both generators save/restore context when entering/exiting scopes:
```csharp
protected override void VisitMethod(MethodDeclaration methodDeclaration)
{
    var prevMethod = _currentMethod;
    var prevCounter = _localCounter;
    var prevLambdaCounter = _lambdaCounter;
    
    _currentMethod = methodDeclaration.Name;
    _localCounter = 0;
    _lambdaCounter = 0;
    
    // ... visit children ...
    
    _currentMethod = prevMethod;
    _localCounter = prevCounter;
    _lambdaCounter = prevLambdaCounter;
}
```

## Example: Correlating Facts

### Input Code
```glassscript
class Calculator {
    func add(x, y) {
        return x + y;
    }
}
```

### CFG Facts
```datalog
function("Calculator.add.0", "Calculator", "add").
param("x", "Calculator.add.0").
param("y", "Calculator.add.0").
node("Calculator.add.1", "BlockStatement", 2, 19, 4, 5).
node("Calculator.add.2", "ReturnStatement", 3, 8, 3, 21).
node("Calculator.add.3", "BinaryExpression", 3, 15, 3, 20).
use("x", "Calculator.add.3").
use("y", "Calculator.add.3").
edge("Calculator.add.2", "Calculator.add.3").
ret("Calculator.add.2").
```

### Structural Facts
```datalog
class("Calculator", "null", "Calculator").
func("Calculator.add.0", "Calculator", "add", "void").
param("Calculator.add.1", "Calculator.add.0", "x", "").
param("Calculator.add.2", "Calculator.add.0", "y", "").
block("Calculator.add.3", "Calculator.add.0").
arithmetic("Calculator.add.4", "Calculator.add.0", "+").
leftOperand("Calculator.add.5", "Calculator.add.4").
rightOperand("Calculator.add.6", "Calculator.add.4").
identifier("Calculator.add.5", "Calculator.add.4", "x").
identifier("Calculator.add.6", "Calculator.add.4", "y").
```

### Unified Query Example

Find all methods that perform arithmetic and are reachable:

```datalog
.decl reachableArithmeticMethod(method:symbol, className:symbol, methodName:symbol)

reachableArithmeticMethod(method, className, methodName) :-
    function(method, className, methodName),
    reachable(method),
    arithmetic(arithNode, method, _).
```

Result: `reachableArithmeticMethod("Calculator.add.0", "Calculator", "add")`

## Testing Consistency

To verify that both generators produce consistent IDs, you can check:

```csharp
var cfgGen = new DataLogFactGenerator();
var structuralGen = new StructuralDatalogGenerator();

var cfgFacts = cfgGen.Generate(ast);
var structuralFacts = structuralGen.Generate(ast);

// The same node should have the same ID in both outputs
// E.g., searching for "Calculator.add.3" should find it in both
```

## Conclusion

The unified ID naming strategy ensures that:
1. **Readability**: IDs are self-documenting and human-readable
2. **Consistency**: Same node = same ID across all outputs
3. **Composability**: Facts from different generators can be combined in queries
4. **Stability**: IDs remain stable across separate compilations
5. **Debuggability**: Easy to trace nodes across different views

This makes the entire analysis infrastructure more coherent and easier to work with.
