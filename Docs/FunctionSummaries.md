# Function Summaries (Interprocedural Analysis)

## Overview

GlassScript's function summary analysis enables **interprocedural** (cross-function) reasoning about program behavior. Instead of analyzing each function in isolation, the compiler computes summaries of function properties and applies them at call sites for more precise analysis.

## Summary-Based Approach

Rather than inlining entire function bodies or expanding the CFG with call/return edges, GlassScript uses a **summary-based approach**:

1. **Compute Function Properties**: Analyze each function to determine its behavior
2. **Store Summaries**: Record properties like "always returns", "has side effects", etc.
3. **Apply at Call Sites**: Use summaries when analyzing code that calls these functions
4. **Handle Recursion**: Use Datalog's fixed-point semantics for recursive functions

### Why Summary-Based?

- **Scalability**: Constant-time per call site (vs. exponential for context-sensitive inlining)
- **Simplicity**: No complex call/return edge tracking
- **Recursion**: Natural handling through fixed-point computation
- **Precision**: Good balance between accuracy and performance

## Function Summary Properties

### 1. Always Returns (`alwaysReturns`)

**Meaning**: The function has return statements on all execution paths.

**Example**:
```glassscript
func square(int x) {
    return x * x;  // Always returns
}

func conditional(int x) {
    if (x > 0) return 1;
    else return 0;
    // Both branches return - alwaysReturns is true
}
```

**Uses**:
- Dead code detection: code after calls to always-returning functions is reachable
- Control flow precision: we know execution continues after the call

### 2. May Not Return (`mayNotReturn`)

**Meaning**: The function might exit without returning a value.

**Example**:
```glassscript
func print(int x) {
    // No return statement - mayNotReturn is true
}

func partial(int x) {
    if (x > 0) return x;
    // Missing return in else branch - mayNotReturn is true
}
```

**Uses**:
- Detecting dead code after calls to non-returning functions
- Warning about incomplete control flow

### 3. Has Side Effects (`hasSideEffects`)

**Meaning**: The function modifies variables or calls other functions.

**Example**:
```glassscript
func pure(int x) {
    return x + 1;  // No side effects (just returns value)
}

func impure(int x) {
    int temp = x + 1;  // Side effect: assignment
    return temp;
}

func calling(int x) {
    return pure(x);  // Side effect: calls another function
}
```

**Uses**:
- Optimization: pure functions can be memoized or eliminated
- Parallel execution: pure functions are thread-safe
- Refactoring: understanding function dependencies

### 4. Constant Return (`constantReturn`)

**Meaning**: The function always returns the same constant value.

**Example**:
```glassscript
func getTrue() {
    return 1;  // constantReturn(..., 1)
}

func getFalse() {
    return 0;  // constantReturn(..., 0)
}

func notConstant(int x) {
    return x + 1;  // Not constant (depends on parameter)
}
```

**Uses**:
- **Constant propagation**: Treat call sites as constant expressions
- **Dead branch elimination**: `if (getTrue()) {...} else {...}` ? eliminate else branch
- **Optimization**: Replace function calls with their constant values

## Interprocedural Constant Folding

### Without Function Summaries

```glassscript
func getConstant() {
    return 42;
}

func main() {
    int x = getConstant();
    if (x > 40) {
        // Analyzer doesn't know x is 42
        // Cannot determine this branch is always taken
    }
}
```

### With Function Summaries

```glassscript
func getConstant() {
    return 42;
}

func main() {
    int x = getConstant();  // Summary: constantReturn(..., 42)
                             // Therefore x = 42
    if (x > 40) {
        // Analyzer knows x = 42, so 42 > 40 is true
        // This branch is always taken
    } else {
        // DEAD BRANCH - condition is always false
    }
}
```

## Recursive Functions

Function summaries naturally handle recursion through **fixed-point computation** in Datalog.

### Non-Recursive Example

```glassscript
func square(int x) {
    return x * x;
}

// Analysis:
// - alwaysReturns: true (has return on all paths)
// - hasSideEffects: false (no assignments, no calls)
// - mayNotReturn: false (always returns)
```

### Recursive Example: Factorial

```glassscript
func factorial(int n) {
    if (n == 0) {
        return 1;
    }
    return n * factorial(n - 1);
}

// Analysis (fixed-point computation):
// Iteration 1: Analyze base case
//   - Has return statements
// Iteration 2: Analyze recursive case
//   - Calls factorial (itself)
//   - Has return statement
// Fixed point: All paths return
//
// Results:
// - alwaysReturns: true (both branches return)
// - hasSideEffects: true (makes a function call)
// - mayNotReturn: false (always returns)
```

### Mutual Recursion: Even/Odd

```glassscript
func isEven(int n) {
    if (n == 0) return 1;
    return isOdd(n - 1);
}

func isOdd(int n) {
    if (n == 0) return 0;
    return isEven(n - 1);
}

// Fixed-point analysis:
// Iteration 1: Both have base cases that return
// Iteration 2: Both call each other (recursively)
// Iteration 3: Determine both always return
//
// Results for both:
// - alwaysReturns: true
// - hasSideEffects: true (function calls)
// - mayNotReturn: false
```

## Implementation Details

### Containment Tracking

The `contains(funcId, nodeId)` relation tracks which nodes belong to which functions:

```datalog
// Every node within a function body
contains("MyClass.myMethod.0", "MyClass.myMethod.42")

// Used to find all returns in a function
functionReturn(funcId, retNode) :-
    ret(retNode),
    contains(funcId, retNode).
```

### Summary Computation Rules

```datalog
// Function has a return statement
hasReturn(funcId) :-
    functionReturn(funcId, _).

// Function always returns (simplified)
alwaysReturns(funcId) :-
    hasReturn(funcId).

// Function has side effects (assignments)
hasSideEffects(funcId) :-
    contains(funcId, defNode),
    def(_, defNode),
    !param(_, defNode).

// Function has side effects (calls)
hasSideEffects(funcId) :-
    contains(funcId, callSite),
    call(callSite, _).

// Constant return value
constantReturn(funcId, val) :-
    function(funcId, _, _),
    functionReturn(funcId, retNode),
    returnValue(retNode, val),
    !hasMultipleReturnValues(funcId).
```

### Applying Summaries at Call Sites

```datalog
// Propagate constant return values
computedValue(callSite, val) :-
    callEdge(callSite, targetFunc),
    constantReturn(targetFunc, val).

// Dead code after non-returning calls
codeAfterNonReturningCall(callSite, afterNode, line, col) :-
    callEdge(callSite, targetFunc),
    !alwaysReturns(targetFunc),
    mayNotReturn(targetFunc),
    edge(callSite, afterNode),
    node(afterNode, _, line, col, _, _).
```

## Example Analysis Results

### Input: FunctionSummaries.gs

```glassscript
func getConstant() {
    return 42;
}

func main() {
    int value = getConstant();
    if (value > 40) {
        // Always taken
    } else {
        // Dead branch
    }
}
```

### Expected Outputs

```
alwaysReturns("Global.getConstant.0")
constantReturn("Global.getConstant.0", 42)
computedValue("Global.main.5", 42)  // The call site
constantCondition("Global.main.6", 1)  // if (value > 40)
deadBranch("Global.main.6", "Global.main.8", 0)  // else branch
```

### Input: RecursiveFunctionSummaries.gs

```glassscript
func factorial(int n) {
    if (n == 0) return 1;
    return n * factorial(n - 1);
}

func main() {
    int f = factorial(5);
}
```

### Expected Outputs

```
alwaysReturns("Global.factorial.0")
hasSideEffects("Global.factorial.0")  // Due to recursive call
```

## Benefits

### 1. Cross-Function Constant Propagation

```glassscript
func getLimit() { return 100; }

func main() {
    int limit = getLimit();
    if (limit > 50) {  // Can determine this is always true
        // Always executes
    }
}
```

### 2. More Precise Dead Code Detection

```glassscript
func alwaysFails() {
    // Throws exception, never returns
}

func main() {
    alwaysFails();
    int x = 1;  // DEAD CODE - function doesn't return
}
```

### 3. Optimization Opportunities

```glassscript
func computeExpensive() {
    return 42;  // Actually constant!
}

func main() {
    // Call can be replaced with constant 42
    int a = computeExpensive();
    int b = computeExpensive();  // Redundant call
}
```

### 4. Understanding Code Better

Function summaries help developers understand:
- Which functions modify state vs. compute pure values
- Which functions always complete vs. might not return
- Which functions are performance-critical (have side effects)

## Limitations

### Current Implementation

1. **Simple Path Analysis**: Currently assumes a function returns if it has any return statement
   - More sophisticated: Check all paths have returns
   
2. **No Value Tracking Through Parameters**: Constants propagated only for zero-parameter functions
   - Future: Track constant parameters: `factorial(5)` ? compute at compile time

3. **No Exception Tracking**: Doesn't model functions that throw exceptions
   - Future: Model exception paths separately

4. **Recursion Depth**: Fixed-point finds if function returns, but not specific constant values for recursive calls
   - This is correct behavior (recursive functions rarely return constants)

### Scalability

Summary-based analysis scales well:
- **O(1) per call site**: Applying summaries is constant time
- **O(n) total**: Linear in program size
- **Fixed-point**: Typically converges in 2-3 iterations even with recursion

Compare to alternatives:
- **Inlining**: O(2^n) with nested calls
- **Full CFG expansion**: O(n²) with many call sites

## Future Enhancements

1. **Constant Parameter Tracking**: `factorial(5)` ? compute at compile time
2. **More Precise Return Analysis**: All-paths-return checking
3. **Exception Summaries**: Track which exceptions functions may throw
4. **Memory Effects**: Track which memory locations functions modify
5. **Performance Metrics**: Estimate cost of function calls

## Testing Your Code

### Run the Compiler

```bash
GlassScript.InteractiveConsole.exe Examples\FunctionSummaries.gs -v -o output
```

### Check the Outputs

```bash
# View function summaries
souffle -D- output\FunctionSummaries.souffle.dl | grep "alwaysReturns"
souffle -D- output\FunctionSummaries.souffle.dl | grep "constantReturn"
souffle -D- output\FunctionSummaries.souffle.dl | grep "hasSideEffects"
```

### Expected Results

- `getConstant()`: `alwaysReturns`, `constantReturn(..., 42)`, no side effects
- `square(x)`: `alwaysReturns`, no side effects
- `increment(x)`: `alwaysReturns`, `hasSideEffects` (assignment)
- `printValue(x)`: `mayNotReturn` (no return statement)

## Conclusion

Function summaries provide a powerful, scalable approach to interprocedural analysis. By computing compact summaries of function behavior and applying them at call sites, GlassScript achieves:

- **Better precision**: Cross-function constant propagation and dead code detection
- **Good performance**: Linear time analysis even with recursion
- **Natural recursion handling**: Fixed-point computation in Datalog
- **Foundation for optimization**: Pure function detection enables advanced transformations

The summary-based approach strikes an excellent balance between analysis precision and computational cost, making it suitable for production compilers.
