# --evaluate Flag Limitation

## Current Status

The `--evaluate` flag has been successfully implemented and will run Sharpalog analysis on your GlassScript programs. However, there is currently a **known limitation**:

### Sharpalog Limitation: Arithmetic in Rule Heads

**Problem**: Sharpalog does not support arithmetic operations in the head of Datalog rules, while Soufflé does.

**Example that fails**:
```datalog
// This works in Soufflé but NOT in Sharpalog:
computedValue(expr, leftVal * rightVal) :-
    binaryOp(expr, "Mul", left, right),
    computedValue(left, leftVal),
    computedValue(right, rightVal).
```

**Impact**: The following analyses will fail when using `--evaluate`:
- Constant folding (arithmetic operations)
- Computed values for expressions
- Some function summary propagation

**Analyses that still work**:
- ? Reachability analysis
- ? Dead code detection (basic)
- ? Unreachable nodes
- ? Function declarations
- ? Call graph construction  
- ? Contains relationships

## Workaround

Until Sharpalog adds support for arithmetic in rule heads, the recommended approach is:

1. **Generate the Datalog program** (without -e flag):
   ```bash
   dotnet run --project Src\GlassScript.InteractiveConsole -- Examples\SimpleFunctionSummaryTest.gs
   ```

2. **Run with Soufflé** (if installed):
   ```bash
   souffle -D- Examples\SimpleFunctionSummaryTest.souffle.dl
   ```

## Usage

### File Mode
```bash
# Generates all output files AND runs Sharpalog analysis
dotnet run --project Src\GlassScript.InteractiveConsole -- Examples\MyProgram.gs -e

# Results saved to: Examples\MyProgram.dl.Results.txt
```

### REPL Mode
```bash
# Start REPL with evaluation enabled
dotnet run --project Src\GlassScript.InteractiveConsole -- -e

# Analysis runs automatically after each input
```

## Future Improvements

Potential solutions:
1. **Wait for Sharpalog update**: If Sharpalog adds arithmetic support
2. **Pre-compute values**: Generate arithmetic facts instead of computing in rules
3. **Alternative engine**: Integrate a different C# Datalog engine
4. **Hybrid approach**: Use Sharpalog for structure, Soufflé for values

## Testing

You can test the working parts:

```glassscript
// This will work with --evaluate:
func foo() {
    int x = 1;
    return x;
}

func main() {
    foo();
}
```

Analysis will show:
- `function("Global.foo.0", "Global", "foo")`
- `function("Global.main.0", "Global", "main")`
- `alwaysReturns("Global.foo.0")`
- `call(...)` relationships

## Recommendation

**For full analysis** (including constant folding and all advanced features):
- **Use Soufflé** (external tool)
- The `--evaluate` flag is primarily useful for quick structural analysis

**For structural analysis only**:
- **Use `--evaluate`** flag - works great for call graphs, containment, basic reachability
