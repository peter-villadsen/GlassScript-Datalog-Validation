// Test program for visitor-based analysis
// This demonstrates various code quality issues that will be detected

func example(int:c) {
    // Dead store: x is overwritten on all paths before being used
    x = 1;
    
    if (c > 0) {
        x = 2;
    } else {
        x = 3;
    }
    
    return x;
}

func unconsumedVariable() {
    // Unconsumed: y is never used anywhere
    y = 42;
    
    return 0;
}

func unreachableCode() {
    return 100;
    
    // Unreachable: code after return
    x = 1;
    y = 2;
}

func goodCode(int:a, int:b) {
    // No issues here
    x = a + b;
    return x;
}
