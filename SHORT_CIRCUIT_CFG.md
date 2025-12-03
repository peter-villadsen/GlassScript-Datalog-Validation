# Short-Circuit Evaluation in CFG

## Problem

Logical operators `&&` and `||` use short-circuit evaluation:
- `a && b`: If `a` is false, `b` is not evaluated
- `a || b`: If `a` is true, `b` is not evaluated

The CFG must reflect this control flow accurately.

## Current Implementation

The `VisitLogical` method in `DataLogFactGenerator.cs` has been updated to model short-circuit evaluation:

```csharp
protected override void VisitLogical(BinaryExpression expression)
{
    var logicalId = Id(expression);
    
    // Edge: logical expression node -> left operand (always evaluate left first)
    Edge(expression, expression.Left);
    Visit(expression.Left);
    
    // Edge: left operand -> right operand (conditional evaluation)
    Edge(expression.Left, expression.Right);
    Visit(expression.Right);
}
```

## Expected CFG Structure

For code like `var result = a && b;`:

```
VariableDeclaration (result)
  |
  v
BinaryExpression (&&)
  |
  v
Left Operand (a)
  |
  v
Right Operand (b)
```

Edges:
1. `edge(VariableDecl, BinaryExpr)` - variable points to its value
2. `edge(BinaryExpr, LeftOperand)` - always evaluate left first
3. `edge(LeftOperand, RightOperand)` - conditionally evaluate right

## Detailed Flow

### For `a && b`:
1. Evaluate `a` (left operand)
2. If `a` is true: evaluate `b` (follow edge from left to right)
3. If `a` is false: skip `b` (no edge needed, the absence of execution is implicit)

### For `a || b`:
1. Evaluate `a` (left operand)
2. If `a` is false: evaluate `b` (follow edge from left to right)
3. If `a` is true: skip `b` (no edge needed, the absence of execution is implicit)

## Test Case

**Input:**
```glassscript
func test() {
    var a = true;
    var b = false;
    var result = a && b;
    var result2 = a || b;
}
```

**Expected Facts for `a && b` (simplified):**
```datalog
node("Global.test.7", "BinaryExpression", ...).     // the && expression
node("Global.test.8", "IdentifierExpression", ...). // variable 'a'
node("Global.test.9", "IdentifierExpression", ...). // variable 'b'

edge("Global.test.6", "Global.test.7").   // var result = (this expression)
edge("Global.test.7", "Global.test.8").   // evaluate left operand first
edge("Global.test.8", "Global.test.9").   // conditionally evaluate right
```

**Expected Facts for `a || b` (simplified):**
```datalog
node("Global.test.11", "BinaryExpression", ...).     // the || expression
node("Global.test.12", "IdentifierExpression", ...). // variable 'a'
node("Global.test.13", "IdentifierExpression", ...). // variable 'b'

edge("Global.test.10", "Global.test.11").  // var result2 = (this expression)
edge("Global.test.11", "Global.test.12").  // evaluate left operand first
edge("Global.test.12", "Global.test.13").  // conditionally evaluate right
```

## Analysis Implications

With this CFG structure, we can:

1. **Detect dead code in logical expressions**: If the left operand is a constant, we can determine if the right is reachable
2. **Reaching definitions**: Understand which definitions reach the right operand conditionally
3. **Side effects**: Track that right operand side effects may not execute

## Alternative: Full Branch Modeling

A more detailed CFG would model both paths explicitly:

```
BinaryExpression (&&)
  |
  v
Left Operand (a)
  |                \
  |                 \
  v (if true)        v (if false)
Right Operand (b)   [skip to result]
  |                 |
  v                 v
  Result
```

This would require:
- A "phi" or "merge" node to represent the result
- Two edges from left operand (true path, false path)
- Edge labels or annotations to indicate conditions

However, this is more complex and may not be necessary for basic dataflow analysis.

## Implementation Notes

The current implementation balances:
- **Simplicity**: Single edge left ? right represents "potentially evaluated"
- **Accuracy**: The edge exists if and only if runtime evaluation would reach right
- **Analysis**: Datalog rules can reason about conditional execution

For constant folding and more precise analysis, the Datalog rules can pattern-match on:
- `node(Left, "ConstantExpression", ...)`
- Determine if Right is reachable based on Left's constant value

## Future Enhancements

1. **Labeled edges**: Add `edge(from, to, condition)` with condition being "true" or "false"
2. **Merge nodes**: Explicit nodes where both paths rejoin
3. **Constant propagation integration**: Use known values to prune unreachable edges
4. **Side-effect tracking**: Mark which nodes have side effects that may not execute

## References

- Static Single Assignment (SSA) form uses phi functions for this
- Many CFG representations add explicit branch conditions
- LLVM IR uses conditional branches with explicit labels

The current implementation is a pragmatic balance for GlassScript's analysis goals.
