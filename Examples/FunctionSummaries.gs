// Function Summaries Example (Non-Recursive)
// This demonstrates interprocedural analysis with function summaries

// Simple function that always returns a constant
func getConstant() {
    return 42;
}

// Function that always returns (has return on all paths)
func square(int x) {
    return x * x;
}

// Function with side effects (assignments)
func increment(int x) {
    int y = x + 1;
    return y;
}

// Function that may not return (no return statement)
func printValue(int x) {
    // Just prints, no return
}

// Function with constant return value
func getTrue() {
    return 1;
}

func getFalse() {
    return 0;
}

// Main function demonstrating interprocedural analysis
func main() {
    // Call to constant-returning function - value should propagate
    int value = getConstant();  // Should know this is 42
    
    // Using constant propagation across function boundaries
    if (value > 40) {
        // This branch is always taken due to constant folding
        int squared = square(5);  // Should know this is 25
    } else {
        // This branch is dead - constant condition
    }
    
    // Call to function with side effects
    int incremented = increment(10);
    
    // Call to non-returning function
    printValue(incremented);
    // Code after non-returning call - should continue
    
    // Constant condition from constant return
    if (getTrue()) {
        // Always executes
    }
    
    if (getFalse()) {
        // Never executes - dead branch
    }
}
