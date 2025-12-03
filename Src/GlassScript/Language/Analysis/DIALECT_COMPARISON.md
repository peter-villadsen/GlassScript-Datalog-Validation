# Datalog Dialect Comparison

This document shows how the same analysis rules are generated for different Datalog dialects.

## Example: Simple Program

```javascript
func foo() {
    x = 1;
    y = 2;
    return x;
}
```

## Soufflé Dialect Output

```datalog
// ========================================
// GlassScript Datalog Analysis Rules
// Dialect: Souffle
// ========================================

// Input Facts
// -----------
.decl node(n:symbol, kind:symbol, startLine:number, startCol:number, endLine:number, endCol:number)
.decl edge(from:symbol, to:symbol)
.decl def(var:symbol, n:symbol)
.decl use(var:symbol, n:symbol)
.decl param(var:symbol, n:symbol)
.decl ret(n:symbol)
.decl function(n:symbol, className:symbol, methodName:symbol)
.decl call(callSite:symbol, targetMethodName:symbol)

// Derived Relations
// -----------------

// Dead Store Detection
// ---------------------
.decl unneededAssignment(var:symbol, defNode:symbol, line:number, col:number)

// An assignment is unneeded if the variable is not live after the definition
unneededAssignment(var, defNode, line, col) :-
    def(var, defNode),
    !liveAfter(var, defNode),
    !param(var, defNode),  // exclude parameters
    node(defNode, _, line, col, _, _).

// Output Relations
// ----------------
.output unneededAssignment
.output reachable
```

## Sharpalog Dialect Output

```datalog
// ========================================
// GlassScript Datalog Analysis Rules
// Dialect: Sharpalog
// ========================================

// Input Facts
// -----------
// node relation (inferred)
// edge relation (inferred)
// def relation (inferred)
// use relation (inferred)
// param relation (inferred)
// ret relation (inferred)
// function relation (inferred)
// call relation (inferred)

// Derived Relations
// -----------------

// Dead Store Detection
// ---------------------
// unneededAssignment relation (inferred)

// An assignment is unneeded if the variable is not live after the definition
unneededAssignment(var, defNode, line, col) :-
    def(var, defNode),
    !liveAfter(var, defNode),
    !param(var, defNode),  // exclude parameters
    node(defNode, _, line, col, _, _).

// Output Relations
// ----------------
// Output: unneededAssignment
// Output: reachable
```

## Key Observations

### Identical Rule Logic
Both dialects use **exactly the same rule**:
```datalog
unneededAssignment(var, defNode, line, col) :-
    def(var, defNode),
    !liveAfter(var, defNode),
    !param(var, defNode),
    node(defNode, _, line, col, _, _).
```

### Only Syntax Differs

| Aspect | Soufflé | Sharpalog |
|--------|---------|-----------|
| **Declarations** | `.decl node(n:symbol, ...)` | `// node relation (inferred)` |
| **Outputs** | `.output unneededAssignment` | `// Output: unneededAssignment` |
| **Rules** | Identical | Identical |
| **Facts** | Identical | Identical |

### Maintenance Impact

**Before** (duplicated rules):
- Change a rule ? update it in 2+ places
- Add a new analysis ? write it for each dialect
- Risk of inconsistency

**After** (single source of truth):
- Change a rule ? edit once in `DatalogRulesGenerator.cs`
- Add a new analysis ? write once, works everywhere
- Guaranteed consistency

## Usage Example

```csharp
// Generate for Soufflé
var souffleRunner = new DatalogAnalysisRunner(DatalogDialect.Souffle);
var souffleProgram = souffleRunner.GenerateCompleteProgram(ast);
File.WriteAllText("analysis.souffle.dl", souffleProgram);

// Generate for Sharpalog
var sharpalogRunner = new DatalogAnalysisRunner(DatalogDialect.Sharpalog);
var sharpalogProgram = sharpalogRunner.GenerateCompleteProgram(ast);
File.WriteAllText("analysis.sharpalog.dl", sharpalogProgram);

// Same AST, same rules, different syntax!
```

## Conclusion

This architecture achieves:
- ? **Zero duplication** - rules written once
- ? **Easy maintenance** - single source of truth
- ? **Engine flexibility** - support multiple backends
- ? **Future-proof** - trivial to add new dialects
