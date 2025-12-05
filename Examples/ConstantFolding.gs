// Example: Constant Folding and Dead Code Detection

func testDeadBranches()
{
    // Example 1: Dead then-branch (1 + 2 > 3 is always false)
    int x = 2;
    if (1 + x > 3)
    {
        print "This is dead code!";  // Dead branch!
        int y = 5;
    }
    else
    {
        print "This always executes";
    }
    
    // Example 2: Dead else-branch (5 > 2 is always true)
    if (5 > 2)
    {
        print "Always true";
    }
    else
    {
        print "Dead else branch!";  // Dead branch!
    }
    
    // Example 3: Constant arithmetic
    int a = 10 + 5;  // Folds to 15
    int b = a * 2;   // Can't fold (a is not constant in analysis)
    
    // Example 4: Complex constant expression
    if (2 * 3 + 1 == 7)
    {
        print "This executes (2*3+1 = 7)";
    }
    else
    {
        print "Dead!";  // Dead branch!
    }
    
    // Example 5: Nested dead code
    if (1 > 2)
    {
        // Everything in here is dead
        int dead1 = 10;
        if (true)
        {
            int dead2 = 20;
        }
        print "All dead!";
    }
}

func testDivideByZero()
{
    int i = 0;
    print 2 / i;  // Provably unsafe!
    
    int j = 5;
    if (j > 3)
    {
        print 10 / j;  // Safe: j is provably > 3
    }
}

func testNullDereference()
{
    var ptr = null;
    ptr.foo();  // Provably unsafe!
    
    if (ptr != null)
    {
        ptr.bar();  // Safe: ptr is provably non-null
    }
}
