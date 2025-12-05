# Constant Folding and Dead Code Analysis

## Overview

The GlassScript compiler now includes **constant folding** and **dead code detection** based on compile-time constant expressions. This analysis identifies code that can never execute due to constant conditions.

## Features

### 1. Constant Folding

The compiler evaluates constant expressions at compile time:

**Supported Operations:**
- **Arithmetic:** `+`, `-`, `*`, `/`, `%`
- **Comparisons:** `>`, `<`, `>=`, `<=`, `==`, `!=`
- **Logical:** `&&` (AND), `||` (OR)
- **Bitwise:** `&` (AND), `|` (OR), `^` (XOR)

**Examples:**
```glassscript
// Arithmetic expressions are folded at compile-time:
1 + 2           // ? 3
5 * 3           // ? 15
10 - 4          // ? 6
20 / 5          // ? 4
7 % 3           // ? 1

// Comparisons return 1 (true) or 0 (false):
5 > 3           // ? 1 (true)
2 < 1           // ? 0 (false)
4 == 4          // ? 1 (true)
3 != 3          // ? 0 (false)

// Logical operations:
1 > 0 && 2 > 1  // ? true && true ? 1
1 > 0 || 0 > 1  // ? true || false ? 1
0 > 1 && 2 > 1  // ? false && true ? 0

// Bitwise operations:
5 & 3           // ? 0101 & 0011 ? 0001 ? 1
5 | 3           // ? 0101 | 0011 ? 0111 ? 7
5 ^ 3           // ? 0101 ^ 0011 ? 0110 ? 6
```

### 2. Dead Branch Detection

When an if-statement condition is constant, the compiler detects unreachable branches:

#### Example 1: Dead Then-Branch
```glassscript
int x = 2;
if (1 + x > 3)  // 1 + 2 = 3, so 3 > 3 is false
{
    // ? DEAD BRANCH: This code never executes!
    print "unreachable";
}
```

**Analysis Output:**
```
? CONSTANT CONDITION
  If-statement at line 2 - condition is always FALSE

? DEAD BRANCH (UNREACHABLE DUE TO CONSTANT CONDITION)
  then-branch at line 3 is unreachable (condition = 0)
```

#### Example 2: Dead Else-Branch
```glassscript
if (5 > 2)  // Always true
{
    print "This always executes";
}
else
{
    // ? DEAD BRANCH: This code never executes!
    print "unreachable";
}
```

**Analysis Output:**
```
? CONSTANT CONDITION
  If-statement at line 1 - condition is always TRUE

? DEAD BRANCH (UNREACHABLE DUE TO CONSTANT CONDITION)
  else-branch at line 6 is unreachable (condition = 1)
```

#### Example 3: Complex Constant Expressions
```glassscript
if (2 * 3 + 1 == 7)  // 2*3 = 6, 6+1 = 7, 7==7 is true
{
    print "This executes";  // ? Reachable
}
else
{
    print "Dead!";  // ? Dead branch!
}
```

### 3. Integration with Safety Analysis

Constant folding works together with existing safety checks:

#### Divide-by-Zero Detection
```glassscript
int i = 0;
print 2 / i;  // ? ERROR: Provably dividing by zero

if (5 > 3)  // Always true
{
    int j = 5;
    print 10 / j;  // ? SAFE: j is provably 5 (non-zero)
}
```

#### Null Dereference Detection
```glassscript
var ptr = null;
ptr.foo();  // ? ERROR: Provably dereferencing null

if (1 < 2)  // Always true
{
    var obj = new Object();
    obj.bar();  // ? SAFE: obj is provably non-null
}
```

## Warning Levels

### ? Constant Condition
**When:** An if-statement condition evaluates to a compile-time constant

**Example:**
```glassscript
if (1 + 2 > 5)  // Condition is always false
```

**Why it matters:** Indicates likely programmer error or unnecessary code

### ? Dead Branch
**When:** A branch can never execute due to a constant condition

**Example:**
```glassscript
if (true)
{
    // ...
}
else
{
    // ? Dead branch: condition is always true
}
```

**Why it matters:** Code that never runs is waste and may indicate bugs

### 3. Dead Loop Detection

**When:** A loop condition evaluates to a compile-time constant

#### Dead Loop (Condition Always False)
```glassscript
while (1 > 2)  // Condition is always false
{
    print "Never executes";  // ? DEAD LOOP
}

for (int i = 0; 5 < 3; i = i + 1)  // Condition is always false
{
    print "Dead for loop";  // ? DEAD LOOP
}
```

**Analysis Output:**
```
? DEAD LOOP (CONDITION ALWAYS FALSE)
  Loop at line 1 - condition is always false, body never executes
```

#### Infinite Loop (Condition Always True)
```glassscript
while (2 > 1)  // Condition is always true
{
    print "Loops forever";  // ? INFINITE LOOP WARNING
    // Note: No break detected in static analysis
}

for (int i = 0; 1 < 2; i = i + 1)  // Condition is always true
{
    print "Infinite for";  // ? INFINITE LOOP WARNING
}
```

**Analysis Output:**
```
? INFINITE LOOP (CONDITION ALWAYS TRUE)
  Loop at line 1 - condition is always true (no break detected)
```

**Why it matters:**
- Dead loops waste code space and confuse readers
- Infinite loops may indicate missing break/return logic
- Both suggest logical errors in loop conditions

## Implementation Details

### Datalog Analysis Rules

The constant folding analysis uses Datalog rules to:

1. **Track constant values:**
   ```datalog
   computedValue(n, val) :- constantValue(n, valStr), val = to_number(valStr).
   ```

2. **Fold arithmetic operations:**
   ```datalog
   computedValue(expr, leftVal + rightVal) :-
       binaryOp(expr, "Add", left, right),
       computedValue(left, leftVal),
       computedValue(right, rightVal).
   ```

3. **Evaluate comparisons:**
   ```datalog
   computedValue(expr, 1) :-
       binaryOp(expr, "GreaterThan", left, right),
       computedValue(left, leftVal),
       computedValue(right, rightVal),
       leftVal > rightVal.
   ```

4. **Detect dead branches:**
   ```datalog
   deadBranch(ifNode, thenBlock, 0, line, col) :-
       ifCondition(ifNode, predicate),
       thenBranch(ifNode, thenBlock),
       computedValue(predicate, 0).  // Condition is false
   ```

### Limitations

1. **Variables:** Only literal constants are folded. Variable values are not tracked:
   ```glassscript
   int x = 5;
   if (x > 3)  // NOT detected as constant (x could change)
   ```

2. **Function calls:** Side-effecting functions are not evaluated:
   ```glassscript
   if (f() > 0)  // NOT constant-folded
   ```

3. **Type system:** Currently treats all numbers uniformly

## Future Enhancements

Potential improvements:
- **Variable propagation:** Track constant variable assignments
- **Range analysis:** Track possible value ranges for variables
- **Loop unrolling:** Detect constant loop bounds
- **Dead code elimination:** Actually remove dead code from output

## Usage

### Command Line
```bash
# Compile with analysis
GlassScript.exe ConstantFolding.gs

# Verbose output (includes all facts)
GlassScript.exe -v ConstantFolding.gs
```

### Output Files
- `ConstantFolding.souffle.dl` - Complete Datalog program
- `ConstantFolding.CFG.dl` - Control flow facts
- `ConstantFolding.CFG.PNG` - Visual CFG diagram
- `ConstantFolding.txt` - Usage instructions

### Analysis Results

Results are displayed in the console and include:
- **Computed values** for constant expressions
- **Constant conditions** that are always true/false
- **Dead branches** that can never execute
- **Integration** with divide-by-zero and null checks

## Example Session

```bash
$ GlassScript.exe Examples\ConstantFolding.gs
Compiling 'Examples\ConstantFolding.gs'...
  Generated CFG facts: Examples\ConstantFolding.CFG.dl
  Generated structural facts: Examples\ConstantFolding.structure.dl
  Generated analysis program: Examples\ConstantFolding.souffle.dl
  Generated CFG diagram: Examples\ConstantFolding.CFG.PNG
  Generated instructions: Examples\ConstantFolding.txt

Compilation successful!

? CONSTANT CONDITION
  If-statement at line 7, col 4 - condition is always FALSE
    > if (1 + x > 3)

? DEAD BRANCH (UNREACHABLE DUE TO CONSTANT CONDITION)
  then-branch at line 9, col 4 is unreachable (condition = 0)
    > print "This is dead code!";

? CONSTANT CONDITION
  If-statement at line 17, col 4 - condition is always TRUE
    > if (5 > 2)

? DEAD BRANCH (UNREACHABLE DUE TO CONSTANT CONDITION)
  else-branch at line 23, col 4 is unreachable (condition = 1)
    > print "Dead else branch!";
```

## Related Features

This analysis complements:
- **Divide-by-zero safety** (detects unsafe divisions)
- **Null dereference safety** (detects null pointer errors)
- **Dead code detection** (finds unreachable statements)
- **Control flow analysis** (builds accurate CFGs)

## Technical References

- **Fact Generator:** `DataLogFactGenerator.cs` tracks `binaryOp()` facts
- **Rules Generator:** `DatalogRulesGenerator.cs` implements constant folding
- **Analysis Runner:** `DatalogAnalysisRunner.cs` formats warnings
- **Example File:** `Examples\ConstantFolding.gs`
