# GlassScript Analysis Examples

This document provides concrete examples of the different types of code quality issues detected by the Datalog analysis.

## 1. Unconsumed Assignment (Variable Never Used)

**Severity**: HIGH - Completely pointless code

```javascript
func example1() {
    x = 3;        // ? UNCONSUMED: x is never used anywhere
    print(1);
}
```

**Analysis Output**:
```
unconsumedAssignment("x", <node>, 2, 5)
writeOnlyVariable("x")
```

**Why it's bad**: The assignment to `x` serves no purpose. It wastes:
- CPU cycles computing the value
- Memory storing the variable
- Developer time reading/maintaining the code

**Fix**: Remove the assignment entirely.

---

## 2. Unneeded Assignment (Overwritten on All Paths)

**Severity**: MEDIUM - Wasted computation

```javascript
func example2(int:c) {
    x = 1;        // ? UNNEEDED: always overwritten before use
    if (c > 0) {
        x = 2;
    } else {
        x = 3;
    }
    return x;
}
```

**Analysis Output**:
```
unneededAssignment("x", <node>, 2, 5)
redundantAssignment("x", <node>, 2, 5)
```

**Why it's bad**: The initial value `1` is never observed - all execution paths overwrite it before reading.

**Fix**: Remove `x = 1;` or restructure the logic.

---

## 3. Partial Overwrite (Not Detected as Unneeded)

**Severity**: OK - Some paths use the initial value

```javascript
func example3(int:c) {
    x = 1;        // ? OK: used in the else branch
    if (c > 0) {
        x = 2;
    }
    return x;
}
```

**Analysis Output**: (No warnings)

**Why it's OK**: If `c <= 0`, the initial value `x = 1` is returned. The assignment is meaningful.

---

## 4. Multiple Unconsumed Assignments

**Severity**: HIGH

```javascript
func example4() {
    x = 1;        // ? UNCONSUMED
    y = 2;        // ? UNCONSUMED
    z = 3;        // ? UNCONSUMED
    print(42);
}
```

**Analysis Output**:
```
unconsumedAssignment("x", <node>, 2, 5)
unconsumedAssignment("y", <node>, 3, 5)
unconsumedAssignment("z", <node>, 4, 5)
writeOnlyVariable("x")
writeOnlyVariable("y")
writeOnlyVariable("z")
```

---

## 5. Used After Assignment (No Warning)

**Severity**: OK

```javascript
func example5() {
    x = 3;        // ? OK: x is used in the next line
    print(x);
}
```

**Analysis Output**: (No warnings)

---

## 6. Unconsumed in Loop

**Severity**: HIGH

```javascript
func example6(int:n) {
    while (n > 0) {
        x = n;    // ? UNCONSUMED in each iteration
        n = n - 1;
    }
}
```

**Analysis Output**:
```
unconsumedAssignment("x", <node>, 3, 9)
writeOnlyVariable("x")
```

**Why it's bad**: Every iteration assigns to `x` but never reads it.

---

## 7. Side-Effect vs Pure Assignment

**Note**: The current analysis doesn't distinguish side effects. If assignments had side effects (e.g., setter methods), they would still be flagged.

```javascript
func example7() {
    // In a real language with properties/setters:
    obj.property = 5;  // Might have side effects (e.g., validation, events)
    
    // In GlassScript (simple assignment):
    x = 5;            // ? UNCONSUMED if x is never used
}
```

**Future Enhancement**: Track function calls and method invocations separately from pure assignments.

---

## 8. Unreachable Code After Return

**Severity**: HIGH

```javascript
func example8() {
    return 42;
    x = 1;        // ? CODE AFTER RETURN (unreachable)
    print(x);     // ? UNREACHABLE
}
```

**Analysis Output**:
```
codeAfterReturn(<node>, "BinaryExpression", 3, 5, 2)
unreachableNode(<node>, "BinaryExpression", 3, 5)
unreachableNode(<node>, "MethodCallExpression", 4, 5)
```

---

## 9. Complex Control Flow (All Paths Return)

**Severity**: HIGH

```javascript
func example9(int:c) {
    if (c > 0) {
        return 1;
    } else {
        return 2;
    }
    x = 3;        // ? UNREACHABLE (both branches return)
}
```

**Analysis Output**:
```
unreachableNode(<node>, "BinaryExpression", 7, 5)
```

---

## 10. Write-Only Variable Across Multiple Assignments

**Severity**: HIGH

```javascript
func example10() {
    x = 1;        // ? UNCONSUMED
    x = 2;        // ? UNCONSUMED
    x = 3;        // ? UNCONSUMED
    print(42);
}
```

**Analysis Output**:
```
unconsumedAssignment("x", <node1>, 2, 5)
unconsumedAssignment("x", <node2>, 3, 5)
unconsumedAssignment("x", <node3>, 4, 5)
writeOnlyVariable("x")
```

**Why it's bad**: All three assignments are pointless - `x` is never read.

---

## 11. Parameter Shadowing (Not a Warning)

**Severity**: OK - Parameters are excluded from unconsumed analysis

```javascript
func example11(int:x) {
    // x is a parameter - not flagged even if unused
    print(42);
}
```

**Analysis Output**: (No warnings - parameters are intentionally excluded)

**Rationale**: Unused parameters might be required by an interface or for future use.

---

## 12. Combination: Unconsumed + Unreachable

**Severity**: HIGH (multiple issues)

```javascript
func example12() {
    x = 1;        // ? UNCONSUMED
    return 42;
    y = 2;        // ? UNREACHABLE + ? UNCONSUMED
}
```

**Analysis Output**:
```
unconsumedAssignment("x", <node1>, 2, 5)
unreachableNode(<node2>, "BinaryExpression", 4, 5)
unconsumedAssignment("y", <node2>, 4, 5)
```

---

## Summary Table

| Example | Issue Type | Variable | Line | Severity |
|---------|-----------|----------|------|----------|
| 1 | Unconsumed | x | 2 | HIGH |
| 2 | Unneeded | x | 2 | MEDIUM |
| 4 | Unconsumed | x, y, z | 2-4 | HIGH |
| 6 | Unconsumed | x | 3 | HIGH |
| 8 | Code After Return | x | 3 | HIGH |
| 9 | Unreachable | x | 7 | HIGH |
| 10 | Unconsumed (multiple) | x | 2-4 | HIGH |
| 12 | Unconsumed + Unreachable | x, y | 2, 4 | HIGH |

---

## How to Fix These Issues

### Unconsumed Assignments
```javascript
// BAD
x = 3;
print(1);

// GOOD - Remove the assignment
print(1);

// GOOD - Use the variable
x = 3;
print(x);
```

### Unneeded Assignments
```javascript
// BAD
x = 1;
if (c) { x = 2; } else { x = 3; }
return x;

// GOOD - Remove initial assignment
if (c) { x = 2; } else { x = 3; }
return x;

// GOOD - Use conditional expression
x = c ? 2 : 3;
return x;
```

### Unreachable Code
```javascript
// BAD
return 42;
x = 1;

// GOOD - Remove unreachable code
return 42;

// GOOD - Restructure if intentional
if (earlyExit) {
    return 42;
}
x = 1;
```
