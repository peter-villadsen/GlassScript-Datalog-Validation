// Recursive Function Summaries Example
// Demonstrates fixed-point computation in interprocedural analysis

// Classic recursive factorial function
func factorial(int n) {
    if (n == 0) {
        return 1;
    }
    return n * factorial(n - 1);
}

// Recursive function with constant return for base case
func fibonacci(int n) {
    if (n == 0) return 0;
    if (n == 1) return 1;
    return fibonacci(n - 1) + fibonacci(n - 2);
}

// Mutually recursive functions
func isEven(int n) {
    if (n == 0) return 1;
    return isOdd(n - 1);
}

func isOdd(int n) {
    if (n == 0) return 0;
    return isEven(n - 1);
}

// Recursive function with side effects
func recursiveSum(int n) {
    if (n == 0) {
        return 0;
    }
    int temp = n;  // Side effect: assignment
    return temp + recursiveSum(n - 1);
}

// Recursive function that always returns
func countdown(int n) {
    if (n <= 0) {
        return 0;
    }
    return countdown(n - 1);
}

// Main function using recursive functions
func main() {
    // Factorial with constant input
    int fact5 = factorial(5);  // Fixed-point analysis should handle this
    
    // Fibonacci sequence
    int fib10 = fibonacci(10);
    
    // Even/odd checking
    if (isEven(4)) {
        // Should be true
    }
    
    if (isOdd(4)) {
        // Should be false - dead branch
    }
    
    // Recursive sum
    int sum = recursiveSum(5);
    
    // Countdown
    int result = countdown(10);
    
    // All these functions always return (have return on all paths)
    // Fixed-point computation ensures we handle recursion correctly
}

// Analysis should determine:
// - factorial: alwaysReturns, hasSideEffects (due to recursion)
// - fibonacci: alwaysReturns, hasSideEffects
// - isEven/isOdd: alwaysReturns, mutually recursive
// - recursiveSum: alwaysReturns, hasSideEffects (assignments + recursion)
// - countdown: alwaysReturns, hasSideEffects (recursion)
