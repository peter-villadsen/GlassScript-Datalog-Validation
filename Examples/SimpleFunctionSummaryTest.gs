// Simple test for function summaries
// This should show constant propagation across function boundaries

func getFortyTwo() {
    return 42;
}

func main() {
    int x = getFortyTwo();
    
    // This condition should be detected as constant
    if (x > 40) {
        int y = 1;  // Always executes
    } else {
        int z = 2;  // Dead branch
    }
}
