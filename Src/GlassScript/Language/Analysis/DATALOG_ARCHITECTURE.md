# Datalog Multi-Engine Architecture

## Overview

GlassScript's static analysis uses Datalog for program analysis. The architecture supports multiple Datalog engines with a **single source of truth** for analysis rules.

## Design Principles

### 1. Single Source of Truth
- Analysis rules are defined **once** in `DatalogRulesGenerator.cs`
- Dialect differences are **minimal** - only syntax translation
- No duplication of logic between engines

### 2. Dialect Abstraction
The `DatalogSyntax` class handles all syntax differences:
```csharp
// Soufflé:  .decl reaches(var:symbol, defNode:symbol, atNode:symbol)
// Sharpalog: // reaches relation (inferred)

DatalogSyntax.DeclareRelation(dialect, "reaches", 
    ("var", "symbol"), ("defNode", "symbol"), ("atNode", "symbol"));
```

### 3. Engine Interface
All engines implement `IDatalogEngine`:
- `Execute(program)` - runs the analysis
- `IsAvailable()` - checks if engine is installed
- `GetInstallationInstructions()` - helps users set up

## Supported Engines

### Soufflé (Default)
**Pros:**
- Advanced optimizations
- Mature, well-tested
- Rich feature set (stratification, aggregation, etc.)

**Cons:**
- Requires external installation
- Platform-specific binaries
- External process overhead

**Usage:**
```csharp
var engine = new SouffleEngine();
var runner = new DatalogAnalysisRunner(DatalogDialect.Souffle);
var program = runner.GenerateCompleteProgram(ast);

if (engine.IsAvailable())
{
    var results = engine.Execute(program);
}
```

### Sharpalog (Future/Experimental)

?? **Note: Sharpalog is NOT currently available as a NuGet package.**

**Pros:**
- Pure C# - no external dependencies
- Cross-platform (wherever .NET runs)
- In-process execution (fast startup)
- Easy to debug

**Cons:**
- Not available on NuGet (must build from source)
- Limited features compared to Soufflé
- Academic/research project - less mature
- Smaller community

**Setup:**
Sharpalog must be built from source:
```bash
git clone https://github.com/andrzejolszak/sharpalog/
# Build the project and add DLL reference
```

**Status:** The architecture supports Sharpalog, but it's not recommended for
production use at this time. Use Soufflé instead.

## Key Dialect Differences

### Declaration Syntax

**Soufflé** (requires type annotations):
```datalog
.decl node(n:symbol, kind:symbol, line:number, col:number)
.output node
```

**Sharpalog** (type inference):
```datalog
// node relation (inferred)
// Output: node
```

### Rule Syntax
Both use the same rule syntax (this is the key to maintainability):
```datalog
reaches(var, defNode, to) :-
    reaches(var, defNode, from),
    edge(from, to),
    !def(var, to).
```

## File Structure

```
Src\GlassScript\Language\Analysis\
??? DatalogDialect.cs           # Enum + syntax helpers (ONLY place with dialect logic)
??? DatalogRulesGenerator.cs    # Rule generation (uses DatalogSyntax)
??? DataLogFactGenerator.cs     # Fact generation (dialect-agnostic)
??? DatalogAnalysisRunner.cs    # Combines rules + facts
??? IDatalogEngine.cs           # Engine interface + results
??? SouffleEngine.cs            # Soufflé implementation
??? SharpalogEngine.cs          # Sharpalog implementation (stub)
```

## Extending to New Dialects

To add a new dialect (e.g., DDlog, IncA):

1. **Add enum value** to `DatalogDialect`:
   ```csharp
   public enum DatalogDialect { Souffle, Sharpalog, DDlog }
   ```

2. **Update `DatalogSyntax` methods**:
   ```csharp
   public static string DeclareRelation(DatalogDialect dialect, ...)
   {
       switch (dialect)
       {
           case DatalogDialect.DDlog:
               return $"input relation {name}(...)";
           // ...
       }
   }
   ```

3. **Implement `IDatalogEngine`**:
   ```csharp
   public class DDlogEngine : IDatalogEngine { ... }
   ```

4. **Done!** All analysis rules automatically work with the new dialect.

## Benefits of This Architecture

? **Maintainable**: Rules defined once, work everywhere
? **Extensible**: Easy to add new engines
? **Flexible**: Users choose their preferred engine
? **Testable**: Can swap engines for testing
? **Future-proof**: Ready for Sharpalog when needed

## Migration Path

### Current State
- Soufflé support fully implemented and recommended
- Output files use `.souffle.dl` extension
- Instructions reference Soufflé

### Adding Alternative Engines (Future)
If a suitable C# Datalog engine becomes available:
1. Add package reference or DLL
2. Implement the `Execute()` method in the appropriate engine class
3. Add command-line flag: `-e <engine-name>`
4. Update documentation

### Reality Check
**Sharpalog** is not on NuGet. The architecture supports it theoretically,
but for practical use, **Soufflé is the only production-ready option**.

The multi-engine architecture remains valuable because:
- It keeps the codebase clean (single source of truth)
- It's ready if better C# Datalog engines emerge
- It demonstrates good software architecture
- Alternative analysis engines could be added (not just Datalog)

### No Breaking Changes
The Soufflé workflow is the default and fully functional.
