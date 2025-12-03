# GlassScript Datalog Analysis

This document explains the Datalog-based program analysis for detecting code quality issues in GlassScript.

## Overview

The analysis is implemented using Soufflé Datalog, a high-performance Datalog engine. The system:
1. Generates facts from the AST (control flow, definitions, uses)
2. Applies Datalog rules to infer program properties
3. Detects code quality issues (dead code, unneeded assignments, etc.)

## Architecture

### Components

- **DataLogFactGenerator**: Extracts facts from the AST
- **DatalogRulesGenerator**: Defines analysis rules
- **DatalogAnalysisRunner**: Combines facts and rules into a complete program
- **GraphVizCfgGenerator**: Visualizes the control flow graph

### Fact Schema

```datalog
node(N, Kind, StartLine, StartCol, EndLine, EndCol)
    - N: unique node ID
    - Kind: AST node type (e.g., "IfStatement", "BinaryExpression")
    - Position: line and column numbers

edge(From, To)
    - Control flow edge from node From to node To

def(Var, N)
    - Variable Var is defined at node N

use(Var, N)
    - Variable Var is used at node N

param(Var, N)
    - Variable Var is a parameter of function/method at node N

ret(N)
    - Node N is a return statement
```

## Analysis Rules

### 1. Reachability Analysis

Determines which code is reachable from entry points (methods, top-level code).

```datalog
entryPoint(n) :- node(n, "MethodDeclaration", _, _, _, _).
reachable(n) :- entryPoint(n).
reachable(to) :- reachable(from), edge(from, to).
```

**Output**: `unreachableNode(n, kind, line, col)` - code that can never execute

### 2. Reaching Definitions Analysis

Tracks which variable definitions reach which program points.

```datalog
reaches(var, defNode, defNode) :- def(var, defNode).
reaches(var, defNode, to) :-
    reaches(var, defNode, from),
    edge(from, to),
    !def(var, to).
```

**Purpose**: Foundation for detecting overwritten assignments

### 3. Live Variable Analysis

Determines which variables' values may be used in the future.

```datalog
liveAfter(var, n) :- edge(n, succ), use(var, succ).
liveAfter(var, n) :-
    edge(n, succ),
    liveBefore(var, succ),
    !def(var, succ).
    
liveBefore(var, n) :- use(var, n).
liveBefore(var, n) :-
    liveAfter(var, n),
    !def(var, n).
```

**Purpose**: Detect assignments whose values are never used

### 4. Dead Store Detection

Identifies assignments where the value is never used.

```datalog
unneededAssignment(var, defNode, line, col) :-
    def(var, defNode),
    !liveAfter(var, defNode),
    !param(var, defNode),
    node(defNode, _, line, col, _, _).
```

**Example**:
```javascript
x = 1;           // UNNEEDED: value never used
if (c) {
    x = 2;
} else {
    x = 3;
}
return x;
```

### 5. Redundant Assignment Detection

Identifies assignments that are always overwritten before use.

```datalog
redundantAssignment(var, defNode, line, col) :-
    def(var, defNode),
    !param(var, defNode),
    alwaysKilledBeforeUse(var, defNode),
    node(defNode, _, line, col, _, _).
    
alwaysKilledBeforeUse(var, defNode) :-
    def(var, defNode),
    !defReachesUse(var, defNode).
```

**Example**:
```javascript
x = 1;           // REDUNDANT: always overwritten
if (c) {
    x = 2;       // overwrites on true branch
} else {
    x = 3;       // overwrites on false branch
}
return x;        // uses x (but not the value 1)
```

### 6. Unconsumed Assignment Detection

Identifies assignments where the variable is **never used anywhere** in the program. This is the most severe form of dead store - the variable is completely pointless.

```datalog
varEverUsed(var) :- use(var, _).

unconsumedAssignment(var, defNode, line, col) :-
    def(var, defNode),
    !param(var, defNode),
    !varEverUsed(var),
    reachable(defNode),
    node(defNode, _, line, col, _, _).

writeOnlyVariable(var) :-
    def(var, _),
    !varEverUsed(var),
    !param(var, _).
```

**Example**:
```javascript
x = 3;           // UNCONSUMED: x is never used
print(1);        // x is not referenced anywhere
```

This differs from other dead stores:
- **Unneeded**: Value not live after assignment (may be used elsewhere)
- **Redundant**: Always overwritten before use (variable IS used later)
- **Unconsumed**: Variable NEVER used anywhere (completely pointless)

### 7. Code After Return Detection

Identifies statements that follow a return statement.

```datalog
codeAfterReturn(n, kind, line, col, returnLine) :-
    ret(retNode),
    node(retNode, "ReturnStatement", retLine, _, _, _),
    edge(retNode, n),
    node(n, kind, line, col, _, _),
    line > retLine.
```

**Example**:
```javascript
func f() {
    return 42;
    x = 1;       // CODE AFTER RETURN: unreachable
}
```

## Usage

### Running the Analysis

1. **Generate the Soufflé program**:
   ```csharp
   var analysisRunner = new DatalogAnalysisRunner();
   var program = analysisRunner.GenerateCompleteProgram(ast);
   File.WriteAllText("analysis.dl", program);
   ```

2. **Run Soufflé**:
   ```bash
   souffle -D- analysis.dl
   ```

3. **Interpret results**:
   The output will include tuples for each detected issue:
   ```
   unneededAssignment("x", 5, 1, 1)
   // Variable x, node 5, at line 1, column 1
   
   unconsumedAssignment("y", 7, 3, 1)
   // Variable y, node 7, at line 3, column 1 (never used anywhere)
   
   unreachableNode(12, "BinaryExpression", 5, 3)
   // Node 12, kind BinaryExpression, at line 5, column 3
   ```

### Example: Detecting Unconsumed Assignment

**Input Code**:
```javascript
func f() {
    x = 3;
    print(1);
}
```

**Analysis Process**:

1. **Facts Generated**:
   ```datalog
   node(1, "MethodDeclaration", 1, 0, ...).
   node(2, "BlockStatement", 1, ...).
   node(3, "BinaryExpression", 2, ...).  // x = 3
   def("x", 3).
   node(4, "MethodCallExpression", 3, ...).  // print(1)
   ```

2. **Variable Usage Analysis**:
   ```datalog
   // x is defined at node 3
   def("x", 3).
   
   // x is NEVER used
   !use("x", _).
   
   // Therefore x is never used
   !varEverUsed("x").
   ```

3. **Result**:
   ```datalog
   unconsumedAssignment("x", 3, 2, 1)
   writeOnlyVariable("x")
   ```
   Meaning: The assignment `x = 3` at line 2, column 1 is completely pointless - `x` is never consumed anywhere.

### Comparison of Dead Store Types

| Type | Definition | Example | Severity |
|------|------------|---------|----------|
| **Unconsumed** | Variable never used anywhere | `x = 3; print(1);` | High - completely pointless |
| **Unneeded** | Not live after assignment | `x = 1; if (c) x = 2; else x = 3;` | Medium - wasted computation |
| **Redundant** | Always overwritten before use | Same as unneeded | Medium - wasted computation |



**Input Code**:
```javascript
func f(int:i) {
    x = 1;
    if (i > 2) {
        x = 2;
    } else {
        x = 4;
    }
    return x;
}
```

**Analysis Process**:

1. **Facts Generated**:
   ```datalog
   node(1, "MethodDeclaration", 1, 0, ...).
   node(2, "BlockStatement", 1, ...).
   node(3, "BinaryExpression", 2, ...).  // x = 1
   def("x", 3).
   node(4, "IfStatement", 3, ...).
   node(5, "BinaryExpression", 3, ...).  // i > 2
   use("i", 5).
   node(6, "BinaryExpression", 4, ...).  // x = 2
   def("x", 6).
   node(7, "BinaryExpression", 6, ...).  // x = 4
   def("x", 7).
   node(8, "ReturnStatement", 8, ...).
   use("x", 8).
   edge(1, 2).
   edge(2, 3).
   edge(3, 4).
   edge(4, 5).
   edge(5, 6).  // then branch
   edge(5, 7).  // else branch
   edge(6, 8).
   edge(7, 8).
   ```

2. **Live Variable Analysis**:
   ```datalog
   // x is used at return (node 8)
   liveBefore("x", 8).
   
   // x is live after nodes 6 and 7 (before return)
   liveAfter("x", 6).
   liveAfter("x", 7).
   
   // x is live before node 6 (used at return)
   liveBefore("x", 6).  // Actually NO - x is redefined here
   
   // x is NOT live after node 3 (always redefined in both branches)
   !liveAfter("x", 3).
   ```

3. **Result**:
   ```datalog
   unneededAssignment("x", 3, 2, 1)
   ```
   Meaning: The assignment `x = 1` at line 2, column 1 is unneeded.

## Advanced Analyses

### Extending the Rules

You can add more sophisticated analyses:

**Null Pointer Detection**:
```datalog
.decl maybeNull(var:symbol, n:number)
maybeNull(var, n) :- def(var, n), isNullLiteral(n).
maybeNull(var, to) :- maybeNull(var, from), edge(from, to), !def(var, to).
```

**Uninitialized Variable Detection**:
```datalog
.decl uninitialized(var:symbol, useNode:number)
uninitialized(var, useNode) :-
    use(var, useNode),
    !reaches(var, _, useNode).
```

**Constant Propagation**:
```datalog
.decl constant(var:symbol, n:number, value:number)
constant(var, defNode, value) :- def(var, defNode), isConstant(defNode, value).
constant(var, to, value) :-
    constant(var, from, value),
    edge(from, to),
    !def(var, to).
```

## Performance Considerations

- **Fact Generation**: O(n) where n is the number of AST nodes
- **Datalog Evaluation**: Depends on Soufflé's semi-naive evaluation
  - Reachability: O(|V| + |E|) where V = nodes, E = edges
  - Live variables: O(|V| × |E| × |Vars|) worst case
  - Reaching definitions: O(|V| × |E| × |Defs|) worst case

For typical programs (< 10,000 nodes), analysis completes in milliseconds.

## Limitations

1. **Interprocedural Analysis**: Currently analyzes each method independently
2. **Aliasing**: Doesn't track aliasing (e.g., array elements, object fields)
3. **Conditional Branches**: Treats all branches as equally likely
4. **Exception Handling**: Not yet modeled in the CFG

## Future Enhancements

- [ ] Interprocedural analysis (call graphs)
- [ ] Type inference and checking
- [ ] Taint analysis for security
- [ ] Memory leak detection
- [ ] Performance hotspot identification
- [ ] Code complexity metrics
