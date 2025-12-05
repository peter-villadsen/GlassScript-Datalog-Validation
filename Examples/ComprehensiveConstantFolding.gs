// Comprehensive Constant Folding Test
// Tests all expression types and control flow structures

func testArithmeticFolding()
{
    // Simple arithmetic
    if (1 + 2 > 5)  // 3 > 5 = false
    {
        print "Dead arithmetic branch";  // DEAD
    }
    
    if (10 - 3 == 7)  // 7 == 7 = true
    {
        print "This executes";  // OK
    }
    else
    {
        print "Dead else";  // DEAD
    }
    
    // Complex arithmetic
    if (2 * 3 + 1 > 5)  // 6 + 1 = 7, 7 > 5 = true
    {
        print "Complex arithmetic works";  // OK
    }
}

func testLogicalFolding()
{
    // Logical AND
    if (1 > 0 && 2 > 1)  // true && true = true
    {
        print "AND: both true";  // OK
    }
    
    if (1 > 0 && 0 > 1)  // true && false = false
    {
        print "AND: dead branch";  // DEAD
    }
    
    // Logical OR
    if (0 > 1 || 2 > 1)  // false || true = true
    {
        print "OR: at least one true";  // OK
    }
    
    if (0 > 1 || 1 > 2)  // false || false = false
    {
        print "OR: both false - dead";  // DEAD
    }
}

func testBitwiseFolding()
{
    // Bitwise operations
    if ((5 & 3) == 1)  // 0101 & 0011 = 0001 = 1
    {
        print "Bitwise AND works";  // OK
    }
    
    if ((5 | 3) == 7)  // 0101 | 0011 = 0111 = 7
    {
        print "Bitwise OR works";  // OK
    }
    
    if ((5 ^ 3) == 6)  // 0101 ^ 0011 = 0110 = 6
    {
        print "Bitwise XOR works";  // OK
    }
}

func testWhileLoops()
{
    // Dead while loop
    while (1 > 2)  // Always false
    {
        print "This never executes";  // DEAD LOOP
        int x = 5;
    }
    
    // Infinite while loop
    while (2 > 1)  // Always true
    {
        print "Infinite loop warning";  // INFINITE LOOP WARNING
        break;  // Note: break not detected by static analysis
    }
    
    // Do-while with constant condition
    do
    {
        print "Executes once";
    }
    while (0 > 1);  // Always false, but body runs once
}

func testForLoops()
{
    // Dead for loop
    for (int i = 0; 1 > 2; i = i + 1)  // Condition always false
    {
        print "Dead for loop";  // DEAD LOOP
    }
    
    // For loop with constant true
    for (int j = 0; 5 > 3; j = j + 1)  // Condition always true
    {
        print "Infinite for loop";  // INFINITE LOOP WARNING
        break;
    }
}

func testNestedConditions()
{
    // Nested constant conditions
    if (1 + 1 == 2)  // true
    {
        if (3 - 1 == 2)  // true
        {
            if (2 * 2 == 5)  // false
            {
                print "Triple nested dead";  // DEAD
            }
            else
            {
                print "Inner else executes";  // OK
            }
        }
    }
}

func testMixedConditions()
{
    // Mix of constant and variable conditions
    int x = 5;
    
    // Constant in outer, variable in inner
    if (1 < 2)  // Always true
    {
        if (x > 3)  // Variable - can't fold
        {
            print "Variable condition";  // OK (not constant)
        }
    }
    else
    {
        print "Dead outer else";  // DEAD
        if (x > 3)
        {
            print "Dead nested in dead";  // DEAD (parent is dead)
        }
    }
}

func testComparisonOperators()
{
    // All comparison operators
    if (5 > 3)   print "GT works";      // OK
    if (3 < 5)   print "LT works";      // OK
    if (5 >= 5)  print "GTE works";     // OK (would need >= support)
    if (5 <= 5)  print "LTE works";     // OK (would need <= support)
    if (5 == 5)  print "EQ works";      // OK
    if (5 != 3)  print "NE works";      // OK
    
    // False comparisons
    if (3 > 5)   print "Dead GT";       // DEAD
    if (5 < 3)   print "Dead LT";       // DEAD
    if (3 == 5)  print "Dead EQ";       // DEAD
}

func testComplexExpressions()
{
    // Very complex constant expression
    if ((2 * 3 + 1) > (10 - 2))  // (6 + 1) > (8) = 7 > 8 = false
    {
        print "Complex dead";  // DEAD
    }
    
    // Combination of logical and arithmetic
    if ((1 + 1 == 2) && (3 * 2 == 6))  // true && true = true
    {
        print "Complex logical+arithmetic";  // OK
    }
    
    // Triple combination
    if ((5 > 3) || (2 < 1) && (4 == 4))  // true || (false && true)
    {
        print "Triple combination";  // OK (short-circuits on first true)
    }
}
